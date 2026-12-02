using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Config;

/// <summary>
/// Recycle Bin / Trash management (Twenty pattern): inspect soft-deleted records,
/// restore them with full audit logging, or permanently purge them.
/// </summary>
[ApiController]
[Route("api/v1/trash")]
public class TrashController(HelixDbContext db, ITenantProvider tenant) : ControllerBase
{
    public record TrashItemDto(
        Guid Id,
        string EntityType,
        string Title,
        string? Subtitle,
        DateTime DeletedAt);

    [HttpGet]
    public async Task<ActionResult<List<TrashItemDto>>> List([FromQuery] string? entityType, [FromQuery] string? search)
    {
        var orgId = tenant.OrganizationId;
        var items = new List<TrashItemDto>();
        var q = search?.Trim().ToLower();

        bool Include(string type) => string.IsNullOrWhiteSpace(entityType) || string.Equals(entityType, type, StringComparison.OrdinalIgnoreCase);

        if (Include("Account"))
        {
            var rows = await db.Accounts.IgnoreQueryFilters()
                .Where(x => x.OrganizationId == orgId && x.IsDeleted)
                .OrderByDescending(x => x.UpdatedAt).Take(100)
                .Select(x => new { x.Id, x.Name, x.Industry, x.UpdatedAt }).ToListAsync();
            items.AddRange(rows.Select(x => new TrashItemDto(x.Id, "Account", x.Name, x.Industry, x.UpdatedAt)));
        }

        if (Include("Contact"))
        {
            var rows = await db.Contacts.IgnoreQueryFilters()
                .Where(x => x.OrganizationId == orgId && x.IsDeleted)
                .OrderByDescending(x => x.UpdatedAt).Take(100)
                .Select(x => new { x.Id, x.FirstName, x.LastName, x.Email, x.UpdatedAt }).ToListAsync();
            items.AddRange(rows.Select(x => new TrashItemDto(x.Id, "Contact", $"{x.FirstName} {x.LastName}".Trim(), x.Email, x.UpdatedAt)));
        }

        if (Include("Lead"))
        {
            var rows = await db.Leads.IgnoreQueryFilters()
                .Where(x => x.OrganizationId == orgId && x.IsDeleted)
                .OrderByDescending(x => x.UpdatedAt).Take(100)
                .Select(x => new { x.Id, x.FirstName, x.LastName, x.Company, x.UpdatedAt }).ToListAsync();
            items.AddRange(rows.Select(x => new TrashItemDto(x.Id, "Lead", $"{x.FirstName} {x.LastName}".Trim(), x.Company, x.UpdatedAt)));
        }

        if (Include("Deal"))
        {
            var rows = await db.Deals.IgnoreQueryFilters()
                .Where(x => x.OrganizationId == orgId && x.IsDeleted)
                .OrderByDescending(x => x.UpdatedAt).Take(100)
                .Select(x => new { x.Id, x.Name, x.Amount, x.Currency, x.UpdatedAt }).ToListAsync();
            items.AddRange(rows.Select(x => new TrashItemDto(x.Id, "Deal", x.Name, $"{x.Currency} {x.Amount:N0}", x.UpdatedAt)));
        }

        if (Include("Ticket"))
        {
            var rows = await db.Tickets.IgnoreQueryFilters()
                .Where(x => x.OrganizationId == orgId && x.IsDeleted)
                .OrderByDescending(x => x.UpdatedAt).Take(100)
                .Select(x => new { x.Id, x.Subject, x.Number, x.UpdatedAt }).ToListAsync();
            items.AddRange(rows.Select(x => new TrashItemDto(x.Id, "Ticket", x.Subject, x.Number, x.UpdatedAt)));
        }

        if (Include("Quote"))
        {
            var rows = await db.Quotes.IgnoreQueryFilters()
                .Where(x => x.OrganizationId == orgId && x.IsDeleted)
                .OrderByDescending(x => x.UpdatedAt).Take(100)
                .Select(x => new { x.Id, x.Number, x.Total, x.Currency, x.UpdatedAt }).ToListAsync();
            items.AddRange(rows.Select(x => new TrashItemDto(x.Id, "Quote", x.Number, $"{x.Currency} {x.Total:N2}", x.UpdatedAt)));
        }

        if (Include("Invoice"))
        {
            var rows = await db.Invoices.IgnoreQueryFilters()
                .Where(x => x.OrganizationId == orgId && x.IsDeleted)
                .OrderByDescending(x => x.UpdatedAt).Take(100)
                .Select(x => new { x.Id, x.Number, x.Total, x.Currency, x.UpdatedAt }).ToListAsync();
            items.AddRange(rows.Select(x => new TrashItemDto(x.Id, "Invoice", x.Number, $"{x.Currency} {x.Total:N2}", x.UpdatedAt)));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            items = items.Where(i => i.Title.ToLower().Contains(q) || (i.Subtitle != null && i.Subtitle.ToLower().Contains(q))).ToList();
        }

        return Ok(items.OrderByDescending(i => i.DeletedAt).ToList());
    }

    [HttpPost("{entityType}/{id:guid}/restore")]
    public async Task<IActionResult> Restore(string entityType, Guid id)
    {
        var orgId = tenant.OrganizationId;
        var entity = await FindDeletedAsync(entityType, id, orgId)
            ?? throw new ApiException(404, "Deleted record not found.");

        entity.IsDeleted = false;
        await db.SaveChangesAsync();
        return Ok(new { id = entity.Id, entityType, restored = true });
    }

    [HttpDelete("{entityType}/{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Purge(string entityType, Guid id)
    {
        var orgId = tenant.OrganizationId;
        var entity = await FindDeletedAsync(entityType, id, orgId)
            ?? throw new ApiException(404, "Deleted record not found.");

        db.Remove(entity);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<OrgEntity?> FindDeletedAsync(string entityType, Guid id, Guid orgId) => entityType.ToLowerInvariant() switch
    {
        "account" => await db.Accounts.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrganizationId == orgId && x.Id == id && x.IsDeleted),
        "contact" => await db.Contacts.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrganizationId == orgId && x.Id == id && x.IsDeleted),
        "lead" => await db.Leads.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrganizationId == orgId && x.Id == id && x.IsDeleted),
        "deal" => await db.Deals.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrganizationId == orgId && x.Id == id && x.IsDeleted),
        "ticket" => await db.Tickets.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrganizationId == orgId && x.Id == id && x.IsDeleted),
        "quote" => await db.Quotes.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrganizationId == orgId && x.Id == id && x.IsDeleted),
        "invoice" => await db.Invoices.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrganizationId == orgId && x.Id == id && x.IsDeleted),
        _ => throw new ApiException(400, $"Unsupported entity type '{entityType}'.")
    };
}
