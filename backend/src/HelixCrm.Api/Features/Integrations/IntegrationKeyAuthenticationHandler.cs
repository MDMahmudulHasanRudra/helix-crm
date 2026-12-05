using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace HelixCrm.Api.Features.Integrations;

/// <summary>
/// Authenticates the host's machine-to-machine reads. The key travels in <c>X-Api-Key</c> or as
/// <c>Authorization: Bearer hxk_…</c>. The resulting principal carries the key's workspace as the
/// <c>org</c> claim, so the same tenant query filters that isolate a signed-in user isolate the host.
/// </summary>
public sealed class IntegrationKeyAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string FailureKey = "integration.failure";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var presented = Request.Headers["X-Api-Key"].ToString();
        if (string.IsNullOrWhiteSpace(presented) &&
            Request.Headers.Authorization.ToString() is { Length: > 7 } authorization &&
            authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authorization[7..].Trim();
            // A browser's JWT is never ours to judge.
            if (IntegrationKeys.LooksLikeKey(token)) presented = token;
        }
        if (string.IsNullOrWhiteSpace(presented)) return AuthenticateResult.NoResult();

        var keys = Context.RequestServices.GetRequiredService<ApiKeyService>();
        var (identity, refusal) = await keys.AuthenticateAsync(presented, Context.RequestAborted);
        if (identity is null)
        {
            Context.Items[FailureKey] = refusal;
            return AuthenticateResult.Fail(refusal?.Message ?? "Invalid API key.");
        }

        var claims = new List<Claim>
        {
            new("org", identity.OrganizationId.ToString()),
            new("key_id", identity.KeyId.ToString()),
            new("connection_id", identity.ConnectionId.ToString()),
            new("name", identity.Name)
        };
        claims.AddRange(identity.Scopes.Select(s => new Claim("scope", s)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, IntegrationScopes.KeyScheme));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, IntegrationScopes.KeyScheme));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var failure = Context.Items[FailureKey] as IntegrationException
            ?? IntegrationException.Unauthorized("An API key is required.", "API_KEY_REQUIRED");
        await Write(failure);
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        Write(IntegrationException.Forbidden("This API key does not have the scope this request needs.", "INSUFFICIENT_SCOPE"));

    private async Task Write(IntegrationException failure)
    {
        Response.StatusCode = failure.StatusCode;
        Response.ContentType = "application/json";
        await Response.WriteAsync(JsonSerializer.Serialize(new
        {
            error = new { code = failure.Code, message = failure.Message },
            message = failure.Message
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }
}
