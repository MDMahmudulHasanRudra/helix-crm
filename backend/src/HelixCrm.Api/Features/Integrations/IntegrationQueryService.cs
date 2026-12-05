using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Integrations;

public sealed record HostPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public sealed record ContactSummary(Guid Id, string Name, string? Company, string? Title, string? Email, string? Phone, string? Mobile);

public sealed record PhoneEntry(string Type, string Number);

public sealed record PersonRef(Guid Id, string Name);

public sealed record ContactDetail(Guid Id, string Name, string FirstName, string LastName, string? Title, string? Department,
    string? Company, Guid? AccountId, string? AccountStatus, string[] Emails, PhoneEntry[] Phones, PersonRef? Owner,
    string[] Tags, bool IsPrimary, string? City, string? Country, DateTime CreatedAt, DateTime UpdatedAt, DateTime? LastActivityAt);

public sealed record DealItem(Guid Id, string Title, string? Pipeline, string? Stage, string Status, int Probability,
    string Amount, long AmountMinor, string Currency, DateTime? ExpectedCloseDate, DateTime? ClosedAt, string Relation,
    string? AccountName, string? OwnerName, DateTime UpdatedAt);

public sealed record ActivityItem(Guid Id, string Type, string Subject, string Status, string? Summary, DateTime? DueAt,
    DateTime? CompletedAt, DateTime CreatedAt, string? Outcome, int? DurationMinutes, string? OwnerName);

