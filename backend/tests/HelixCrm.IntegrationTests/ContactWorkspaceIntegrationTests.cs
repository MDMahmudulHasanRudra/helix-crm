using System.Net;
using System.Text.Json;
using HelixCrm.Api.Common;
using HelixCrm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.IntegrationTests;

[Collection("postgres")]
public class ContactWorkspaceIntegrationTests(HelixApiFixture fixture)
{
    [PostgresFact]
    public async Task Contact_detail_aggregates_kpis_and_emails()
    {
        var organization = await fixture.GetSeededOrganizationAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        Guid contactId;
        string contactEmail;

        await using (var db = fixture.CreateDbContext(organization.Id))
        {
            var pipeline = await db.Pipelines.Include(p => p.Stages).FirstAsync(p => p.IsDefault);
            var stage = pipeline.Stages.OrderBy(s => s.SortOrder).First();
            var admin = await db.Users.SingleAsync(u => u.Email == "avery@helixcrm.dev");
            var now = DateTime.UtcNow;

            contactEmail = $"Wanda.Case.{tag}@Example.Test";
            var contact = new Contact
            {
                OrganizationId = organization.Id,
                FirstName = "Wanda",
                LastName = "Casework",
                Email = contactEmail,
                OwnerId = admin.Id
            };
            var openDeal = new Deal
            {
                OrganizationId = organization.Id,
                PrimaryContactId = contact.Id,
                Name = $"Contact open deal {tag}",
                Amount = 100m,
                Currency = CurrencyCatalog.Default,
                PipelineId = pipeline.Id,
                StageId = stage.Id,
                Status = DealStatus.Open,
                OwnerId = admin.Id
            };
            var openTicket = new Ticket
            {
                OrganizationId = organization.Id,
                Number = $"T-CT-{tag}",
                Subject = "Contact open ticket",
                Status = TicketStatus.Open,
                Priority = "Normal",
                ContactId = contact.Id
            };
            var pendingTicket = new Ticket
            {
                OrganizationId = organization.Id,
                Number = $"T-CT-{tag}-P",
                Subject = "Contact pending ticket",
                Status = TicketStatus.Pending,
                Priority = "Normal",
                ContactId = contact.Id
            };
            var resolvedTicket = new Ticket
            {
                OrganizationId = organization.Id,
                Number = $"T-CT-{tag}-R",
                Subject = "Contact resolved ticket",
                Status = TicketStatus.Resolved,
                Priority = "Normal",
                ContactId = contact.Id
            };
            var wonDeal = new Deal
            {
                OrganizationId = organization.Id,
                PrimaryContactId = contact.Id,
                Name = $"Contact won deal {tag}",
                Amount = 500m,
                Currency = CurrencyCatalog.Default,
                PipelineId = pipeline.Id,
                StageId = pipeline.Stages.First(s => s.IsWon).Id,
                Status = DealStatus.Won,
                ClosedAt = now.AddDays(-3),
                OwnerId = admin.Id
            };
            var outbound = new EmailMessage
            {
                OrganizationId = organization.Id,
                Direction = EmailDirection.Outbound,
                Status = EmailStatus.Sent,
                FromAddress = "avery@helixcrm.dev",
                // Deliberately not the contact's address: this row must match by ContactId.
                ToAddress = $"someone.else.{tag}@example.test",
                Subject = "Outbound to the contact",
                ContactId = contact.Id,
                SentAt = now.AddMinutes(-30)
            };
            var outboundViaRelation = new EmailMessage
            {
                OrganizationId = organization.Id,
                Direction = EmailDirection.Outbound,
                Status = EmailStatus.Sent,
                FromAddress = "avery@helixcrm.dev",
                ToAddress = $"anyone.{tag}@example.test",
                Subject = "Outbound linked by relation",
                ContactId = null,
                RelatedType = EntityTypes.Contact,
                RelatedId = contact.Id,
                SentAt = now.AddMinutes(-60)
            };

            // Inbound matched only by the contact's email address, lower-cased and
            // with no contact link, so it can only come from the address match.
            var inbound = new EmailMessage
            {
                OrganizationId = organization.Id,
                Direction = EmailDirection.Inbound,
                Status = EmailStatus.Received,
                FromAddress = contactEmail.ToLowerInvariant(),
                ToAddress = "support@northstar.test",
                Subject = "Inbound from the contact",
                ContactId = null,
                ReceivedAt = now.AddMinutes(-5)
            };

            db.Contacts.Add(contact);
            db.Deals.AddRange(openDeal, wonDeal);
            db.Tickets.AddRange(openTicket, pendingTicket, resolvedTicket);
            db.EmailMessages.AddRange(outbound, outboundViaRelation, inbound);
            await db.SaveChangesAsync();

            contactId = contact.Id;
        }

        var client = await fixture.LoginAsAdminAsync();
        var response = await client.GetAsync($"/api/v1/contacts/{contactId}");
        response.EnsureSuccessStatusCode();

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;

        // Additive: existing fields are still there.
        Assert.Equal("Wanda", root.GetProperty("firstName").GetString());
        Assert.Equal("Casework", root.GetProperty("lastName").GetString());

        var kpis = root.GetProperty("kpis");
        Assert.Equal(1, kpis.GetProperty("openDeals").GetInt32());
        Assert.Equal(100m, kpis.GetProperty("openPipeline").GetDecimal());
        // Open + Pending count; the Resolved ticket must not.
        Assert.Equal(2, kpis.GetProperty("openTickets").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, kpis.GetProperty("lastActivityAt").ValueKind);

        var emails = root.GetProperty("emails").EnumerateArray().ToList();
        Assert.Contains(emails, e =>
            e.GetProperty("direction").GetString() == EmailDirection.Outbound
            && e.GetProperty("subject").GetString() == "Outbound to the contact");
        Assert.Contains(emails, e =>
            e.GetProperty("direction").GetString() == EmailDirection.Outbound
            && e.GetProperty("subject").GetString() == "Outbound linked by relation");
        Assert.Contains(emails, e =>
            e.GetProperty("direction").GetString() == EmailDirection.Inbound
            && e.GetProperty("subject").GetString() == "Inbound from the contact"
            && e.GetProperty("contactName").ValueKind == JsonValueKind.Null);
    }

