using System.Globalization;
using System.Text;
using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Integrations;

public sealed record ProvisioningRequest(
    string? HostPlatform,
    string? HostCustomerId,
    string? HostProjectId,
    string? CustomerName,
    string? ProjectName,
    string? WorkspaceName,
    string? Currency,
    string? ExternalWorkspaceReference,
    string? HelixWorkspaceId,
    string? ContractVersion,
    bool? AutoProvisionMembers = null,
    string? HostSignInUrl = null);

public sealed record ProvisioningResult(Guid TenantId, Guid WorkspaceId, Guid ConnectionId, string WorkspaceReference,
    string Status, string ApiContractVersion, string? ApiKey, string? Note);

public sealed record HostConnectionRequest(string? HostPlatform, string? HostCustomerId, string? HostProjectId);

public sealed record HostConnectionResult(Guid WorkspaceId, Guid ConnectionId, string Status, string? ApiKey, string? Note);

/// <summary>
/// Maps one host project to one CRM workspace and hands the host its read-only key, once. Provisioning is
/// idempotent on (host platform, customer, project): asking again changes nothing and returns no second key.
/// Like the reference Commerce integration it creates a workspace but no user: a person gets in only by
/// linking a CRM account they already have (see <see cref="HostSignInService"/>).
/// </summary>
public sealed class ProvisioningService(HelixDbContext db, ApiKeyService keys)
{
    public static string KeyName(string hostPlatform) => $"{hostPlatform} integration";

    public async Task<ProvisioningResult> ProvisionAsync(ProvisioningRequest request, CancellationToken ct)
    {
        var (platform, customer, project) = Identify(request.HostPlatform, request.HostCustomerId, request.HostProjectId);
        var version = string.IsNullOrWhiteSpace(request.ContractVersion) ? IntegrationScopes.ContractVersion : request.ContractVersion.Trim();
        if (version != IntegrationScopes.ContractVersion)
            throw IntegrationException.Invalid($"Contract version '{version}' is not supported. This server speaks {IntegrationScopes.ContractVersion}.", "UNSUPPORTED_CONTRACT");

        var existing = await FindAsync(platform, customer, project, ct);
        if (existing is not null)
        {
            // The host may change its own sign-in policy on a signed re-provision; nothing else is touched.
            if (ApplyHostPolicy(existing, request))
            {
                db.AuditEnabled = false;
                Audit(existing.OrganizationId, existing.Id, "integration.host_policy_changed",
                    $"autoProvisionMembers={existing.AutoProvisionMembers}");
                await db.SaveChangesAsync(ct);
            }
            return AlreadyProvisioned(existing);
        }

        db.AuditEnabled = false; // a new workspace has no history to diff; one entry is written by hand below

        Guid organizationId;
        Organization? created = null;
        if (!string.IsNullOrWhiteSpace(request.HelixWorkspaceId))
        {
            if (!Guid.TryParse(request.HelixWorkspaceId, out organizationId))
                throw IntegrationException.Invalid("HelixWorkspaceId is not a valid identifier.");
            if (!await db.Organizations.AnyAsync(o => o.Id == organizationId, ct))
                throw IntegrationException.NotFound("The CRM workspace to link was not found.");
            if (await db.HostConnections.AnyAsync(c => c.OrganizationId == organizationId, ct))
                throw IntegrationException.Conflict("That CRM workspace is already linked to a host project.");
        }
        else
        {
            created = await NewWorkspaceAsync(request, ct);
            organizationId = created.Id;
        }

        var connection = new HostConnection
        {
            OrganizationId = organizationId,
            HostPlatform = platform,
            HostCustomerId = customer,
            HostProjectId = project,
            ExternalWorkspaceReference = Clip(request.ExternalWorkspaceReference, 200) ?? organizationId.ToString(),
            ApiContractVersion = version
        };
        ApplyHostPolicy(connection, request);
        db.HostConnections.Add(connection);
        var (_, rawKey) = keys.Issue(organizationId, connection.Id, KeyName(platform), IntegrationScopes.All);
        Audit(organizationId, connection.Id, "integration.provisioned", $"{platform} project {project}");

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two identical provisioning calls raced; the other one won. Report what it made.
            db.ChangeTracker.Clear();
            var winner = await FindAsync(platform, customer, project, ct);
            if (winner is not null) return AlreadyProvisioned(winner);
            throw;
        }

