using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Config;

[ApiController]
[Route("api/v1/views")]
public class ViewsController(HelixDbContext db, ITenantProvider tenant) : ControllerBase
{
    public record ViewRequest(
        string? EntityType,
        string? Name,
        bool? IsShared,
        string? FiltersJson,
        string? ColumnsJson,
        string? GroupByField,
        string? SortField,
        string? SortDir,
        string? ViewMode,
        bool? IsDefault,
        bool? IsPinned);

    public record ViewDto(
        Guid Id,
        string EntityType,
        string Name,
        Guid? OwnerId,
        bool IsShared,
        string FiltersJson,
        string ColumnsJson,
        string? GroupByField,
        string? SortField,
        string? SortDir,
        string ViewMode,
        bool IsDefault,
        bool IsPinned,
        DateTime UpdatedAt);

    [HttpGet]
    public async Task<ActionResult<List<ViewDto>>> List([FromQuery] string? entityType)
    {
        var userId = User.GetUserId();
        var query = db.SavedViews.AsNoTracking()
            .Where(v => v.OwnerId == null || v.OwnerId == userId);

        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(v => v.EntityType == entityType.Trim());

        var rows = await query
            .OrderByDescending(v => v.IsPinned)
            .ThenByDescending(v => v.IsDefault)
            .ThenBy(v => v.Name)
            .Select(v => new ViewDto(
                v.Id, v.EntityType, v.Name, v.OwnerId, v.OwnerId == null,
                v.FiltersJson, v.ColumnsJson, v.GroupByField, v.SortField,
                v.SortDir, v.ViewMode, v.IsDefault, v.IsPinned, v.UpdatedAt))
            .ToListAsync();

        return Ok(rows);
    }

    [HttpPost]
    public async Task<ActionResult<ViewDto>> Create([FromBody] ViewRequest request)
    {
        var name = request.Name.Clean(120);
        if (name.Length == 0) throw new ApiException(400, "View name is required.");

        var entityType = request.EntityType.Clean(40);
        if (entityType.Length == 0) throw new ApiException(400, "Entity type is required.");

        var userId = User.GetUserId();
        var isShared = request.IsShared == true && User.IsInRole(Roles.Admin) || (request.IsShared == true && User.IsInRole(Roles.Manager));

        var view = new SavedView
        {
            OrganizationId = tenant.OrganizationId,
            EntityType = entityType,
            Name = name,
            OwnerId = isShared ? null : userId,
            FiltersJson = string.IsNullOrWhiteSpace(request.FiltersJson) ? "{}" : request.FiltersJson,
            ColumnsJson = string.IsNullOrWhiteSpace(request.ColumnsJson) ? "[]" : request.ColumnsJson,
            GroupByField = request.GroupByField.Clean(60) is { Length: > 0 } g ? g : null,
            SortField = request.SortField.Clean(60) is { Length: > 0 } sf ? sf : null,
            SortDir = request.SortDir is "asc" or "desc" ? request.SortDir : null,
            ViewMode = request.ViewMode is "table" or "board" or "calendar" ? request.ViewMode : "table",
            IsDefault = request.IsDefault ?? false,
            IsPinned = request.IsPinned ?? false
        };

        db.SavedViews.Add(view);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(List), new { entityType = view.EntityType }, new ViewDto(
            view.Id, view.EntityType, view.Name, view.OwnerId, view.OwnerId == null,
            view.FiltersJson, view.ColumnsJson, view.GroupByField, view.SortField,
            view.SortDir, view.ViewMode, view.IsDefault, view.IsPinned, view.UpdatedAt));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ViewDto>> Update(Guid id, [FromBody] ViewRequest request)
    {
        var userId = User.GetUserId();
        var view = await db.SavedViews.FirstOrDefaultAsync(v => v.Id == id)
            ?? throw new ApiException(404, "Saved view not found.");

        if (view.OwnerId is not null && view.OwnerId != userId && !User.IsInRole(Roles.Admin))
            throw new ApiException(403, "You can only modify your own views.");

        if (view.OwnerId is null && !User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.Manager))
            throw new ApiException(403, "Only managers or admins can update shared views.");

        if (!string.IsNullOrWhiteSpace(request.Name)) view.Name = request.Name.Clean(120);
        if (request.FiltersJson is not null) view.FiltersJson = request.FiltersJson;
        if (request.ColumnsJson is not null) view.ColumnsJson = request.ColumnsJson;
        if (request.GroupByField is not null) view.GroupByField = request.GroupByField.Clean(60) is { Length: > 0 } g ? g : null;
        if (request.SortField is not null) view.SortField = request.SortField.Clean(60) is { Length: > 0 } sf ? sf : null;
        if (request.SortDir is not null) view.SortDir = request.SortDir is "asc" or "desc" ? request.SortDir : null;
        if (request.ViewMode is "table" or "board" or "calendar") view.ViewMode = request.ViewMode;
        if (request.IsDefault.HasValue) view.IsDefault = request.IsDefault.Value;
        if (request.IsPinned.HasValue) view.IsPinned = request.IsPinned.Value;

        await db.SaveChangesAsync();

        return Ok(new ViewDto(
            view.Id, view.EntityType, view.Name, view.OwnerId, view.OwnerId == null,
            view.FiltersJson, view.ColumnsJson, view.GroupByField, view.SortField,
            view.SortDir, view.ViewMode, view.IsDefault, view.IsPinned, view.UpdatedAt));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var userId = User.GetUserId();
        var view = await db.SavedViews.FirstOrDefaultAsync(v => v.Id == id)
            ?? throw new ApiException(404, "Saved view not found.");

        if (view.OwnerId is not null && view.OwnerId != userId && !User.IsInRole(Roles.Admin))
            throw new ApiException(403, "You can only delete your own views.");

        if (view.OwnerId is null && !User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.Manager))
            throw new ApiException(403, "Only managers or admins can delete shared views.");

        view.IsDeleted = true;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
