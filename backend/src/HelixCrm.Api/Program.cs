using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Features.Auth;
using HelixCrm.Api.Features.Autonomous;
using HelixCrm.Api.Features.Config;
using HelixCrm.Api.Features.Email;
using HelixCrm.Api.Features.Integrations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
        options.JsonSerializerOptions.Converters.Add(new NullableUtcDateTimeConverter());
        // CSV imports post every cell as a string ("85", "12000").
        options.JsonSerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString;
    });
builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<ITenantProvider, HttpTenantProvider>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<IAutomationEngine, AutomationEngine>();
builder.Services.AddScoped<LeadAutopilot>();
builder.Services.AddScoped<DuplicateDetectionService>();
builder.Services.AddScoped<AutonomousMonitor>();
builder.Services.AddHostedService<AutonomousDaemon>();

// Host platform (Chithii) integration: signed provisioning, read-only API keys, single sign-in.
builder.Services.Configure<IntegrationOptions>(builder.Configuration.GetSection(IntegrationOptions.Section));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<SignedRequestReader>();
builder.Services.AddScoped<ApiKeyService>();
builder.Services.AddScoped<ProvisioningService>();
builder.Services.AddScoped<HostSignInService>();
builder.Services.AddScoped<IntegrationQueryService>();

// Mailbox passwords are encrypted with DataProtection. Keep the key ring on disk so
// encrypted credentials survive restarts; losing it only forces passwords to be re-entered.
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (string.IsNullOrWhiteSpace(keysPath))
    keysPath = Path.Combine(builder.Environment.ContentRootPath, ".dataprotection-keys");
Directory.CreateDirectory(keysPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
    .SetApplicationName("HelixCrm");

builder.Services.AddSingleton<SecretProtector>();
builder.Services.AddSingleton<EmailHostGuard>();
builder.Services.AddSingleton<IEmailTransport, MailKitEmailTransport>();
builder.Services.AddScoped<EmailOutbox>();
builder.Services.AddScoped<EmailDispatchService>();
builder.Services.AddScoped<InboundEmailService>();
builder.Services.AddHostedService<EmailDispatcher>();
builder.Services.AddHostedService<InboundEmailDaemon>();

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

// Outside Development the database password and the host secret must be real, unique values.
ProductionSecretsGuard.Validate(connectionString, builder.Environment.IsDevelopment());
var hostSecret = builder.Configuration[$"{IntegrationOptions.Section}:ProvisioningSecret"];
if (!builder.Environment.IsDevelopment() && !string.IsNullOrWhiteSpace(hostSecret) && hostSecret.Trim().Length < 32)
    throw new InvalidOperationException("HostIntegration:ProvisioningSecret must be at least 32 characters (openssl rand -hex 32).");

builder.Services.AddDbContext<HelixDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
    {
        npgsql.EnableRetryOnFailure(3);
        npgsql.CommandTimeout(30);
    }));

var jwtKey = JwtKeyGuard.Resolve(builder.Configuration["Jwt:Key"], builder.Environment.IsDevelopment());
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "helix-crm";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "helix-crm-web";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            NameClaimType = "name",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (string.IsNullOrEmpty(context.Token) &&
                    context.Request.Cookies.TryGetValue(AuthConstants.CookieName, out var cookieToken))
                {
                    context.Token = cookieToken;
                }
                return Task.CompletedTask;
            }
        };
    })
    .AddScheme<AuthenticationSchemeOptions, IntegrationKeyAuthenticationHandler>(IntegrationScopes.KeyScheme, null);

builder.Services.AddAuthorization(options =>
{
    foreach (var scope in IntegrationScopes.All)
    {
        options.AddPolicy($"scope:{scope}", policy => policy
            .AddAuthenticationSchemes(IntegrationScopes.KeyScheme)
            .RequireAuthenticatedUser()
            .RequireClaim("scope", scope));
    }

    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("web", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
            ?? ["http://localhost:3000"];
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// Trust X-Forwarded-For only from proxies named in configuration. Otherwise every
// request behind nginx/Caddy/Next shares one IP and therefore one login partition.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    ProxyTrust.Configure(options, builder.Configuration));

// Per-IP limit on sign-in. Account lockout in AuthController handles per-email guessing;
// this caps spraying across many accounts from one address.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            JsonSerializer.Serialize(
                new { message = "Too many sign-in attempts. Please wait a minute and try again." },
                new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            cancellationToken);
    };
    // Signed host calls and the host's key reads each get their own per-IP budget.
    options.AddPolicy("host-signed", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, builder.Configuration.GetValue($"{IntegrationOptions.Section}:SignedPermitsPerMinute", 30)),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy("host-read", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, builder.Configuration.GetValue($"{IntegrationOptions.Section}:ReadPermitsPerMinute", 600)),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, builder.Configuration.GetValue("Auth:LoginPermitsPerMinute", 10)),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

// Must run before anything reads RemoteIpAddress (rate limiter, logs, audit).
app.UseForwardedHeaders();

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var feature = context.Features.Get<IExceptionHandlerFeature>();
    var exception = feature?.Error;
    var (status, message, details) = exception switch
    {
        ApiException api => (api.StatusCode, api.Message, (object?)null),
        IntegrationException host => (host.StatusCode, host.Message, (object?)null),
        DbUpdateException => (409, "The change conflict with existing data. Please review and try again.", null),
        _ => (500, "Something went wrong. Please try again.", (object?)null)
    };

    if (status >= 500 && exception is not null)
    {
        app.Logger.LogError(exception, "Unhandled exception on {Path}", context.Request.Path);
    }

    context.Response.StatusCode = status;
    context.Response.ContentType = "application/json";
    var body = new Dictionary<string, object?>
    {
        ["message"] = message,
        ["details"] = details,
        ["traceId"] = context.TraceIdentifier
    };
    // The host platform reads { error: { code, message } }; the CRM's own web app keeps reading `message`.
    if (exception is IntegrationException hostError)
        body["error"] = new { code = hostError.Code, message = hostError.Message };
    await context.Response.WriteAsync(JsonSerializer.Serialize(body, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
}));

app.UseRouting();
app.UseCors("web");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapScalarApiReference(options =>
{
    options.Title = "Helix CRM API";
    options.Theme = ScalarTheme.Purple;
    options.WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
});

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "helix-crm-api", time = DateTime.UtcNow }))
    .AllowAnonymous();

if (builder.Configuration.GetValue("Database:AutoMigrate", true))
{
    await DbInitializer.InitializeAsync(app.Services, app.Logger, app.Configuration);
}

app.Run();

public partial class Program;
