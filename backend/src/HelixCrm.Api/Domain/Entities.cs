using HelixCrm.Api.Common;

namespace HelixCrm.Api.Domain;

/// <summary>Every tenant-owned record derives from this. Global query filters enforce
/// organization isolation and soft deletes in one place.</summary>
public abstract class OrgEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public bool IsDeleted { get; set; }
}

public class Organization
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Currency { get; set; } = CurrencyCatalog.Default;
    public string TimeZone { get; set; } = "UTC";
    public string? LogoUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Autonomous engine configuration (per workspace).
    public bool AutonomousEnabled { get; set; } = true;
    public bool AutoRouteLeads { get; set; } = true;
    public int StaleDealDays { get; set; } = 14;
    public int StaleDealProbabilityPenalty { get; set; } = 15;
    public int DataFreshnessDays { get; set; } = 180;
    public int LeadScoreRoutingThreshold { get; set; } = 75;

    // Safety rail for outbound mail; counted per UTC day across all accounts.
    public int EmailDailyLimit { get; set; } = 300;
}

public class User : OrgEntity
{
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Title { get; set; }
    public string? Phone { get; set; }
    public string? AvatarUrl { get; set; }
    public string Role { get; set; } = Roles.Rep;
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }

    // Brute-force protection: consecutive failures lock the account for a short window.
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEndAt { get; set; }

    // Set only for an account a host platform created on a person's first launch ("host:<connection id>" and
    // the host's pseudonymous subject). Such an account has no password anybody knows.
    public string? ExternalIssuer { get; set; }
    public string? ExternalSubject { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
}

public class Pipeline : OrgEntity
{
    public string Name { get; set; } = "";
    public bool IsDefault { get; set; }
    public List<Stage> Stages { get; set; } = [];
}

