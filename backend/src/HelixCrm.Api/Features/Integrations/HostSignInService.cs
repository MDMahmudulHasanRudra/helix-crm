using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using HelixCrm.Api.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Integrations;

/// <summary>Signed by the host. The host never sends its own user id, only a pseudonymous subject that is
/// stable for one person in one host project.</summary>
public sealed record HostLaunchRequest(string? HostPlatform, string? HostCustomerId, string? HostProjectId,
    string? Subject, string? DisplayName, string? ReturnPath);

/// <summary><c>LaunchPath</c> is relative to the CRM web app's own address; the code is in the fragment so it
/// never reaches a server log or a referrer.</summary>
public sealed record HostLaunchResult(string Mode, string LaunchPath, DateTime ExpiresAtUtc);

public sealed record HostRedeemResult(bool SignedIn, bool LinkRequired, string ReturnPath, string? HostName,
    string? DisplayName, string? WorkspaceName, MeDto? Me, string? Token = null, DateTime? TokenExpires = null);

public static class HostSignIn
{
    public static readonly TimeSpan SignInLifetime = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(5);
    public const string DefaultReturnPath = "/dashboard";

    /// <summary>Only a plain path inside this app: never another origin, a scheme, a protocol-relative path,
    /// a backslash, or the sign-in pages themselves.</summary>
    public static string SafeReturnPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return DefaultReturnPath;
        var path = raw.Trim();
        if (path.Length > 300 || !path.StartsWith('/') || path.StartsWith("//") || path.Contains('\\')
            || path.Any(char.IsControl)) return DefaultReturnPath;
        foreach (var blocked in new[] { "/login", "/sso", "/signup", "/forgot-password" })
        {
            if (path == blocked || (path.StartsWith(blocked, StringComparison.Ordinal) && path.Length > blocked.Length
                && path[blocked.Length] is '/' or '?' or '#')) return DefaultReturnPath;
        }
        return path;
    }

    public static bool IsValidSubject(string? subject) =>
        subject is { Length: >= 16 and <= 128 } && subject.All(char.IsAsciiLetterOrDigit);
}

/// <summary>
/// Signing in from the host platform. The host proves who is asking (the shared-secret signature) and for which
/// project; the CRM decides who that person is here. A person is signed in only as a CRM account they linked by
/// signing in to the CRM themselves once, and nobody is ever created. Every sign-in re-checks the connection,
/// the user and their workspace. Codes are single use and only their hash is stored.
/// </summary>
public sealed class HostSignInService(HelixDbContext db, ProvisioningService provisioning, TokenService tokens)
{
    public async Task<HostLaunchResult> CreateLaunchAsync(HostLaunchRequest request, CancellationToken ct)
    {
        var (platform, customer, project) = ProvisioningService.Identify(request.HostPlatform, request.HostCustomerId, request.HostProjectId);
        var subject = request.Subject?.Trim();
        if (!HostSignIn.IsValidSubject(subject))
            throw IntegrationException.Invalid("Subject must be 16-128 letters or digits.");

        var connection = await provisioning.FindAsync(platform, customer, project, ct)
            ?? throw IntegrationException.Forbidden("This host project is not connected to the CRM.");
        EnsureUsable(connection);

        Guid? userId = null;
        var link = await db.HostIdentityLinks.FirstOrDefaultAsync(l => l.ConnectionId == connection.Id && l.Subject == subject, ct);
        if (link is not null && await UserIsUsableAsync(link.UserId, connection.OrganizationId, ct)) userId = link.UserId;

        var kind = userId is null ? HostLaunchKind.Link : HostLaunchKind.SignIn;
        var code = IntegrationKeys.NewCode();
        var expires = DateTime.UtcNow.Add(kind == HostLaunchKind.SignIn ? HostSignIn.SignInLifetime : HostSignIn.LinkLifetime);
        db.HostLaunchCodes.Add(new HostLaunchCode
        {
            OrganizationId = connection.OrganizationId,
            ConnectionId = connection.Id,
            CodeHash = IntegrationKeys.Hash(code),
            Kind = kind,
            UserId = userId,
            Subject = subject!,
            DisplayName = Clip(request.DisplayName, 120),
            ReturnPath = HostSignIn.SafeReturnPath(request.ReturnPath),
            ExpiresAt = expires
        });
        // Expired codes are useless; drop them as new ones are made rather than running a sweeper.
        var stale = DateTime.UtcNow.AddHours(-1);
        await db.HostLaunchCodes.Where(c => c.ExpiresAt < stale).ExecuteDeleteAsync(ct);
        db.AuditEnabled = false;
        await db.SaveChangesAsync(ct);

        return new HostLaunchResult(kind == HostLaunchKind.SignIn ? "signIn" : "link", $"/sso/launch#code={code}", expires);
    }