        return new ProvisioningResult(organizationId, organizationId, connection.Id, connection.ExternalWorkspaceReference!,
            connection.Status, connection.ApiContractVersion, rawKey, "Store this API key now. It is shown only once.");
    }

    // ---- the host's own connection, signed like provisioning ------------------------------------------

    public async Task<HostConnectionResult> ReplaceKeyAsync(HostConnectionRequest request, CancellationToken ct)
    {
        var connection = await RequireAsync(request, ct);
        if (connection.Status != ConnectionStatus.Active)
            throw IntegrationException.Forbidden("Only an active connection can be given a new key.");

        db.AuditEnabled = false;
        var now = DateTime.UtcNow;
        // Every key this host was given is replaced at once; keys a workspace admin made by hand are untouched.
        var name = KeyName(connection.HostPlatform);
        var old = await db.IntegrationApiKeys
            .Where(k => k.ConnectionId == connection.Id && !k.IsRevoked && k.Name == name).ToListAsync(ct);
        foreach (var key in old) { key.IsRevoked = true; key.RevokedAt = now; }
        var (_, raw) = keys.Issue(connection.OrganizationId, connection.Id, name, IntegrationScopes.All);
        Audit(connection.OrganizationId, connection.Id, "integration.key_replaced", connection.HostPlatform);
        await db.SaveChangesAsync(ct);
        return new HostConnectionResult(connection.OrganizationId, connection.Id, connection.Status, raw,
            "Store this API key now. It is shown only once; the previous integration key no longer works.");
    }

    public async Task<HostConnectionResult> PauseAsync(HostConnectionRequest request, CancellationToken ct)
    {
        var connection = await RequireAsync(request, ct);
        if (connection.Status == ConnectionStatus.Active)
        {
            db.AuditEnabled = false;
            connection.Status = ConnectionStatus.Disabled;
            connection.PausedByHost = true;
            connection.LastError = "Paused from the host platform.";
            Audit(connection.OrganizationId, connection.Id, "integration.host_paused", connection.HostPlatform);
            await db.SaveChangesAsync(ct);
        }
        return new HostConnectionResult(connection.OrganizationId, connection.Id, connection.Status, null, null);
    }

    public async Task<HostConnectionResult> ResumeAsync(HostConnectionRequest request, CancellationToken ct)
    {
        var connection = await RequireAsync(request, ct);
        if (connection.Status == ConnectionStatus.Active)
            return new HostConnectionResult(connection.OrganizationId, connection.Id, connection.Status, null, null);
        // A workspace admin's disable, and a revoke, always win over the host.
        if (connection.Status != ConnectionStatus.Disabled || !connection.PausedByHost)
            throw IntegrationException.Forbidden("This connection was disabled or revoked in the CRM, so only a workspace admin can restore it.");

        db.AuditEnabled = false;
        connection.Status = ConnectionStatus.Active;
        connection.PausedByHost = false;
        connection.LastError = null;
        connection.LastConnectedAt = DateTime.UtcNow;
        Audit(connection.OrganizationId, connection.Id, "integration.host_resumed", connection.HostPlatform);
        await db.SaveChangesAsync(ct);
        return new HostConnectionResult(connection.OrganizationId, connection.Id, connection.Status, null, null);
    }

    /// <summary>Applies the host's sign-in policy from a signed request; returns whether anything changed. A field
    /// the request leaves out keeps its value.</summary>
    private static bool ApplyHostPolicy(HostConnection connection, ProvisioningRequest request)
    {
        var changed = false;
        if (request.AutoProvisionMembers is bool auto && connection.AutoProvisionMembers != auto)
        {
            connection.AutoProvisionMembers = auto;
            changed = true;
        }
        if (request.HostSignInUrl is not null)
        {
            var url = SafeHostSignInUrl(request.HostSignInUrl);
            if (connection.HostSignInUrl != url)
            {
                connection.HostSignInUrl = url;
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>An absolute HTTPS address (HTTP only on loopback), no credentials, at most 500 characters; anything
    /// else is dropped rather than stored.</summary>
    public static string? SafeHostSignInUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 500) return null;
        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo)) return null;
        if (uri.Scheme == Uri.UriSchemeHttps) return uri.AbsoluteUri;
        return uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback ? uri.AbsoluteUri : null;
    }

    // ---- helpers --------------------------------------------------------------------------------------

    public static (string Platform, string Customer, string Project) Identify(string? platform, string? customer, string? project)
    {
        var c = customer?.Trim();
        var p = project?.Trim();
        if (string.IsNullOrEmpty(c) || string.IsNullOrEmpty(p))
            throw IntegrationException.Invalid("HostCustomerId and HostProjectId are required.");
        if (c.Length > 200 || p.Length > 200)
            throw IntegrationException.Invalid("HostCustomerId and HostProjectId are limited to 200 characters.");
        var name = string.IsNullOrWhiteSpace(platform) ? IntegrationScopes.DefaultHostPlatform : platform.Trim();
        if (name.Length > 80) throw IntegrationException.Invalid("HostPlatform is limited to 80 characters.");
        return (name, c, p);
    }

    public Task<HostConnection?> FindAsync(string platform, string customer, string project, CancellationToken ct) =>
        db.HostConnections.FirstOrDefaultAsync(c => c.HostPlatform == platform
            && c.HostCustomerId == customer && c.HostProjectId == project, ct);

    private async Task<HostConnection> RequireAsync(HostConnectionRequest request, CancellationToken ct)
    {
        var (platform, customer, project) = Identify(request.HostPlatform, request.HostCustomerId, request.HostProjectId);
        return await FindAsync(platform, customer, project, ct)
               ?? throw IntegrationException.NotFound("This host project is not connected to the CRM.");
    }

    private static ProvisioningResult AlreadyProvisioned(HostConnection c) =>
        new(c.OrganizationId, c.OrganizationId, c.Id, c.ExternalWorkspaceReference ?? c.OrganizationId.ToString(),
            c.Status, c.ApiContractVersion, null, "This project is already provisioned. No duplicate workspace was created.");

    private async Task<Organization> NewWorkspaceAsync(ProvisioningRequest request, CancellationToken ct)
    {
        var name = Clip(request.WorkspaceName, 160) ?? Clip(request.ProjectName, 160) ?? Clip(request.CustomerName, 160) ?? "Chithii workspace";
        var currency = string.IsNullOrWhiteSpace(request.Currency) ? "USD" : request.Currency.Trim().ToUpperInvariant();
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetterUpper))
            throw IntegrationException.Invalid("Currency must be a three-letter code.");

        var organization = new Organization
        {
            Name = name,
            Slug = await UniqueSlugAsync(Clip(request.CustomerName, 100) ?? name, ct),
            Currency = currency
        };
        db.Organizations.Add(organization);

        // Same default sales process a seeded workspace starts with, so deals work from the first minute.
        var pipeline = new Pipeline { OrganizationId = organization.Id, Name = "Sales Pipeline", IsDefault = true };
        var stages = new (string Name, int Probability, string Color, bool Won, bool Lost)[]
        {
            ("Qualification", 10, "#6366f1", false, false), ("Discovery", 25, "#8b5cf6", false, false),
            ("Proposal", 45, "#f59e0b", false, false), ("Negotiation", 70, "#ec4899", false, false),
            ("Closed Won", 100, "#10b981", true, false), ("Closed Lost", 0, "#ef4444", false, true)
        };
        for (var i = 0; i < stages.Length; i++)
            pipeline.Stages.Add(new Stage
            {
                OrganizationId = organization.Id, PipelineId = pipeline.Id, Name = stages[i].Name, SortOrder = i,
                Probability = stages[i].Probability, Color = stages[i].Color, IsWon = stages[i].Won, IsLost = stages[i].Lost
            });
        db.Pipelines.Add(pipeline);
        return organization;
    }

    private async Task<string> UniqueSlugAsync(string name, CancellationToken ct)
    {
        var baseSlug = Slugify(name);
        var slug = baseSlug;
        for (var i = 2; await db.Organizations.AnyAsync(o => o.Slug == slug, ct); i++)
            slug = i > 50 ? $"{baseSlug}-{Guid.NewGuid():N}"[..Math.Min(60, baseSlug.Length + 9)] : $"{baseSlug}-{i}";
        return slug;
    }

    public static string Slugify(string name)
    {
        var decomposed = name.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        var slug = sb.ToString().Trim('-');
        if (slug.Length > 48) slug = slug[..48].Trim('-');
        return slug.Length == 0 ? "workspace" : slug;
    }

    private void Audit(Guid organizationId, Guid connectionId, string action, string detail) =>
        db.AuditLogs.Add(new AuditLog
        {
            OrganizationId = organizationId,
            EntityType = "HostConnection",
            EntityId = connectionId,
            Action = action,
            ChangesJson = Json.Serialize(new { detail }),
            ActorName = "Host platform"
        });

    private static string? Clip(string? value, int max)
    {
        var v = value?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }
}
