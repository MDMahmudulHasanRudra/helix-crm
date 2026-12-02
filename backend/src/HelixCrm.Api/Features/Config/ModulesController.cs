using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Config;

[ApiController]
[Route("api/v1/modules")]
public class ModulesController(HelixDbContext db, ITenantProvider tenant) : ControllerBase
{
    public record ModuleStateDto(
        string Key,
        string Label,
        string DefaultLabel,
        string Category,
        string Description,
        bool IsCore,
        bool IsEnabled,
        string[] Dependencies);

    public record ModuleUpdateItem(string Key, bool IsEnabled, string? DisplayLabel);
    public record BulkUpdateRequest(List<ModuleUpdateItem>? Modules, string? Preset);

    [HttpGet]
    public async Task<ActionResult<object>> List()
    {
        var saved = await db.OrganizationModules.AsNoTracking().ToListAsync();
        var byKey = saved.ToDictionary(x => x.ModuleKey, StringComparer.OrdinalIgnoreCase);

        var items = ModuleCatalog.All.Select(d =>
        {
            byKey.TryGetValue(d.Key, out var row);
            var enabled = d.IsCore || (row?.IsEnabled ?? d.DefaultEnabled);
            var label = string.IsNullOrWhiteSpace(row?.DisplayLabel) ? d.DefaultLabel : row.DisplayLabel!;
            return new ModuleStateDto(d.Key, label, d.DefaultLabel, d.Category, d.Description, d.IsCore, enabled, d.Dependencies);
        }).ToList();

        return Ok(new
        {
            modules = items,
            presets = ModuleCatalog.Presets.Keys.ToArray()
        });
    }

    [HttpPut("bulk")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<object>> BulkUpdate([FromBody] BulkUpdateRequest request)
    {
        var existing = await db.OrganizationModules.ToListAsync();
        var map = existing.ToDictionary(x => x.ModuleKey, StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(request.Preset))
        {
            if (!ModuleCatalog.Presets.TryGetValue(request.Preset.Trim(), out var presetKeys))
                throw new ApiException(400, "Unknown workspace preset.");

            var enabledSet = new HashSet<string>(presetKeys, StringComparer.OrdinalIgnoreCase);
            foreach (var d in ModuleCatalog.All)
            {
                var shouldEnable = d.IsCore || enabledSet.Contains(d.Key);
                UpsertModule(map, d.Key, shouldEnable, null);
            }
        }
        else if (request.Modules is not null)
        {
            var desired = new Dictionary<string, ModuleUpdateItem>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in request.Modules)
            {
                if (!ModuleCatalog.ByKey.ContainsKey(item.Key))
                    throw new ApiException(400, $"Unknown module '{item.Key}'.");
                desired[item.Key] = item;
            }

            // Compute final state for dependency verification (OpenCRM dependency check).
            var finalState = ModuleCatalog.All.ToDictionary(
                d => d.Key,
                d => d.IsCore || (desired.TryGetValue(d.Key, out var u)
                    ? u.IsEnabled
                    : (map.TryGetValue(d.Key, out var ex) ? ex.IsEnabled : d.DefaultEnabled)),
                StringComparer.OrdinalIgnoreCase);

            foreach (var d in ModuleCatalog.All)
            {
                if (!finalState[d.Key]) continue;
                foreach (var dep in d.Dependencies)
                {
                    if (!finalState.GetValueOrDefault(dep))
                    {
                        throw new ApiException(400, $"'{d.DefaultLabel}' requires '{ModuleCatalog.ByKey[dep].DefaultLabel}' to remain enabled.");
                    }
                }
            }

            foreach (var item in desired.Values)
            {
                var desc = ModuleCatalog.ByKey[item.Key];
                var isEnabled = desc.IsCore || item.IsEnabled;
                UpsertModule(map, desc.Key, isEnabled, item.DisplayLabel);
            }
        }

        await db.SaveChangesAsync();
        return await List();
    }

    private void UpsertModule(Dictionary<string, OrganizationModule> map, string key, bool isEnabled, string? displayLabel)
    {
        if (map.TryGetValue(key, out var row))
        {
            row.IsEnabled = isEnabled;
            if (displayLabel is not null)
            {
                var clean = displayLabel.Clean(80);
                row.DisplayLabel = clean.Length > 0 ? clean : null;
            }
        }
        else
        {
            var created = new OrganizationModule
            {
                OrganizationId = tenant.OrganizationId,
                ModuleKey = key,
                IsEnabled = isEnabled,
                DisplayLabel = displayLabel is not null && displayLabel.Clean(80).Length > 0 ? displayLabel.Clean(80) : null
            };
            db.OrganizationModules.Add(created);
            map[key] = created;
        }
    }
}