    /// <summary>
    /// The browser presents the code. A sign-in code is spent and becomes a session for the linked CRM user. A
    /// link code is NOT spent here: it only tells the page to ask the person to sign in to the CRM, which
    /// <see cref="LinkAsync"/> then completes.
    /// </summary>
    public async Task<HostRedeemResult> RedeemAsync(string? rawCode, CancellationToken ct)
    {
        var code = await FindLiveCodeAsync(rawCode, ct);
        var connection = await LoadConnectionAsync(code, ct);
        EnsureUsable(connection);
        var organization = await db.Organizations.AsNoTracking().FirstAsync(o => o.Id == connection.OrganizationId, ct);

        if (code.Kind == HostLaunchKind.Link)
            return new HostRedeemResult(false, true, code.ReturnPath, connection.HostPlatform, code.DisplayName, organization.Name, null);

        await SpendAsync(code, ct);
        var userId = code.UserId ?? throw InvalidCode();
        var link = await db.HostIdentityLinks.FirstOrDefaultAsync(
            l => l.ConnectionId == connection.Id && l.Subject == code.Subject && l.UserId == userId, ct);
        if (link is null || !await UserIsUsableAsync(userId, connection.OrganizationId, ct))
            throw IntegrationException.Forbidden("Your CRM access to this workspace has ended. Ask a workspace admin to restore it.");

        var user = await db.Users.IgnoreQueryFilters().AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        var now = DateTime.UtcNow;
        await db.HostIdentityLinks.Where(l => l.Id == link.Id).ExecuteUpdateAsync(s => s.SetProperty(l => l.LastSignInAt, now), ct);
        await db.Users.IgnoreQueryFilters().Where(u => u.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(u => u.LastLoginAt, now), ct);

        var (token, expires) = tokens.Create(user, organization);
        return new HostRedeemResult(true, false, code.ReturnPath, connection.HostPlatform, null, organization.Name,
            new MeDto(DtoMapper.User(user), DtoMapper.Organization(organization)), token, expires);
    }

    /// <summary>
    /// Completes a link. The caller has just signed in to the CRM (their session is the proof of who they are),
    /// so this host person may sign in as that CRM user from now on, but only while that user is an active
    /// member of the connection's own workspace.
    /// </summary>
    public async Task<HostRedeemResult> LinkAsync(string? rawCode, Guid sessionUserId, Guid sessionOrganizationId, CancellationToken ct)
    {
        var code = await FindLiveCodeAsync(rawCode, ct);
        if (code.Kind != HostLaunchKind.Link) throw InvalidCode();
        var connection = await LoadConnectionAsync(code, ct);
        EnsureUsable(connection);
        if (sessionOrganizationId != connection.OrganizationId
            || !await UserIsUsableAsync(sessionUserId, connection.OrganizationId, ct))
            throw IntegrationException.Forbidden("This CRM account is not a member of the workspace connected to this project.");

        await SpendAsync(code, ct);
        // One host person <-> one CRM user per connection. Re-linking moves the link; nothing else changes.
        await db.HostIdentityLinks
            .Where(l => l.ConnectionId == connection.Id && (l.Subject == code.Subject || l.UserId == sessionUserId))
            .ExecuteDeleteAsync(ct);
        db.HostIdentityLinks.Add(new HostIdentityLink
        {
            OrganizationId = connection.OrganizationId,
            ConnectionId = connection.Id,
            Subject = code.Subject,
            UserId = sessionUserId,
            LastSignInAt = DateTime.UtcNow
        });
        db.AuditEnabled = false;
        db.AuditLogs.Add(new AuditLog
        {
            OrganizationId = connection.OrganizationId,
            EntityType = "User",
            EntityId = sessionUserId,
            Action = "integration.host_identity_linked",
            ChangesJson = Json.Serialize(new { host = connection.HostPlatform }),
            ActorName = "Host platform",
            CreatedById = sessionUserId
        });
        await db.SaveChangesAsync(ct);

        var organization = await db.Organizations.AsNoTracking().FirstAsync(o => o.Id == connection.OrganizationId, ct);
        return new HostRedeemResult(true, false, code.ReturnPath, connection.HostPlatform, code.DisplayName, organization.Name, null);
    }

    private async Task<HostLaunchCode> FindLiveCodeAsync(string? rawCode, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawCode) || rawCode.Length > 128) throw InvalidCode();
        var hash = IntegrationKeys.Hash(rawCode);
        var code = await db.HostLaunchCodes.AsNoTracking().FirstOrDefaultAsync(c => c.CodeHash == hash, ct);
        if (code is null || code.UsedAt is not null || code.ExpiresAt <= DateTime.UtcNow) throw InvalidCode();
        return code;
    }

    /// <summary>A conditional update: two presentations of one code cannot both win.</summary>
    private async Task SpendAsync(HostLaunchCode code, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var spent = await db.HostLaunchCodes
            .Where(c => c.Id == code.Id && c.UsedAt == null && c.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, now), ct);
        if (spent != 1) throw InvalidCode();
    }

    private async Task<HostConnection> LoadConnectionAsync(HostLaunchCode code, CancellationToken ct) =>
        await db.HostConnections.AsNoTracking().FirstOrDefaultAsync(
            c => c.Id == code.ConnectionId && c.OrganizationId == code.OrganizationId, ct)
        ?? throw IntegrationException.Forbidden("This host project is no longer connected to the CRM.");

    private static void EnsureUsable(HostConnection connection)
    {
        if (connection.Status != ConnectionStatus.Active)
            throw IntegrationException.Forbidden("The connection to the host platform is not active.", "INTEGRATION_DISABLED");
    }

    private Task<bool> UserIsUsableAsync(Guid userId, Guid organizationId, CancellationToken ct) =>
        db.Users.IgnoreQueryFilters().AnyAsync(u => u.Id == userId && u.OrganizationId == organizationId && u.IsActive && !u.IsDeleted, ct);

    private static IntegrationException InvalidCode() =>
        IntegrationException.Invalid("This sign-in link is invalid, used or expired. Open the CRM again from the host platform.", "SSO_CODE_INVALID");

    private static string? Clip(string? value, int max)
    {
        var v = value?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }
}
