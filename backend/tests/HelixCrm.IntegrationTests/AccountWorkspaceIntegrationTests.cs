using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HelixCrm.Api.Common;
using HelixCrm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.IntegrationTests;

[Collection("postgres")]
public class AccountWorkspaceIntegrationTests(HelixApiFixture fixture)
{
    [PostgresFact]
    public async Task Account_detail_aggregates_workspace_data()
    {
        var organization = await fixture.GetSeededOrganizationAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        Guid accountId;
        string ticketNumber;

        await using (var db = fixture.CreateDbContext(organization.Id))
        {
            var pipeline = await db.Pipelines.Include(p => p.Stages).FirstAsync(p => p.IsDefault);
            var stage = pipeline.Stages.OrderBy(s => s.SortOrder).First();
            var admin = await db.Users.SingleAsync(u => u.Email == "avery@helixcrm.dev");
            var now = DateTime.UtcNow;

            var account = new Account
            {
                OrganizationId = organization.Id,
                Name = $"Workspace Account {tag}",
                Status = "Active",
                OwnerId = admin.Id
            };
            var contact = new Contact
            {
                OrganizationId = organization.Id,
                FirstName = "Wanda",
                LastName = "Workspace",
                Email = $"wanda.{tag}@example.test",
                AccountId = account.Id,
                OwnerId = admin.Id,
                IsPrimary = true
            };
            var openDeal = new Deal
            {
                OrganizationId = organization.Id,
                AccountId = account.Id,
                PrimaryContactId = contact.Id,
                Name = $"Open deal {tag}",
                Amount = 100m,
                Currency = CurrencyCatalog.Default,
                PipelineId = pipeline.Id,
                StageId = stage.Id,
                Status = DealStatus.Open,
                OwnerId = admin.Id
            };
            var wonDeal = new Deal
            {
                OrganizationId = organization.Id,
                AccountId = account.Id,
                PrimaryContactId = contact.Id,
                Name = $"Won deal {tag}",
                Amount = 40m,
                Currency = CurrencyCatalog.Default,
                PipelineId = pipeline.Id,
                StageId = pipeline.Stages.First(s => s.IsWon).Id,
                Status = DealStatus.Won,
                ClosedAt = now.AddDays(-2),
                OwnerId = admin.Id
            };

            var paidInvoice = new Invoice
            {
                OrganizationId = organization.Id,
                AccountId = account.Id,
                ContactId = contact.Id,
                Number = $"INV-WS-{tag}-1",
                Status = InvoiceStatus.Paid,
                IssueDate = now.AddDays(-20),
                DueDate = now.AddDays(-5),
                Currency = CurrencyCatalog.Default,
                Subtotal = 60m,
                Total = 60m,
                AmountPaid = 60m,
                BalanceDue = 0m
            };
            paidInvoice.Payments.Add(new InvoicePayment
            {
                OrganizationId = organization.Id,
                Amount = 60m,
                PaymentDate = now.AddDays(-10)
            });

            var sentInvoice = new Invoice
            {
                OrganizationId = organization.Id,
                AccountId = account.Id,
                ContactId = contact.Id,
                Number = $"INV-WS-{tag}-2",
                Status = InvoiceStatus.Sent,
                IssueDate = now.AddDays(-12),
                DueDate = now.AddDays(18),
                Currency = CurrencyCatalog.Default,
                Subtotal = 50m,
                Total = 50m,
                AmountPaid = 0m,
                BalanceDue = 50m
            };

            var overdueInvoice = new Invoice
            {
                OrganizationId = organization.Id,
                AccountId = account.Id,
                ContactId = contact.Id,
                Number = $"INV-WS-{tag}-3",
                Status = InvoiceStatus.Sent,
                IssueDate = now.AddDays(-40),
                DueDate = now.AddDays(-10),
                Currency = CurrencyCatalog.Default,
                Subtotal = 25m,
                Total = 25m,
                AmountPaid = 0m,
                BalanceDue = 25m
            };

            ticketNumber = $"T-WS-{tag}";
            var ticket = new Ticket
            {
                OrganizationId = organization.Id,
                Number = ticketNumber,
                Subject = "Workspace inbound ticket",
                Status = TicketStatus.Open,
                Priority = "Urgent",
                AccountId = account.Id,
                ContactId = contact.Id
            };

            // Ticket-linked inbound: no contact link and a sender that is NOT a
            // contact email, so it can only be derived through the ticket.
            var inbound = new EmailMessage
            {
                OrganizationId = organization.Id,
                Direction = EmailDirection.Inbound,
                Status = EmailStatus.Received,
                FromAddress = $"visitor.{tag}@example.test",
                ToAddress = "support@northstar.test",
                Subject = "Re: where is my order",
                RelatedType = EntityTypes.Ticket,
                RelatedId = ticket.Id,
                ContactId = null,
                ReceivedAt = now.AddMinutes(-5)
            };

            // Inbound matched only by the contact's email address: no ticket link,
            // no contact id, no account link.
            var contactInbound = new EmailMessage
            {
                OrganizationId = organization.Id,
                Direction = EmailDirection.Inbound,
                Status = EmailStatus.Review,
                FromAddress = $"wanda.{tag}@example.test",
                ToAddress = "support@northstar.test",
                Subject = "Question from a contact",
                ContactId = null,
                ReceivedAt = now.AddMinutes(-4)
            };

            var outbound = new EmailMessage
            {
                OrganizationId = organization.Id,
                Direction = EmailDirection.Outbound,
                Status = EmailStatus.Sent,
                FromAddress = "avery@helixcrm.dev",
                ToAddress = $"wanda.{tag}@example.test",
                Subject = "Your proposal",
                RelatedType = EntityTypes.Account,
                RelatedId = account.Id,
                ContactId = contact.Id,
                SentAt = now.AddMinutes(-30)
            };

            // A second account in the SAME organization. Its mail must never leak
            // into the first account's workspace.
            var otherAccount = new Account
            {
                OrganizationId = organization.Id,
                Name = $"Other Workspace Account {tag}",
                Status = "Active",
                OwnerId = admin.Id
            };
            var otherContact = new Contact
            {
                OrganizationId = organization.Id,
                FirstName = "Owen",
                LastName = "Other",
                Email = $"other.{tag}@example.test",
                AccountId = otherAccount.Id,
                OwnerId = admin.Id,
                IsPrimary = true
            };
            var otherInbound = new EmailMessage
            {
                OrganizationId = organization.Id,
                Direction = EmailDirection.Inbound,
                Status = EmailStatus.Review,
                FromAddress = $"other.{tag}@example.test",
                ToAddress = "support@northstar.test",
                Subject = "Other account inbound",
                ReceivedAt = now.AddMinutes(-3)
            };
            var otherOutbound = new EmailMessage
            {
                OrganizationId = organization.Id,
                Direction = EmailDirection.Outbound,
                Status = EmailStatus.Sent,
                FromAddress = "avery@helixcrm.dev",
                ToAddress = $"other.{tag}@example.test",
                Subject = "Other account outbound",
                RelatedType = EntityTypes.Account,
                RelatedId = otherAccount.Id,
                ContactId = otherContact.Id,
                SentAt = now.AddMinutes(-2)
            };

            var attachment = new Attachment
            {
                OrganizationId = organization.Id,
                RelatedType = EntityTypes.Account,
                RelatedId = account.Id,
                FileName = "proposal.pdf",
                ContentType = "application/pdf",
                SizeBytes = 1234,
                StorageKey = $"test/{tag}.pdf",
                Sha256Hash = "",
                CreatedById = admin.Id,
                CreatedAt = now.AddMinutes(-1)
            };

            db.Accounts.Add(account);
            db.Accounts.Add(otherAccount);
            db.Contacts.Add(contact);
            db.Contacts.Add(otherContact);
            db.Deals.AddRange(openDeal, wonDeal);
            db.Invoices.AddRange(paidInvoice, sentInvoice, overdueInvoice);
            db.Tickets.Add(ticket);
            db.EmailMessages.AddRange(inbound, contactInbound, outbound, otherInbound, otherOutbound);
            db.Attachments.Add(attachment);
            await db.SaveChangesAsync();

            accountId = account.Id;
        }

        var client = await fixture.LoginAsAdminAsync();
        var response = await client.GetAsync($"/api/v1/accounts/{accountId}");
        response.EnsureSuccessStatusCode();

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;

        // Additive: existing fields are still there.
        Assert.Equal($"Workspace Account {tag}", root.GetProperty("name").GetString());
        Assert.Single(root.GetProperty("contacts").EnumerateArray());

        var kpis = root.GetProperty("kpis");
        Assert.Equal(100m, kpis.GetProperty("openPipeline").GetDecimal());
        Assert.Equal(1, kpis.GetProperty("openDealCount").GetInt32());
        Assert.Equal(60m, kpis.GetProperty("wonRevenue").GetDecimal());
        Assert.Equal(75m, kpis.GetProperty("outstandingAr").GetDecimal());
        Assert.Equal(1, kpis.GetProperty("openTicketCount").GetInt32());
        Assert.Equal(1, kpis.GetProperty("urgentTicketCount").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, kpis.GetProperty("lastActivityAt").ValueKind);

        var invoices = root.GetProperty("invoices").EnumerateArray().ToList();
        Assert.Equal(3, invoices.Count);

        var emails = root.GetProperty("emails").EnumerateArray().ToList();

        // Ticket-derived inbound: no contact link, sender is not a contact email.
        Assert.Contains(emails, e =>
            e.GetProperty("direction").GetString() == EmailDirection.Inbound
            && e.GetProperty("subject").GetString() == "Re: where is my order"
            && e.GetProperty("ticketNumber").GetString() == ticketNumber);

        // Contact-email-derived inbound: no ticket link at all.
        Assert.Contains(emails, e =>
            e.GetProperty("direction").GetString() == EmailDirection.Inbound
            && e.GetProperty("subject").GetString() == "Question from a contact"
            && e.GetProperty("ticketId").ValueKind == JsonValueKind.Null);

        Assert.Contains(emails, e =>
            e.GetProperty("direction").GetString() == EmailDirection.Outbound
            && e.GetProperty("subject").GetString() == "Your proposal");

        // Another account's mail in the same org must not leak in.
        Assert.DoesNotContain(emails, e =>
            e.GetProperty("subject").GetString() is "Other account inbound" or "Other account outbound");

        // Every email carries a timestamp for the timeline.
        Assert.All(emails, e => Assert.NotEqual(JsonValueKind.Undefined, e.GetProperty("createdAt").ValueKind));

        var attachments = root.GetProperty("attachments").EnumerateArray().ToList();
        Assert.Single(attachments);
        Assert.Equal("proposal.pdf", attachments[0].GetProperty("fileName").GetString());
        Assert.Equal("Avery Morgan", attachments[0].GetProperty("uploadedByName").GetString());

        var health = root.GetProperty("health");
        Assert.Equal(75, health.GetProperty("score").GetInt32());
        Assert.Equal("Watch", health.GetProperty("label").GetString());
        var reasons = health.GetProperty("reasons").EnumerateArray().Select(r => r.GetString()).ToList();
        Assert.Contains("Urgent tickets open", reasons);
        Assert.Contains("Overdue invoices", reasons);
    }

    [PostgresFact]
    public async Task Account_detail_returns_404_for_another_workspaces_account()
    {
        var otherOrganization = new Organization
        {
            Name = "Workspace Isolation",
            Slug = $"workspace-isolation-{Guid.NewGuid():N}"
        };
        Guid foreignAccountId;

        await using (var db = fixture.CreateDbContext(otherOrganization.Id))
        {
            db.Organizations.Add(otherOrganization);
            var account = new Account
            {
                OrganizationId = otherOrganization.Id,
                Name = "Foreign Workspace Account",
                Status = "Active"
            };
            db.Accounts.Add(account);
            await db.SaveChangesAsync();
            foreignAccountId = account.Id;
        }

        var client = await fixture.LoginAsAdminAsync();
        var response = await client.GetAsync($"/api/v1/accounts/{foreignAccountId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
