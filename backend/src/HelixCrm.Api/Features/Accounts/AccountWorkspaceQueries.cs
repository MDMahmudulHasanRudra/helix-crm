using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Accounts;

/// <summary>
/// Read queries that assemble the account workspace. Everything is implicitly
/// scoped to the signed-in organization by the <see cref="OrgEntity"/> global
/// query filter, and every collection is ordered and capped.
/// </summary>
public static class AccountWorkspaceQueries
{
    public const int EmailCap = 200;
    public const int AttachmentCap = 100;

    public static Task<List<AccountsController.InvoiceRefDto>> InvoicesAsync(HelixDbContext db, Guid accountId) =>
        db.Invoices.AsNoTracking()
            .Where(i => i.AccountId == accountId)
            .OrderByDescending(i => i.IssueDate)
            .Select(i => new AccountsController.InvoiceRefDto(
                i.Id, i.Number, i.Status, i.Total, i.AmountPaid, i.BalanceDue,
                i.Currency, i.IssueDate, i.DueDate))
            .ToListAsync();

    public static async Task<List<AccountsController.AttachmentRefDto>> AttachmentsAsync(
        HelixDbContext db, Guid accountId)
    {
        var rows = await db.Attachments.AsNoTracking()
            .Where(a => a.RelatedType == EntityTypes.Account && a.RelatedId == accountId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(AttachmentCap)
            .Select(a => new { a.Id, a.FileName, a.ContentType, a.SizeBytes, a.CreatedById, a.CreatedAt })
            .ToListAsync();

        var uploaderIds = rows
            .Where(r => r.CreatedById.HasValue)
            .Select(r => r.CreatedById!.Value)
            .Distinct()
            .ToList();

        var uploaders = uploaderIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await db.Users.AsNoTracking()
                    .Where(u => uploaderIds.Contains(u.Id))
                    .Select(u => new { u.Id, u.FirstName, u.LastName })
                    .ToListAsync())
                .ToDictionary(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim());

        return rows.Select(r => new AccountsController.AttachmentRefDto(
            r.Id,
            r.FileName,
            r.ContentType,
            r.SizeBytes,
            r.CreatedById.HasValue && uploaders.TryGetValue(r.CreatedById.Value, out var name) ? name : "",
            r.CreatedAt)).ToList();
    }

    public static async Task<List<AccountsController.EmailRefDto>> EmailsAsync(HelixDbContext db, Guid accountId)
    {
        var contactIds = await ContactIdsAsync(db, accountId);
        var ticketRows = await db.Tickets.AsNoTracking()
            .Where(t => t.AccountId == accountId)
            .Select(t => new { t.Id, t.Number })
            .ToListAsync();
        var ticketIds = ticketRows.Select(t => t.Id).ToList();
        var ticketNumbers = ticketRows.ToDictionary(t => t.Id, t => t.Number);

        var rows = await AccountEmails(db, accountId, contactIds, ticketIds)
            .OrderByDescending(e => e.ReceivedAt ?? e.SentAt ?? e.CreatedAt)
            .Take(EmailCap)
            .Select(e => new
            {
                e.Id,
                e.Direction,
                e.Status,
                e.Subject,
                e.FromAddress,
                e.ToAddress,
                e.ContactId,
                e.SentAt,
                e.ReceivedAt,
                e.RelatedType,
                e.RelatedId
            })
            .ToListAsync();

        // Defensive: a row can satisfy more than one branch of the predicate.
        var emails = rows.GroupBy(e => e.Id).Select(g => g.First()).ToList();

        var referencedContactIds = emails
            .Where(e => e.ContactId.HasValue)
            .Select(e => e.ContactId!.Value)
            .Distinct()
            .ToList();
        var contactNames = referencedContactIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await db.Contacts.AsNoTracking()
                    .Where(c => referencedContactIds.Contains(c.Id))
                    .Select(c => new { c.Id, c.FirstName, c.LastName })
                    .ToListAsync())
                .ToDictionary(c => c.Id, c => $"{c.FirstName} {c.LastName}".Trim());