/// <summary>
/// The read-only questions a host can ask about a workspace's contacts. Every query runs on the workspace of the
/// key (the <c>org</c> claim feeds the context's global tenant filter) and also names that workspace explicitly,
/// so isolation does not depend on a single mechanism.
/// </summary>
public sealed class IntegrationQueryService(HelixDbContext db)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;
    private const int SummaryLength = 240;

    public async Task<object> StatusAsync(Guid organizationId, CancellationToken ct)
    {
        var organization = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == organizationId, ct)
            ?? throw IntegrationException.NotFound("The workspace is not available.");
        var connection = await db.HostConnections.AsNoTracking().FirstOrDefaultAsync(c => c.OrganizationId == organizationId, ct);
        return new
        {
            status = connection?.Status ?? "NotConnected",
            apiContractVersion = connection?.ApiContractVersion ?? IntegrationScopes.ContractVersion,
            workspaceId = organization.Id,
            workspaceName = organization.Name,
            currency = organization.Currency,
            scopes = IntegrationScopes.All,
            serverTime = DateTime.UtcNow
        };
    }

    public async Task<HostPage<ContactSummary>> SearchContactsAsync(Guid organizationId, string? q, string? phone, string? email,
        int? page, int? pageSize, CancellationToken ct)
    {
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
        var number = Math.Max(1, page ?? 1);

        IQueryable<Contact> query;
        if (!string.IsNullOrWhiteSpace(phone))
        {
            var tail = PhoneMatch.TailOf(phone)
                ?? throw IntegrationException.Invalid($"phone needs at least {PhoneMatch.MinDigits} digits.");
            var length = tail.Length;
            // Digits only, compared from the end: "+1 (415) 555-1000", "415-555-1000" and "14155551000" are one number.
            query = db.Contacts.FromSqlInterpolated($"""
                SELECT * FROM "Contacts"
                WHERE "OrganizationId" = {organizationId}
                  AND (right(regexp_replace(coalesce("Phone", ''), '\D', '', 'g'), {length}) = {tail}
                    OR right(regexp_replace(coalesce("Mobile", ''), '\D', '', 'g'), {length}) = {tail})
                """);
        }
        else
        {
            query = db.Contacts;
        }

        query = query.AsNoTracking().Where(c => c.OrganizationId == organizationId);

        if (!string.IsNullOrWhiteSpace(email))
        {
            var wanted = email.Trim().ToLowerInvariant();
            query = query.Where(c => c.Email != null && c.Email.ToLower() == wanted);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = "%" + Like(q.Trim().Length > 100 ? q.Trim()[..100] : q.Trim()) + "%";
            query = query.Where(c =>
                EF.Functions.ILike(c.FirstName + " " + c.LastName, pattern)
                || (c.Email != null && EF.Functions.ILike(c.Email, pattern))
                || (c.Account != null && EF.Functions.ILike(c.Account.Name, pattern)));
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id)
            .Skip((number - 1) * size).Take(size)
            .Select(c => new
            {
                c.Id, c.FirstName, c.LastName, Company = c.Account != null ? c.Account.Name : null,
                c.Title, c.Email, c.Phone, c.Mobile
            })
            .ToListAsync(ct);

        var items = rows.Select(c => new ContactSummary(c.Id, FullName(c.FirstName, c.LastName), c.Company, c.Title,
            c.Email, c.Phone, c.Mobile)).ToList();
        return new HostPage<ContactSummary>(items, number, size, total, (int)Math.Ceiling(total / (double)size));
    }

    public async Task<ContactDetail> GetContactAsync(Guid organizationId, Guid id, CancellationToken ct)
    {
        var row = await db.Contacts.AsNoTracking()
            .Where(c => c.OrganizationId == organizationId && c.Id == id)
            .Select(c => new
            {
                Contact = c,
                Company = c.Account != null ? c.Account.Name : null,
                AccountStatus = c.Account != null ? c.Account.Status : null,
                OwnerName = c.Owner != null ? c.Owner.FirstName + " " + c.Owner.LastName : null
            })
            .FirstOrDefaultAsync(ct)
            ?? throw IntegrationException.NotFound("Contact not found.");
        var c = row.Contact;

        var lastCreated = await db.Activities.Where(a => a.OrganizationId == organizationId
                && a.RelatedType == EntityTypes.Contact && a.RelatedId == id)
            .MaxAsync(a => (DateTime?)a.CreatedAt, ct);
        var lastCompleted = await db.Activities.Where(a => a.OrganizationId == organizationId
                && a.RelatedType == EntityTypes.Contact && a.RelatedId == id)
            .MaxAsync(a => a.CompletedAt, ct);
        var last = lastCreated is null ? lastCompleted : lastCompleted is null ? lastCreated : lastCreated > lastCompleted ? lastCreated : lastCompleted;

        var phones = new List<PhoneEntry>();
        if (!string.IsNullOrWhiteSpace(c.Phone)) phones.Add(new PhoneEntry("phone", c.Phone.Trim()));
        if (!string.IsNullOrWhiteSpace(c.Mobile)) phones.Add(new PhoneEntry("mobile", c.Mobile.Trim()));

        return new ContactDetail(c.Id, FullName(c.FirstName, c.LastName), c.FirstName, c.LastName, c.Title, c.Department,
            row.Company, c.AccountId, row.AccountStatus,
            string.IsNullOrWhiteSpace(c.Email) ? [] : [c.Email.Trim()],
            phones.ToArray(),
            c.OwnerId is { } ownerId ? new PersonRef(ownerId, (row.OwnerName ?? "").Trim()) : null,
            Json.StringList(c.TagsJson).ToArray(), c.IsPrimary, c.City, c.Country, c.CreatedAt, c.UpdatedAt, last);
    }

    public async Task<HostPage<DealItem>> GetDealsAsync(Guid organizationId, Guid contactId, int? page, int? pageSize, CancellationToken ct)
    {
        var accountId = await RequireContactAsync(organizationId, contactId, ct);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
        var number = Math.Max(1, page ?? 1);

        // The same set the CRM's own contact page shows: deals this person is primary contact on, and the account's.
        var query = db.Deals.AsNoTracking().Where(d => d.OrganizationId == organizationId
            && (d.PrimaryContactId == contactId || (accountId != null && d.AccountId == accountId)));

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(d => d.Status == DealStatus.Open ? 0 : 1).ThenByDescending(d => d.UpdatedAt).ThenBy(d => d.Id)
            .Skip((number - 1) * size).Take(size)
            .Select(d => new
            {
                d.Id, d.Name, Pipeline = d.Pipeline != null ? d.Pipeline.Name : null, Stage = d.Stage != null ? d.Stage.Name : null,
                d.Status, d.Probability, d.Amount, d.Currency, d.ExpectedCloseDate, d.ClosedAt,
                Primary = d.PrimaryContactId == contactId,
                AccountName = d.Account != null ? d.Account.Name : null,
                OwnerName = d.Owner != null ? d.Owner.FirstName + " " + d.Owner.LastName : null,
                d.UpdatedAt
            })
            .ToListAsync(ct);

        var items = rows.Select(d => new DealItem(d.Id, d.Name, d.Pipeline, d.Stage, d.Status, d.Probability,
            Money.Text(d.Amount, d.Currency), Money.ToMinor(d.Amount, d.Currency), d.Currency, d.ExpectedCloseDate, d.ClosedAt,
            d.Primary ? "primaryContact" : "account", d.AccountName, d.OwnerName?.Trim(), d.UpdatedAt)).ToList();
        return new HostPage<DealItem>(items, number, size, total, (int)Math.Ceiling(total / (double)size));
    }

    public async Task<IReadOnlyList<ActivityItem>> GetActivitiesAsync(Guid organizationId, Guid contactId, int? limit, CancellationToken ct)
    {
        await RequireContactAsync(organizationId, contactId, ct);
        var take = Math.Clamp(limit ?? 10, 1, MaxPageSize);

        var rows = await db.Activities.AsNoTracking()
            .Where(a => a.OrganizationId == organizationId && a.RelatedType == EntityTypes.Contact && a.RelatedId == contactId)
            .OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Id)
            .Take(take)
            .Select(a => new
            {
                a.Id, a.Type, a.Subject, a.Status, a.Body, a.DueAt, a.CompletedAt, a.CreatedAt, a.Outcome, a.DurationMinutes,
                OwnerName = a.Owner != null ? a.Owner.FirstName + " " + a.Owner.LastName : null
            })
            .ToListAsync(ct);

        return rows.Select(a => new ActivityItem(a.Id, a.Type, a.Subject, a.Status, Summarise(a.Body), a.DueAt, a.CompletedAt,
            a.CreatedAt, a.Outcome, a.DurationMinutes, a.OwnerName?.Trim())).ToList();
    }

    private async Task<Guid?> RequireContactAsync(Guid organizationId, Guid contactId, CancellationToken ct)
    {
        var contact = await db.Contacts.AsNoTracking()
            .Where(c => c.OrganizationId == organizationId && c.Id == contactId)
            .Select(c => new { c.AccountId }).FirstOrDefaultAsync(ct)
            ?? throw IntegrationException.NotFound("Contact not found.");
        return contact.AccountId;
    }

    private static string FullName(string first, string last) => $"{first} {last}".Trim();

    private static string? Summarise(string? body)
    {
        var text = body?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= SummaryLength ? text : text[..SummaryLength] + "…";
    }

    /// <summary>Escapes LIKE wildcards so a search for "50%" means those characters.</summary>
    private static string Like(string value) => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