public class Stage : OrgEntity
{
    public Guid PipelineId { get; set; }
    public Pipeline? Pipeline { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public int Probability { get; set; }
    public string Color { get; set; } = "#6366f1";
    public bool IsWon { get; set; }
    public bool IsLost { get; set; }
}

public class Account : OrgEntity
{
    public string Name { get; set; } = "";
    public string? Domain { get; set; }
    public string? Website { get; set; }
    public string? Industry { get; set; }
    public int? Employees { get; set; }
    public decimal? AnnualRevenue { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Street { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
    public string? Description { get; set; }
    public string Status { get; set; } = "Active";
    public Guid? OwnerId { get; set; }
    public User? Owner { get; set; }
    public string TagsJson { get; set; } = "[]";
    public string CustomDataJson { get; set; } = "{}";

    // Autonomous data hygiene.
    public string EnrichmentDataJson { get; set; } = "{}";
    public int DataFreshnessScore { get; set; } = 100;
    public bool IsDuplicateCandidate { get; set; }

    public List<Contact> Contacts { get; set; } = [];
    public List<Deal> Deals { get; set; } = [];
}

public class Contact : OrgEntity
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Mobile { get; set; }
    public string? Title { get; set; }
    public string? Department { get; set; }
    public Guid? AccountId { get; set; }
    public Account? Account { get; set; }
    public Guid? OwnerId { get; set; }
    public User? Owner { get; set; }
    public string? LinkedInUrl { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? Notes { get; set; }
    public bool IsPrimary { get; set; }
    public string TagsJson { get; set; } = "[]";
    public string CustomDataJson { get; set; } = "{}";

    // Autonomous data hygiene.
    public int DataFreshnessScore { get; set; } = 100;
    public bool IsStale { get; set; }
    public bool IsDuplicateCandidate { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
}

public class Lead : OrgEntity
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Company { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Title { get; set; }
    public string? Website { get; set; }
    public string Source { get; set; } = "Website";
    public string Status { get; set; } = LeadStatus.New;
    public int Score { get; set; }
    public decimal? EstimatedValue { get; set; }
    public Guid? OwnerId { get; set; }
    public User? Owner { get; set; }
    public string? Notes { get; set; }
    public Guid? ConvertedAccountId { get; set; }
    public Guid? ConvertedContactId { get; set; }
    public Guid? ConvertedDealId { get; set; }
    public DateTime? ConvertedAt { get; set; }
    public string TagsJson { get; set; } = "[]";
    public string CustomDataJson { get; set; } = "{}";

    // Autonomous lead scoring & routing.
    public string ScoreBreakdownJson { get; set; } = "{}";
    public DateTime? ScoreUpdatedAt { get; set; }
    public string RoutingState { get; set; } = "Unrouted";

    public string FullName => $"{FirstName} {LastName}".Trim();
}

public class Deal : OrgEntity
{
    public string Name { get; set; } = "";
    public Guid? AccountId { get; set; }
    public Account? Account { get; set; }
    public Guid? PrimaryContactId { get; set; }
    public Contact? PrimaryContact { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public Guid PipelineId { get; set; }
    public Pipeline? Pipeline { get; set; }
    public Guid StageId { get; set; }
    public Stage? Stage { get; set; }
    public int Probability { get; set; }
    public DateTime? ExpectedCloseDate { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string Status { get; set; } = DealStatus.Open;
    public string? Source { get; set; }
    public string? Description { get; set; }
    public string? NextStep { get; set; }
    public Guid? OwnerId { get; set; }
    public User? Owner { get; set; }
    public string TagsJson { get; set; } = "[]";
    public string CustomDataJson { get; set; } = "{}";

    // Autonomous pipeline velocity.
    public DateTime? LastStageMovedAt { get; set; }
    public bool IsStalled { get; set; }
    public int HealthIndex { get; set; } = 100;
    public string? LostReason { get; set; }
}

public class Activity : OrgEntity
{
    public string Type { get; set; } = ActivityType.Task;
    public string Subject { get; set; } = "";
    public string? Body { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string Status { get; set; } = ActivityStatus.Open;
    public string Priority { get; set; } = "Normal";
    public string RelatedType { get; set; } = "Account";
    public Guid RelatedId { get; set; }
    public Guid? OwnerId { get; set; }
    public User? Owner { get; set; }
    public int? DurationMinutes { get; set; }
    public string? Outcome { get; set; }

    // Set when the activity represents a queued or received email.
    public Guid? EmailMessageId { get; set; }
}

public class Ticket : OrgEntity
{
    public string Number { get; set; } = "";
    public string Subject { get; set; } = "";
    public string? Description { get; set; }
    public string Status { get; set; } = TicketStatus.Open;
    public string Priority { get; set; } = "Normal";
    public string Channel { get; set; } = "Email";
    public Guid? AccountId { get; set; }
    public Account? Account { get; set; }
    public Guid? ContactId { get; set; }
    public Contact? Contact { get; set; }
    public Guid? AssigneeId { get; set; }
    public User? Assignee { get; set; }
    public DateTime? FirstResponseAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? SlaDueAt { get; set; }
    public string TagsJson { get; set; } = "[]";

    // Autonomous SLA escalation.
    public bool SlaBreached { get; set; }
    public int EscalationLevel { get; set; }
    public DateTime? SlaWarnedAt { get; set; }
}

public class Product : OrgEntity
{
    public string Name { get; set; } = "";
    public string? Sku { get; set; }
    public string? Description { get; set; }
    public decimal UnitPrice { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal TaxRate { get; set; }
    public string? Category { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Quote : OrgEntity
{
    public string Number { get; set; } = "";
    public Guid? AccountId { get; set; }
    public Account? Account { get; set; }
    public Guid? DealId { get; set; }
    public Deal? Deal { get; set; }
    public Guid? ContactId { get; set; }
    public Contact? Contact { get; set; }
    public string Status { get; set; } = QuoteStatus.Draft;
    public DateTime IssueDate { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiryDate { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal DiscountPercent { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public string? Notes { get; set; }
    public Guid? OwnerId { get; set; }
    public User? Owner { get; set; }
    public List<QuoteLine> Lines { get; set; } = [];
}

public class QuoteLine : OrgEntity
{
    public Guid QuoteId { get; set; }
    public Quote? Quote { get; set; }
    public Guid? ProductId { get; set; }
    public Product? Product { get; set; }
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal LineTotal { get; set; }
}

public class CustomFieldDefinition : OrgEntity
{
    public string EntityType { get; set; } = "";
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public string FieldType { get; set; } = "text";
    public string OptionsJson { get; set; } = "[]";
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Placeholder { get; set; }
    public string? HelpText { get; set; }
}

public class AuditLog : OrgEntity
{
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }
    public string Action { get; set; } = "";
    public string ChangesJson { get; set; } = "{}";
    public string? ActorName { get; set; }
}

public class Notification : OrgEntity
{
    public Guid UserId { get; set; }
    public string Title { get; set; } = "";
    public string? Body { get; set; }
    public string? Link { get; set; }
    public string Type { get; set; } = "info";
    public bool IsRead { get; set; }
}

public class Invoice : OrgEntity
{
    public string Number { get; set; } = "";
    public Guid? AccountId { get; set; }
    public Account? Account { get; set; }
    public Guid? DealId { get; set; }
    public Deal? Deal { get; set; }
    public Guid? QuoteId { get; set; }
    public Quote? Quote { get; set; }
    public Guid? ContactId { get; set; }
    public Contact? Contact { get; set; }
    public string Status { get; set; } = InvoiceStatus.Draft;
    public DateTime IssueDate { get; set; } = DateTime.UtcNow;
    public DateTime? DueDate { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal DiscountPercent { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public string? Notes { get; set; }
    public string? PaymentTerms { get; set; }
    public Guid? OwnerId { get; set; }
    public User? Owner { get; set; }
    public List<InvoiceLine> Lines { get; set; } = [];
    public List<InvoicePayment> Payments { get; set; } = [];
}

public class InvoiceLine : OrgEntity
{
    public Guid InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public Guid? ProductId { get; set; }
    public Product? Product { get; set; }
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal LineTotal { get; set; }
}

public class InvoicePayment : OrgEntity
{
    public Guid InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow;
    public string PaymentMethod { get; set; } = "Bank Transfer";
    public string? Reference { get; set; }
    public string? Notes { get; set; }
}

public class CannedResponse : OrgEntity
{
    public string Title { get; set; } = "";
    public string Shortcut { get; set; } = "";
    public string Content { get; set; } = "";
    public string? Category { get; set; } = "General";
}

public class AutomationRule : OrgEntity
{
    public string Name { get; set; } = "";
    public string EventType { get; set; } = "LeadCreated";
    public string ActionType { get; set; } = "CreateTask";
    public string ActionConfigJson { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public int ExecutionCount { get; set; }
}

/// <summary>
/// A fuzzy-match suggestion produced by the self-healing data hygiene worker.
/// Pending candidates surface on the dashboard for a one-click merge.
/// </summary>
public class DuplicateCandidate : OrgEntity
{
    public string EntityType { get; set; } = EntityTypes.Account;
    public Guid PrimaryId { get; set; }
    public Guid DuplicateId { get; set; }
    public double Similarity { get; set; }
    public string Status { get; set; } = DuplicateStatus.Pending;
    public string Reason { get; set; } = "";
}

/// <summary>
/// A mailbox the workspace sends and polls from. Passwords are stored as
/// DataProtection ciphertext, never as plain text.
/// </summary>
public class EmailAccount : OrgEntity
{
    public string Name { get; set; } = "";
    public string FromName { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string? ReplyToAddress { get; set; }

    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public string SmtpSecurity { get; set; } = EmailSecurity.StartTls;
    public string SmtpUsername { get; set; } = "";
    public string? SmtpPasswordCipher { get; set; }

    public string ImapHost { get; set; } = "";
    public int ImapPort { get; set; } = 993;
    public string ImapSecurity { get; set; } = EmailSecurity.SslOnConnect;
    public string ImapUsername { get; set; } = "";
    public string? ImapPasswordCipher { get; set; }
    public string ImapFolder { get; set; } = "INBOX";
    public bool ImapEnabled { get; set; } = true;
    public uint? LastImapUid { get; set; }
    public DateTime? LastImapSyncAt { get; set; }

    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
    public DateTime? LastVerifiedAt { get; set; }
    public string? LastError { get; set; }
}

/// <summary>
/// One row per message in either direction. Outbound rows are the durable queue;
/// inbound rows are the received copy used for threading and the review queue.
/// </summary>
public class EmailMessage : OrgEntity
{
    public Guid? EmailAccountId { get; set; }
    public EmailAccount? EmailAccount { get; set; }

    public string Direction { get; set; } = EmailDirection.Outbound;
    public string Status { get; set; } = EmailStatus.Queued;
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "";
    public string ToAddress { get; set; } = "";
    public string ToName { get; set; } = "";
    public string? Cc { get; set; }
    public string? Bcc { get; set; }
    public string Subject { get; set; } = "";
    public string? TextBody { get; set; }
    public string? HtmlBody { get; set; }

    // RFC 5322 threading headers. MessageId includes the angle brackets.
    public string? MessageId { get; set; }
    public string? InReplyTo { get; set; }
    public string? References { get; set; }

    public string? RelatedType { get; set; }
    public Guid? RelatedId { get; set; }
    public Guid? ContactId { get; set; }
    public Guid? ActivityId { get; set; }

    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTime? NextAttemptAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? FailureReason { get; set; }

    public bool NeedsReview { get; set; }
    public string? ImapFolder { get; set; }
    public string? ImapUid { get; set; }
    public DateTime? ReceivedAt { get; set; }
}

/// <summary>
/// Addresses that must never receive automated mail again. Checked at enqueue
/// and again at send time so an unsubscribe mid-queue still wins.
/// </summary>
public class EmailSuppression : OrgEntity
{
    public string Email { get; set; } = "";
    public string Reason { get; set; } = EmailSuppressionReason.Unsubscribed;
    public string? Note { get; set; }
}

/// <summary>
/// Workspace-level toggle and custom display label for each CRM module (OpenCRM pattern).
/// Disabling a module hides it from UI, search, and API without deleting rows.
/// </summary>
public class OrganizationModule : OrgEntity
{
    public string ModuleKey { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public string? DisplayLabel { get; set; }
    public string ConfigJson { get; set; } = "{}";
}

/// <summary>
/// Per-user or workspace-shared saved filter, column, grouping, and view configuration (Twenty pattern).
/// </summary>
public class SavedView : OrgEntity
{
    public string EntityType { get; set; } = "";
    public string Name { get; set; } = "";
    public Guid? OwnerId { get; set; }
    public string FiltersJson { get; set; } = "{}";
    public string ColumnsJson { get; set; } = "[]";
    public string? GroupByField { get; set; }
    public string? SortField { get; set; }
    public string? SortDir { get; set; }
    public string ViewMode { get; set; } = "table";
    public bool IsDefault { get; set; }
    public bool IsPinned { get; set; }
}

public class Team : OrgEntity
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid? LeadUserId { get; set; }
    public User? LeadUser { get; set; }
    public List<TeamMember> Members { get; set; } = [];
}

public class TeamMember : OrgEntity
{
    public Guid TeamId { get; set; }
    public Team? Team { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
}

/// <summary>
/// Role-based entity CRUD + record visibility scope (All, Team, Own).
/// </summary>
public class PermissionPolicy : OrgEntity
{
    public string Role { get; set; } = Roles.Rep;
    public string EntityType { get; set; } = "";
    public string Scope { get; set; } = RecordScopes.All;
    public bool CanCreate { get; set; } = true;
    public bool CanRead { get; set; } = true;
    public bool CanUpdate { get; set; } = true;
    public bool CanDelete { get; set; } = true;
    public bool CanExport { get; set; } = true;
}

/// <summary>
/// Field-level security override per role and entity (ReadWrite, ReadOnly, Hidden).
/// </summary>
public class FieldPermission : OrgEntity
{
    public string Role { get; set; } = Roles.Rep;
    public string EntityType { get; set; } = "";
    public string FieldKey { get; set; } = "";
    public string Access { get; set; } = FieldAccessLevels.ReadWrite;
}

public class UserInvitation : OrgEntity
{
    public string Email { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Role { get; set; } = Roles.Rep;
    public string? Title { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public Guid? InvitedByUserId { get; set; }
}

public class Attachment : OrgEntity
{
    public string RelatedType { get; set; } = EntityTypes.Account;
    public Guid RelatedId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public string StorageProvider { get; set; } = "Local";
    public string StorageKey { get; set; } = "";
    public string Sha256Hash { get; set; } = "";
    public bool IsPublicPortalVisible { get; set; }
}

// ---- Host platform integration (Chithii) ------------------------------------------------------------
// These tables belong to the integration layer, not to a workspace's own data: they are deliberately not
// OrgEntity (no global query filter, no audit diff), carry OrganizationId explicitly, and are only ever
// read through Features/Integrations, which always filters by the organization it resolved itself.

public static class ConnectionStatus
{
    public const string Active = "Active";
    public const string Disabled = "Disabled";
    public const string Revoked = "Revoked";
}

public static class HostLaunchKind
{
    public const string SignIn = "SignIn";
    public const string Link = "Link";
}

/// <summary>Maps one host project (platform + customer + project) to exactly one CRM workspace.</summary>
public class HostConnection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public string HostPlatform { get; set; } = "";
    public string HostCustomerId { get; set; } = "";
    public string HostProjectId { get; set; } = "";
    public string? ExternalWorkspaceReference { get; set; }
    public string Status { get; set; } = ConnectionStatus.Active;
    public string ApiContractVersion { get; set; } = "v1";
    /// <summary>True only when the host itself paused the connection; only the host may then resume it.</summary>
    public bool PausedByHost { get; set; }
    /// <summary>The host's written policy: create a CRM account for a person on their first launch when the launch asks.</summary>
    public bool AutoProvisionMembers { get; set; }
    /// <summary>Where the CRM login page sends a person to "Continue with the host". HTTPS (HTTP only on loopback) or null.</summary>
    public string? HostSignInUrl { get; set; }
    public string? LastError { get; set; }
    public DateTime ProvisionedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastConnectedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A read-only key for the host. Only the SHA-256 of the key is stored; the key itself is shown once.</summary>
public class IntegrationApiKey
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public Guid ConnectionId { get; set; }
    public string Name { get; set; } = "";
    public string KeyHash { get; set; } = "";
    public string KeyPrefix { get; set; } = "";
    /// <summary>Space-separated scopes.</summary>
    public string Scopes { get; set; } = "";
    public bool IsRevoked { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>"This host person is that CRM user", made only by the person signing in to the CRM themselves.</summary>
public class HostIdentityLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public Guid ConnectionId { get; set; }
    public string Subject { get; set; } = "";
    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastSignInAt { get; set; }
}

/// <summary>A single-use, short-lived code. Only its SHA-256 is stored.</summary>
public class HostLaunchCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public Guid ConnectionId { get; set; }
    public string CodeHash { get; set; } = "";
    public string Kind { get; set; } = HostLaunchKind.Link;
    public Guid? UserId { get; set; }
    public string Subject { get; set; } = "";
    public string? DisplayName { get; set; }
    public string ReturnPath { get; set; } = "/dashboard";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}

/// <summary>Signatures already accepted, so a captured signed request cannot be played back inside its time window.</summary>
public class HostRequestReplay
{
    public string SignatureHash { get; set; } = "";
    public DateTime SeenAt { get; set; } = DateTime.UtcNow;
}
