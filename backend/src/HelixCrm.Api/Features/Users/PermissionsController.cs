using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Users;

[ApiController]
[Route("api/v1/permissions")]
public class PermissionsController(HelixDbContext db, ITenantProvider tenant) : ControllerBase
{
    public record PolicyDto(string Role, string EntityType, string Scope, bool CanCreate, bool CanRead, bool CanUpdate, bool CanDelete, bool CanExport);
    public record FieldPermissionDto(string Role, string EntityType, string FieldKey, string Access);
    public record UpdatePoliciesRequest(List<PolicyDto>? Policies, List<FieldPermissionDto>? FieldPermissions);

    private static readonly string[] GovernedEntities = [EntityTypes.Account, EntityTypes.Contact, EntityTypes.Lead, EntityTypes.Deal, EntityTypes.Ticket, "Quote", "Invoice"];

    [HttpGet]
    public async Task<ActionResult<object>> GetMatrix()
    {
        var savedPolicies = await db.PermissionPolicies.AsNoTracking().ToListAsync();
        var savedFields = await db.FieldPermissions.AsNoTracking().ToListAsync();

        var policyMap = savedPolicies.ToDictionary(p => (p.Role, p.EntityType));
        var policies = new List<PolicyDto>();

        foreach (var role in Roles.All)
        {
            foreach (var entity in GovernedEntities)
            {
                if (policyMap.TryGetValue((role, entity), out var existing))
                {
                    policies.Add(new PolicyDto(existing.Role, existing.EntityType, existing.Scope, existing.CanCreate, existing.CanRead, existing.CanUpdate, existing.CanDelete, existing.CanExport));
                }
                else
                {
                    var isAdmin = role == Roles.Admin;
                    var isRep = role == Roles.Rep;
                    policies.Add(new PolicyDto(
                        role,
                        entity,
                        RecordScopes.All,
                        CanCreate: true,
                        CanRead: true,
                        CanUpdate: true,
                        CanDelete: isAdmin || !isRep,
                        CanExport: !isRep));
                }
            }
        }

        var fields = savedFields.Select(f => new FieldPermissionDto(f.Role, f.EntityType, f.FieldKey, f.Access)).ToList();

        return Ok(new
        {
            roles = Roles.All,
            entities = GovernedEntities,
            scopes = RecordScopes.AllScopes,
            fieldAccessLevels = FieldAccessLevels.All,
            policies,
            fieldPermissions = fields
        });
    }

    [HttpPut]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<object>> UpdateMatrix([FromBody] UpdatePoliciesRequest request)
    {
        var orgId = tenant.OrganizationId;

        if (request.Policies is not null)
        {
            var existing = await db.PermissionPolicies.ToListAsync();
            var map = existing.ToDictionary(p => (p.Role, p.EntityType));

            foreach (var p in request.Policies)
            {
                if (!Roles.All.Contains(p.Role) || p.Role == Roles.Admin) continue; // Admin always retains full access.
                if (!GovernedEntities.Contains(p.EntityType)) continue;
                var scope = RecordScopes.AllScopes.Contains(p.Scope) ? p.Scope : RecordScopes.All;

                if (map.TryGetValue((p.Role, p.EntityType), out var row))
                {
                    row.Scope = scope;
                    row.CanCreate = p.CanCreate;
                    row.CanRead = p.CanRead;
                    row.CanUpdate = p.CanUpdate;
                    row.CanDelete = p.CanDelete;
                    row.CanExport = p.CanExport;
                }
                else
                {
                    db.PermissionPolicies.Add(new PermissionPolicy
                    {
                        OrganizationId = orgId,
                        Role = p.Role,
                        EntityType = p.EntityType,
                        Scope = scope,
                        CanCreate = p.CanCreate,
                        CanRead = p.CanRead,
                        CanUpdate = p.CanUpdate,
                        CanDelete = p.CanDelete,
                        CanExport = p.CanExport
                    });
                }
            }
        }

        if (request.FieldPermissions is not null)
        {
            var existing = await db.FieldPermissions.ToListAsync();
            var map = existing.ToDictionary(f => (f.Role, f.EntityType, f.FieldKey));

            foreach (var f in request.FieldPermissions)
            {
                if (!Roles.All.Contains(f.Role) || f.Role == Roles.Admin) continue;
                if (!GovernedEntities.Contains(f.EntityType)) continue;
                var key = f.FieldKey.Clean(60);
                if (key.Length == 0) continue;
                var access = FieldAccessLevels.All.Contains(f.Access) ? f.Access : FieldAccessLevels.ReadWrite;

                if (map.TryGetValue((f.Role, f.EntityType, key), out var row))
                {
                    row.Access = access;
                }
                else
                {
                    db.FieldPermissions.Add(new FieldPermission
                    {
                        OrganizationId = orgId,
                        Role = f.Role,
                        EntityType = f.EntityType,
                        FieldKey = key,
                        Access = access
                    });
                }
            }
        }

        await db.SaveChangesAsync();
        return await GetMatrix();
    }
}