    [PostgresFact]
    public async Task Contact_detail_includes_contact_attachments()
    {
        var organization = await fixture.GetSeededOrganizationAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        Guid contactId;

        await using (var db = fixture.CreateDbContext(organization.Id))
        {
            var admin = await db.Users.SingleAsync(u => u.Email == "avery@helixcrm.dev");
            var contact = new Contact
            {
                OrganizationId = organization.Id,
                FirstName = "Attach",
                LastName = "Ment",
                Email = $"attach.{tag}@example.test",
                OwnerId = admin.Id
            };
            var attachment = new Attachment
            {
                OrganizationId = organization.Id,
                RelatedType = EntityTypes.Contact,
                RelatedId = contact.Id,
                FileName = "contact-notes.pdf",
                ContentType = "application/pdf",
                SizeBytes = 4321,
                StorageKey = $"test/contact-{tag}.pdf",
                Sha256Hash = "",
                CreatedById = admin.Id
            };

            db.Contacts.Add(contact);
            db.Attachments.Add(attachment);
            await db.SaveChangesAsync();

            contactId = contact.Id;
        }

        var client = await fixture.LoginAsAdminAsync();
        var response = await client.GetAsync($"/api/v1/contacts/{contactId}");
        response.EnsureSuccessStatusCode();

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var attachments = body.RootElement.GetProperty("attachments").EnumerateArray().ToList();

        Assert.Single(attachments);
        Assert.Equal("contact-notes.pdf", attachments[0].GetProperty("fileName").GetString());
        Assert.Equal("Avery Morgan", attachments[0].GetProperty("uploadedByName").GetString());
    }

    [PostgresFact]
    public async Task Contact_detail_returns_404_for_another_workspaces_contact()
    {
        var otherOrganization = new Organization
        {
            Name = "Contact Workspace Isolation",
            Slug = $"contact-workspace-isolation-{Guid.NewGuid():N}"
        };
        Guid foreignContactId;

        await using (var db = fixture.CreateDbContext(otherOrganization.Id))
        {
            db.Organizations.Add(otherOrganization);
            var contact = new Contact
            {
                OrganizationId = otherOrganization.Id,
                FirstName = "Foreign",
                LastName = "Contact",
                Email = "foreign.contact@example.test"
            };
            db.Contacts.Add(contact);
            await db.SaveChangesAsync();
            foreignContactId = contact.Id;
        }

        var client = await fixture.LoginAsAdminAsync();
        var response = await client.GetAsync($"/api/v1/contacts/{foreignContactId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
