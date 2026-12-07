using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HelixCrm.Api.Features.Integrations;

/// <summary>A workspace Admin's own view of, and control over, the host connection of their workspace.</summary>
[ApiController]
[Route("api/v1/integration")]
[Authorize(Roles = Roles.Admin)]
public class IntegrationAdminController(HelixDbContext db, ApiKeyService keys, IOptions<IntegrationOptions> options) : ControllerBase
{
    public sealed record CreateKeyRequest(string? Name, string[]? Scopes);

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        var orgId = User.GetOrganizationId();
        var connection = await db.HostConnections.AsNoTracking().FirstOrDefaultAsync(c => c.OrganizationId == orgId, ct);
        if (connection is null)
            return Ok(new { provisioningConfigured = options.Value.IsConfigured, connected = false, status = "NotConnected" });

        var organization = await db.GetCurrentOrganizationAsync(ct);
        var activeKeys = await db.IntegrationApiKeys.CountAsync(k => k.OrganizationId == orgId && !k.IsRevoked, ct);
        return Ok(new
        {
            provisioningConfigured = options.Value.IsConfigured,
            connected = connection.Status == ConnectionStatus.Active,
            hostPlatform = connection.HostPlatform,
            status = connection.Status,
            connectionId = connection.Id,
            workspaceId = organization.Id,
            workspaceName = organization.Name,
            hostCustomerId = connection.HostCustomerId,
            hostProjectId = connection.HostProjectId,
            apiContractVersion = connection.ApiContractVersion,
            pausedByHost = connection.PausedByHost,
            lastConnectedAt = connection.LastConnectedAt,
            lastError = connection.LastError,
            activeApiKeys = activeKeys,
            provisionedAt = connection.ProvisionedAt
        });
    }

    /// <summary>Reversible. Keys stay, but they stop working until the connection is reconnected.</summary>
    [HttpPost("disable")]
    public async Task<IActionResult> Disable(CancellationToken ct)
    {
        var connection = await RequireAsync(ct);
        if (connection.Status == ConnectionStatus.Revoked)
            throw IntegrationException.Conflict("The connection was revoked. The host project must be provisioned again.");
        connection.Status = ConnectionStatus.Disabled;
        connection.PausedByHost = false;
        connection.LastError = "Disabled by a workspace admin.";
        Audit(connection, "integration.disabled");
        await db.SaveChangesAsync(ct);
        return Ok(new { status = connection.Status });
    }

    [HttpPost("reconnect")]
    public async Task<IActionResult> Reconnect(CancellationToken ct)
    {
        var connection = await RequireAsync(ct);
        if (connection.Status == ConnectionStatus.Revoked)
            throw IntegrationException.Conflict("The connection was revoked. The host project must be provisioned again.");
        connection.Status = ConnectionStatus.Active;
        connection.PausedByHost = false;
        connection.LastError = null;
        connection.LastConnectedAt = DateTime.UtcNow;
        Audit(connection, "integration.reconnected");
        await db.SaveChangesAsync(ct);
        return Ok(new { status = connection.Status });
    }

    /// <summary>Permanent: every key of the workspace is revoked and the host must provision again.</summary>
    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke(CancellationToken ct)
    {
        var connection = await RequireAsync(ct);
        if (connection.Status != ConnectionStatus.Revoked)
        {
            var now = DateTime.UtcNow;
            connection.Status = ConnectionStatus.Revoked;
            connection.PausedByHost = false;
            connection.LastError = "Revoked by a workspace admin.";
            foreach (var key in await db.IntegrationApiKeys.Where(k => k.OrganizationId == connection.OrganizationId && !k.IsRevoked).ToListAsync(ct))
            {
                key.IsRevoked = true;
                key.RevokedAt = now;
            }
            Audit(connection, "integration.revoked");
            await db.SaveChangesAsync(ct);
        }
        return Ok(new { status = connection.Status });
    }

    [HttpGet("api-keys")]
    public async Task<IActionResult> ListKeys(CancellationToken ct) => Ok(await keys.ListAsync(User.GetOrganizationId(), ct));

    [HttpPost("api-keys")]
    public async Task<IActionResult> CreateKey(CreateKeyRequest request, CancellationToken ct)
    {
        var created = await keys.CreateAsync(User.GetOrganizationId(), request.Name, request.Scopes, ct);
        Response.Headers.CacheControl = "no-store";
        return Created("/api/v1/integration/api-keys", created);
    }

    [HttpDelete("api-keys/{id:guid}")]
    public async Task<IActionResult> RevokeKey(Guid id, CancellationToken ct)
    {
        await keys.RevokeAsync(User.GetOrganizationId(), id, ct);
        return NoContent();
    }

    private async Task<HostConnection> RequireAsync(CancellationToken ct)
    {
        var orgId = User.GetOrganizationId();
        return await db.HostConnections.FirstOrDefaultAsync(c => c.OrganizationId == orgId, ct)
               ?? throw IntegrationException.NotFound("This workspace is not connected to a host platform.");
    }

    private void Audit(HostConnection connection, string action) =>
        db.AuditLogs.Add(new AuditLog
        {
            OrganizationId = connection.OrganizationId,
            EntityType = "HostConnection",
            EntityId = connection.Id,
            Action = action,
            ChangesJson = Json.Serialize(new { host = connection.HostPlatform }),
            ActorName = User.GetDisplayName()
        });
}