        return emails.Select(e =>
        {
            var ticketId = e.RelatedType == EntityTypes.Ticket ? e.RelatedId : null;
            var ticketNumber = ticketId.HasValue && ticketNumbers.TryGetValue(ticketId.Value, out var number)
                ? number
                : null;
            var contactName = e.ContactId.HasValue && contactNames.TryGetValue(e.ContactId.Value, out var name)
                ? name
                : null;

            return new AccountsController.EmailRefDto(
                e.Id, e.Direction, e.Status, e.Subject, e.FromAddress, e.ToAddress,
                contactName, e.SentAt, e.ReceivedAt, ticketId, ticketNumber);
        }).ToList();
    }

    public static async Task<AccountsController.AccountKpisDto> KpisAsync(HelixDbContext db, Guid accountId)
    {
        var openDeals = db.Deals.AsNoTracking()
            .Where(d => d.AccountId == accountId && d.Status == DealStatus.Open);
        var openDealCount = await openDeals.CountAsync();
        var openPipeline = await openDeals.SumAsync(d => (decimal?)d.Amount) ?? 0m;

        // Received cash: every payment recorded against this account's invoices.
        var invoiceIds = db.Invoices.AsNoTracking()
            .Where(i => i.AccountId == accountId)
            .Select(i => i.Id);
        var wonRevenue = await db.InvoicePayments.AsNoTracking()
            .Where(p => invoiceIds.Contains(p.InvoiceId))
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        var outstandingAr = await db.Invoices.AsNoTracking()
            .Where(i => i.AccountId == accountId
                && (i.Status == InvoiceStatus.Sent
                    || i.Status == InvoiceStatus.PartiallyPaid
                    || i.Status == InvoiceStatus.Overdue))
            .SumAsync(i => (decimal?)i.BalanceDue) ?? 0m;

        var openTickets = db.Tickets.AsNoTracking()
            .Where(t => t.AccountId == accountId
                && (t.Status == TicketStatus.Open || t.Status == TicketStatus.Pending));
        var openTicketCount = await openTickets.CountAsync();
        var urgentTicketCount = await openTickets.CountAsync(t => t.Priority == "Urgent");

        var lastActivityAt = await db.Activities.AsNoTracking()
            .Where(a => a.RelatedType == EntityTypes.Account && a.RelatedId == accountId)
            .MaxAsync(a => (DateTime?)a.CreatedAt);
        var lastEmailAt = await LastEmailAtAsync(db, accountId);
        if (lastEmailAt is not null && (lastActivityAt is null || lastEmailAt > lastActivityAt))
            lastActivityAt = lastEmailAt;

        return new AccountsController.AccountKpisDto(
            openPipeline, openDealCount, wonRevenue, outstandingAr,
            openTicketCount, urgentTicketCount, lastActivityAt);
    }

    private static Task<List<Guid>> ContactIdsAsync(HelixDbContext db, Guid accountId) =>
        db.Contacts.AsNoTracking()
            .Where(c => c.AccountId == accountId)
            .Select(c => c.Id)
            .ToListAsync();

    private static async Task<DateTime?> LastEmailAtAsync(HelixDbContext db, Guid accountId)
    {
        var contactIds = await ContactIdsAsync(db, accountId);
        var ticketIds = await db.Tickets.AsNoTracking()
            .Where(t => t.AccountId == accountId)
            .Select(t => t.Id)
            .ToListAsync();

        return await AccountEmails(db, accountId, contactIds, ticketIds)
            .MaxAsync(e => (DateTime?)(e.ReceivedAt ?? e.SentAt ?? e.CreatedAt));
    }

    /// <summary>
    /// Outbound mail is linked directly to the account or to one of its contacts.
    /// Inbound mail is derived (no schema change) by joining through the account's tickets.
    /// </summary>
    private static IQueryable<EmailMessage> AccountEmails(
        HelixDbContext db, Guid accountId, IReadOnlyList<Guid> contactIds, IReadOnlyList<Guid> ticketIds) =>
        db.EmailMessages.AsNoTracking().Where(e =>
            (e.Direction == EmailDirection.Outbound
                && ((e.RelatedType == EntityTypes.Account && e.RelatedId == accountId)
                    || (e.ContactId != null && contactIds.Contains(e.ContactId.Value))))
            || (e.Direction == EmailDirection.Inbound
                && e.RelatedId != null && ticketIds.Contains(e.RelatedId.Value)));
}
