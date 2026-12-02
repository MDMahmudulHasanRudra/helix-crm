namespace HelixCrm.Api.Domain;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Rep = "Rep";
    public static readonly string[] All = [Admin, Manager, Rep];
}

public static class LeadStatus
{
    public const string New = "New";
    public const string Contacted = "Contacted";
    public const string Qualified = "Qualified";
    public const string Unqualified = "Unqualified";
    public const string Converted = "Converted";
    public static readonly string[] All = [New, Contacted, Qualified, Unqualified, Converted];
}

public static class DealStatus
{
    public const string Open = "Open";
    public const string Won = "Won";
    public const string Lost = "Lost";
}

public static class ActivityType
{
    public const string Call = "Call";
    public const string Email = "Email";
    public const string Meeting = "Meeting";
    public const string Task = "Task";
    public const string Note = "Note";
    public static readonly string[] All = [Call, Email, Meeting, Task, Note];
}

public static class ActivityStatus
{
    public const string Open = "Open";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
}

public static class TicketStatus
{
    public const string Open = "Open";
    public const string Pending = "Pending";
    public const string Resolved = "Resolved";
    public const string Closed = "Closed";
    public static readonly string[] All = [Open, Pending, Resolved, Closed];
}

public static class QuoteStatus
{
    public const string Draft = "Draft";
    public const string Sent = "Sent";
    public const string Accepted = "Accepted";
    public const string Declined = "Declined";
    public static readonly string[] All = [Draft, Sent, Accepted, Declined];
}

public static class InvoiceStatus
{
    public const string Draft = "Draft";
    public const string Sent = "Sent";
    public const string Paid = "Paid";
    public const string PartiallyPaid = "PartiallyPaid";
    public const string Overdue = "Overdue";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Draft, Sent, Paid, PartiallyPaid, Overdue, Cancelled];
}

public static class AutomationEvents
{
    public const string LeadCreated = "LeadCreated";
    public const string DealWon = "DealWon";
    public const string TicketCreated = "TicketCreated";
    public const string QuoteAccepted = "QuoteAccepted";
    public static readonly string[] All = [LeadCreated, DealWon, TicketCreated, QuoteAccepted];
}

public static class EntityTypes
{
    public const string Account = "Account";
    public const string Contact = "Contact";
    public const string Lead = "Lead";
    public const string Deal = "Deal";
    public const string Ticket = "Ticket";
    public static readonly string[] All = [Account, Contact, Lead, Deal];
    public static readonly string[] RelationshipAll = [Account, Contact, Lead, Deal, Ticket];
}

public static class DuplicateStatus
{
    public const string Pending = "Pending";
    public const string Merged = "Merged";
    public const string Dismissed = "Dismissed";
    public static readonly string[] All = [Pending, Merged, Dismissed];
}

public static class EmailDirection
{
    public const string Outbound = "Outbound";
    public const string Inbound = "Inbound";
    public static readonly string[] All = [Outbound, Inbound];
}

public static class EmailStatus
{
    public const string Queued = "Queued";
    public const string Sending = "Sending";
    public const string Sent = "Sent";
    public const string Failed = "Failed";
    public const string Suppressed = "Suppressed";
    public const string Received = "Received";
    public const string Review = "Review";
    public const string Dismissed = "Dismissed";
    public static readonly string[] All =
        [Queued, Sending, Sent, Failed, Suppressed, Received, Review, Dismissed];
    public static readonly string[] Outbound = [Queued, Sending, Sent, Failed, Suppressed];
}

public static class EmailSuppressionReason
{
    public const string Unsubscribed = "Unsubscribed";
    public const string Bounced = "Bounced";
    public const string Complaint = "Complaint";
    public const string Manual = "Manual";
    public static readonly string[] All = [Unsubscribed, Bounced, Complaint, Manual];
}

public static class EmailSecurity
{
    public const string None = "None";
    public const string StartTls = "StartTls";
    public const string SslOnConnect = "SslOnConnect";
    public static readonly string[] All = [None, StartTls, SslOnConnect];
}

public static class LeadRoutingState
{
    public const string Unrouted = "Unrouted";
    public const string Assigned = "Assigned";
    public const string AutoRouted = "AutoRouted";
    public const string SdrQueue = "SdrQueue";
}

public static class ModuleKeys
{
    public const string Accounts = "accounts";
    public const string Contacts = "contacts";
    public const string Leads = "leads";
    public const string Deals = "deals";
    public const string Activities = "activities";
    public const string Calendar = "calendar";
    public const string Tickets = "tickets";
    public const string Quotes = "quotes";
    public const string Invoices = "invoices";
    public const string Products = "products";
    public const string Reports = "reports";
    public const string Automations = "automations";
    public const string Email = "email";
    public const string Orders = "orders";
    public const string Warehouse = "warehouse";
    public const string Finance = "finance";
    public const string Labels = "labels";
    public const string Marketing = "marketing";
    public const string Portal = "portal";
    public const string KnowledgeBase = "knowledge_base";
    public const string Workflows = "workflows";
    public const string AiCopilot = "ai_copilot";
}

public static class RecordScopes
{
    public const string All = "All";
    public const string Team = "Team";
    public const string Own = "Own";
    public static readonly string[] AllScopes = [All, Team, Own];
}

public static class FieldAccessLevels
{
    public const string ReadWrite = "ReadWrite";
    public const string ReadOnly = "ReadOnly";
    public const string Hidden = "Hidden";
    public static readonly string[] All = [ReadWrite, ReadOnly, Hidden];
}
