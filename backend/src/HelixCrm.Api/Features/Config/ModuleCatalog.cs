using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Config;

public record ModuleDescriptor(
    string Key,
    string DefaultLabel,
    string Category,
    string Description,
    bool IsCore,
    bool DefaultEnabled,
    string[] Dependencies);

public static class ModuleCatalog
{
    public static readonly IReadOnlyList<ModuleDescriptor> All =
    [
        new(ModuleKeys.Accounts, "Accounts", "Core", "Companies, hierarchies, and 360° relationship timelines.", true, true, []),
        new(ModuleKeys.Contacts, "Contacts", "Core", "People directory, primary contacts, and communication logs.", true, true, []),
        new(ModuleKeys.Leads, "Leads", "Sales", "Inbound qualification, scoring, Kanban, and 1-click conversion.", false, true, []),
        new(ModuleKeys.Deals, "Deals", "Sales", "Configurable pipelines, stage probabilities, and Kanban boards.", true, true, []),
        new(ModuleKeys.Activities, "Activities", "Core", "Unified tasks, calls, meetings, emails, and notes timeline.", false, true, []),
        new(ModuleKeys.Calendar, "Calendar", "Core", "Month grid and chronological agenda with deal close dates.", false, true, [ModuleKeys.Activities]),
        new(ModuleKeys.Tickets, "Tickets", "Support", "Shared support inbox, SLA tracking, and canned responses.", false, true, []),
        new(ModuleKeys.Quotes, "Quotes", "Revenue", "Proposals with line items, discounts, tax, and print view.", false, true, [ModuleKeys.Products]),
        new(ModuleKeys.Invoices, "Invoices", "Revenue", "Tax invoices, quote conversion, and payment reconciliation.", false, true, [ModuleKeys.Products]),
        new(ModuleKeys.Products, "Products", "Revenue", "SKU catalog, pricing, tax rates, and categories.", false, true, []),
        new(ModuleKeys.Reports, "Reports", "Insights", "Revenue trends, funnels, leaderboards, and support analytics.", false, true, []),
        new(ModuleKeys.Automations, "Automations", "Platform", "Rule-based triggers and autonomous revops workers.", false, true, []),
        new(ModuleKeys.Email, "Email", "Communication", "SMTP/IMAP mailboxes, durable outbox, and inbound threading.", false, true, []),
        new(ModuleKeys.Orders, "Orders", "Operations", "Sales & work orders with QR customer tracking (Phase 2).", false, false, [ModuleKeys.Products]),
        new(ModuleKeys.Warehouse, "Warehouse", "Operations", "Multi-location stock ledger and reservations (Phase 2).", false, false, [ModuleKeys.Products]),
        new(ModuleKeys.Finance, "Finance", "Operations", "Immutable cashbook, expenses, budgets, and P&L (Phase 2).", false, false, []),
        new(ModuleKeys.Labels, "Labels", "Operations", "Barcode & QR label printing and scanner lookup (Phase 2).", false, false, [ModuleKeys.Warehouse]),
    ];

    public static readonly IReadOnlyDictionary<string, ModuleDescriptor> ByKey =
        All.ToDictionary(m => m.Key, StringComparer.OrdinalIgnoreCase);

    public static readonly IReadOnlyDictionary<string, string[]> Presets =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["AllInOne"] = All.Select(m => m.Key).ToArray(),
            ["B2BSaaS"] =
            [
                ModuleKeys.Accounts, ModuleKeys.Contacts, ModuleKeys.Leads, ModuleKeys.Deals,
                ModuleKeys.Activities, ModuleKeys.Calendar, ModuleKeys.Tickets, ModuleKeys.Quotes,
                ModuleKeys.Invoices, ModuleKeys.Products, ModuleKeys.Reports, ModuleKeys.Automations, ModuleKeys.Email
            ],
            ["Agency"] =
            [
                ModuleKeys.Accounts, ModuleKeys.Contacts, ModuleKeys.Leads, ModuleKeys.Deals,
                ModuleKeys.Activities, ModuleKeys.Calendar, ModuleKeys.Quotes, ModuleKeys.Invoices,
                ModuleKeys.Products, ModuleKeys.Reports, ModuleKeys.Email
            ],
            ["RepairBench"] =
            [
                ModuleKeys.Accounts, ModuleKeys.Contacts, ModuleKeys.Deals, ModuleKeys.Activities,
                ModuleKeys.Tickets, ModuleKeys.Products, ModuleKeys.Orders, ModuleKeys.Warehouse,
                ModuleKeys.Labels, ModuleKeys.Finance, ModuleKeys.Invoices
            ],
            ["RetailWholesale"] =
            [
                ModuleKeys.Accounts, ModuleKeys.Contacts, ModuleKeys.Deals, ModuleKeys.Products,
                ModuleKeys.Quotes, ModuleKeys.Invoices, ModuleKeys.Orders, ModuleKeys.Warehouse,
                ModuleKeys.Labels, ModuleKeys.Finance, ModuleKeys.Reports
            ],
        };
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireModuleAttribute(string moduleKey) : Attribute, IAsyncActionFilter
{
    public string ModuleKey { get; } = moduleKey;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<HelixDbContext>();
        var row = await db.OrganizationModules.AsNoTracking()
            .FirstOrDefaultAsync(m => m.ModuleKey == ModuleKey);

        var enabled = row?.IsEnabled ?? (ModuleCatalog.ByKey.TryGetValue(ModuleKey, out var d) && d.DefaultEnabled);
        if (!enabled)
        {
            context.Result = new ObjectResult(new
            {
                message = $"The '{ModuleKey}' module is currently disabled for this workspace."
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        await next();
    }
}
