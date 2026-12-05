using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Integrations;

public sealed record ApiKeyView(Guid Id, string Name, string KeyPrefix, string[] Scopes, bool IsRevoked,
    DateTime? LastUsedAt, DateTime CreatedAt);

public sealed record CreatedApiKey(ApiKeyView Client, string Key);

public sealed record ApiKeyIdentity(Guid KeyId, Guid ConnectionId, Guid OrganizationId, string Name, string[] Scopes);

/// <summary>Issues, checks and revokes the host's read-only keys. A key is shown once and kept only as a hash.</summary>
public sealed class ApiKeyService(HelixDbContext db)
{
    public static string[] SplitScopes(string scopes) =>
        scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>The identity behind a presented key, or the refusal to give the host.</summary>
    public async Task<(ApiKeyIdentity? Identity, IntegrationException? Refusal)> AuthenticateAsync(string rawKey, CancellationToken ct)
    {
        if (!IntegrationKeys.LooksLikeKey(rawKey))
            return (null, IntegrationException.Unauthorized("The API key is invalid or revoked.", "INVALID_API_KEY"));

        var hash = IntegrationKeys.Hash(rawKey);
        var key = await db.IntegrationApiKeys.FirstOrDefaultAsync(k => k.KeyHash == hash, ct);
        if (key is null || key.IsRevoked)
            return (null, IntegrationException.Unauthorized("The API key is invalid or revoked.", "INVALID_API_KEY"));

        var connection = await db.HostConnections.AsNoTracking().FirstOrDefaultAsync(c => c.Id == key.ConnectionId, ct);
        if (connection is null || connection.Status == ConnectionStatus.Revoked)
            return (null, IntegrationException.Unauthorized("The API key is invalid or revoked.", "INVALID_API_KEY"));
        if (connection.Status != ConnectionStatus.Active)
            return (null, IntegrationException.Forbidden("The host platform connection is not active.", "INTEGRATION_DISABLED"));

        // Recorded at most every five minutes: a read must not become a write.
        if (key.LastUsedAt is null || key.LastUsedAt < DateTime.UtcNow.AddMinutes(-5))
        {
            var now = DateTime.UtcNow;
            await db.IntegrationApiKeys.Where(k => k.Id == key.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(k => k.LastUsedAt, now), ct);
        }

        return (new ApiKeyIdentity(key.Id, key.ConnectionId, key.OrganizationId, key.Name, SplitScopes(key.Scopes)), null);
    }

    /// <summary>Adds a key row to the context without saving, so a caller can make it part of a larger change.</summary>
    public (IntegrationApiKey Row, string Raw) Issue(Guid organizationId, Guid connectionId, string name, IEnumerable<string> scopes)
    {
        var generated = IntegrationKeys.Generate();
        var row = new IntegrationApiKey
        {
            OrganizationId = organizationId,
            ConnectionId = connectionId,
            Name = name,
            KeyHash = generated.Hash,
            KeyPrefix = generated.Prefix,
            Scopes = string.Join(' ', scopes)
        };
        db.IntegrationApiKeys.Add(row);
        return (row, generated.Raw);
    }

    public async Task<IReadOnlyList<ApiKeyView>> ListAsync(Guid organizationId, CancellationToken ct)
    {
        var rows = await db.IntegrationApiKeys.AsNoTracking()
            .Where(k => k.OrganizationId == organizationId)
            .OrderByDescending(k => k.CreatedAt).ToListAsync(ct);
        return rows.Select(ToView).ToList();
    }

    public async Task<CreatedApiKey> CreateAsync(Guid organizationId, string? name, IReadOnlyList<string>? scopes, CancellationToken ct)
    {
        var clean = name.Clean(120);
        if (clean.Length == 0) throw IntegrationException.Invalid("API key name is required.");
        var requested = scopes is { Count: > 0 } ? scopes.Distinct().ToList() : IntegrationScopes.All.ToList();
        var unknown = requested.Where(s => !IntegrationScopes.All.Contains(s)).ToList();
        if (unknown.Count > 0)
            throw IntegrationException.Invalid($"Unknown scope(s): {string.Join(", ", unknown)}. Keys are read-only.");

        var connection = await db.HostConnections.FirstOrDefaultAsync(c => c.OrganizationId == organizationId, ct)
            ?? throw IntegrationException.NotFound("This workspace is not connected to a host platform.");
        if (connection.Status == ConnectionStatus.Revoked)
            throw IntegrationException.Conflict("The connection was revoked. The host project must be provisioned again.");

        var (row, raw) = Issue(organizationId, connection.Id, clean, requested);
        await db.SaveChangesAsync(ct);
        return new CreatedApiKey(ToView(row), raw);
    }

    public async Task RevokeAsync(Guid organizationId, Guid id, CancellationToken ct)
    {
        var key = await db.IntegrationApiKeys.FirstOrDefaultAsync(k => k.Id == id && k.OrganizationId == organizationId, ct)
            ?? throw IntegrationException.NotFound("API key not found.");
        if (key.IsRevoked) return;
        key.IsRevoked = true;
        key.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public static ApiKeyView ToView(IntegrationApiKey k) =>
        new(k.Id, k.Name, k.KeyPrefix, SplitScopes(k.Scopes), k.IsRevoked, k.LastUsedAt, k.CreatedAt);
}
