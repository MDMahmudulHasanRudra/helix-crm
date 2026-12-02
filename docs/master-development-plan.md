# Helix CRM — Master All-in-One Development Plan (Agent Execution Blueprint)

> **Target Architecture (Non-Negotiable):**
> * **Backend:** `.NET 10` (ASP.NET Core Web API, `EF Core 10`, `SignalR`, `BackgroundService`)
> * **Database:** `PostgreSQL 17` (JSONB metadata, `pgvector` for AI semantic search, global tenant query filters)
> * **Frontend:** `Next.js 16` (App Router), `React 19`, `TypeScript`, `Tailwind CSS`, `Radix UI`, `SWR`
> * **Packaging:** `Docker Compose` (`db`, `api`, `web`, optional `redis` for horizontal SignalR backplane & distributed rate limiting)

> **How to Use This Plan:** Each phase is structured as self-contained vertical slices with exact domain models, backend controllers/services, frontend pages/components, and verification criteria so an autonomous coding agent can implement them cleanly one phase at a time without breaking existing functionality.

---

## Architecture Principles & Repo Conventions

1. **Tenant Isolation & Soft Deletes:** Every tenant entity MUST inherit `OrgEntity` (`OrganizationId`, `CreatedAt`, `UpdatedAt`, `CreatedById`, `UpdatedById`, `IsDeleted`) and register a `HasQueryFilter(x => x.OrganizationId == _tenant.OrganizationId && !x.IsDeleted)` in `HelixDbContext`.
2. **Audit Integrity:** Domain mutations automatically emit `AuditLog` entries via `HelixDbContext.SaveChangesCoreAsync`. Immutable ledgers (like `FinancialLedgerEntry` and `StockMovement`) MUST throw an `ApiException(400, ...)` if updated or deleted—corrections occur only via compensating reversal entries.
3. **Money & Stock Precision:**
   * Money: `decimal(18, 2)` (never `float`/`double`).
   * Inventory quantities: `decimal(18, 3)` (supporting fractional materials like `0.250 m` or `1.500 kg`, matching OpenCRM's precision).
4. **Module-Aware Architecture:** Every major feature area registers a canonical `ModuleKey` (e.g., `warehouse`, `orders`, `finance`, `marketing`, `portal`, `workflows`, `ai`). Disabling a module hides it from UI, Global Search (`⌘K`), and returns `403 Module disabled` via a `.NET IEndpointFilter / ActionFilter` without deleting database rows.
5. **Migration Discipline:** Always test `dotnet build`, run `dotnet ef migrations add <Name> --project backend/src/HelixCrm.Api` with `Database__AutoMigrate=false`, and verify with `dotnet test` + `npx tsc --noEmit` + `npm run build`.

---

## Phase 1: Modular Foundation, Saved Views, Bulk Actions, Attachments & Real-Time SignalR

**Goal:** Match Twenty's UX speed, EspoCRM's security depth, and OpenCRM's modular toggles.

### 1.1. Modular Feature Switches & Business Presets (*from OpenCRM*)
* **Backend Domain (`Domain/Entities.cs`):**
  * `OrganizationModule : OrgEntity`: `ModuleKey` (string, unique per org), `IsEnabled` (bool), `ConfigJson` (JSONB), `DisplayLabel` (optional custom terminology override, e.g. rename `Deals` $\to$ `Jobs` or `Orders`).
  * Add `ModuleKeys` constants: `Accounts`, `Contacts`, `Leads`, `Deals`, `Activities`, `Calendar`, `Tickets`, `Quotes`, `Invoices`, `Products`, `Orders`, `Warehouse`, `Finance`, `Labels`, `Marketing`, `Portal`, `KnowledgeBase`, `Workflows`, `AiCopilot`.
  * Dependency Graph: `Labels` requires `Warehouse`; `Orders` optionally links `Warehouse`; `Invoices` links `Quotes`. Disabling a parent warns or cascades disablement cleanly.
* **Backend API (`Features/Config/ModulesController.cs` + `ModuleGateAttribute.cs`):**
  * `GET /api/v1/modules` — list all modules, enabled state, dependency metadata, and custom labels.
  * `PUT /api/v1/modules/bulk` — update module switches + apply industry presets (`Agency`, `RepairBench`, `B2BSaaS`, `RetailWholesale`, `AllInOne`).
  * `[RequireModule("warehouse")]` action filter enforcing `403` when a disabled module's API is called.
  * Update `SearchController` to skip disabled modules.
* **Frontend:**
  * Add `modules` state into `WorkspaceProvider` (`useModules()` hook).
  * Update `Sidebar` (`components/shell/sidebar.tsx`) and `CommandPalette` (`components/shell/command-palette.tsx`) to render only enabled modules and use custom `DisplayLabel` if set.
  * New Settings Tab: `components/settings/modules-settings.tsx` with toggle cards, dependency warnings, and one-click Industry Preset selector.

### 1.2. Saved Views, Inline Spreadsheet Editing, Group-By, Bulk Actions & Trash (*from Twenty*)
* **Backend Domain:**
  * `SavedView : OrgEntity`: `EntityType`, `Name`, `OwnerId` (null = shared workspace view), `FiltersJson`, `ColumnsJson`, `GroupByField`, `SortField`, `SortDir`, `ViewMode` (`table` | `board` | `calendar`), `IsDefault`, `IsPinned`.
* **Backend API (`Features/Config/ViewsController.cs` + Bulk + Trash endpoints):**
  * CRUD `/api/v1/views?entityType=Deal`.
  * `PATCH /api/v1/{entity}/{id}/field` — lightweight single-field inline edit endpoint validating Field-Level Security (FLS) and writing `AuditLog`.
  * `POST /api/v1/{entity}/bulk` (`Accounts`, `Contacts`, `Leads`, `Deals`, `Tickets`) accepting `{ ids: Guid[], action: "assign" | "status" | "stage" | "tag" | "delete", ownerId?, status?, stageId?, tags? }`. Enforce RBAC + transaction safety.
  * `GET /api/v1/trash`, `POST /api/v1/trash/{entityType}/{id}/restore`, `DELETE /api/v1/trash/{entityType}/{id}` (uses `.IgnoreQueryFilters()` scoped strictly to `OrganizationId` + `IsDeleted == true`).
  * `POST /api/v1/users/invite` — tokenized member invitation email dispatched via `EmailOutbox` with `/accept-invite?token=...` onboarding flow.
* **Frontend (`components/shared/saved-views-bar.tsx`, `components/shared/bulk-actions-bar.tsx`, `app/(app)/trash/page.tsx`):**
  * Add multi-row selection checkboxes, **click-to-edit inline cells** (text, select, owner, date, currency), and **Group-By sections** to `DataTable` (`components/shared/data-table.tsx`).
  * Floating bottom bulk action bar when `selectedIds.length > 0` (Assign Owner, Update Stage/Status, Add Tags, Export Selected, Delete).
  * Saved View tabs above every entity list + Column visibility/order popover + `/trash` Recycle Bin page.

### 1.3. Granular RBAC, Teams & Field-Level Security (FLS)
* **Backend Domain:**
  * `Team : OrgEntity`: `Name`, `Description`, `LeadUserId`.
  * `TeamMember : OrgEntity`: `TeamId`, `UserId`.
  * `PermissionPolicy : OrgEntity`: `Role` (or `UserId`), `EntityType`, `Scope` (`All` | `Team` | `Own`), `CanCreate`, `CanRead`, `CanUpdate`, `CanDelete`, `CanExport`.
  * `FieldPermission : OrgEntity`: `Role`, `EntityType`, `FieldKey`, `Access` (`ReadWrite` | `ReadOnly` | `Hidden`).
* **Backend Service (`Features/Users/PermissionService.cs`):**
  * Scope query helper `ApplyRecordScope<T>(IQueryable<T>, currentUser)` used by list/detail endpoints.
  * DTO response masking / update guard stripping `Hidden` or `ReadOnly` fields.
* **Frontend:**
  * Expand `TeamSettings` with Teams management and a Role Permissions + Field Security matrix UI.

### 1.4. Document Vault, Universal File Attachments & Rich-Text Block Notes (*from Twenty*)
* **Backend Domain:**
  * `Attachment : OrgEntity`: `RelatedType`, `RelatedId`, `FileName`, `ContentType`, `SizeBytes`, `StorageProvider` (`Local` | `S3`), `StorageKey`, `Sha256Hash`, `IsPublicPortalVisible`.
  * `RichNote : OrgEntity` (or `Activity` extension): `Title`, `MarkdownBody`, `MentionedRecordsJson` (bi-directional `@person` / `@company` / `@deal` backlinks).
* **Backend API (`Features/Documents/AttachmentsController.cs`):**
  * `POST /api/v1/attachments` (multipart upload, max configurable MB, MIME allowlist + magic-byte validation, path-traversal safe GUID keys).
  * `GET /api/v1/attachments?relatedType=Deal&relatedId=...`
  * `GET /api/v1/attachments/{id}/download` (inline preview for images/PDFs or attachment download).
  * `DELETE /api/v1/attachments/{id}`.
* **Frontend (`components/shared/attachments-panel.tsx`, `components/shared/rich-note-editor.tsx`):**
  * Drag-and-drop file uploader + thumbnail/PDF preview modal embedded in `Account`, `Contact`, `Lead`, `Deal`, `Ticket`, `Quote`, `Invoice`, and `Order` detail pages.
  * Notion/Twenty-style rich-text block notes editor with `/` formatting commands and `@` record linking.

### 1.5. Real-Time Collaboration (SignalR + `@Mentions`)
* **Backend (`Hubs/CrmHub.cs`):**
  * Authenticated SignalR hub `/hubs/crm` joining `org:{OrganizationId}` and `record:{EntityType}:{EntityId}` groups.
  * Events pushed: `DealStageMoved`, `TicketReplyAdded`, `NotificationCreated`, `RecordPresenceUpdated` (collision detection: show avatars of teammates currently viewing/editing the same ticket or deal).
  * `@Mention` parser on notes/ticket comments creating instant `Notification` rows + SignalR push.
* **Frontend (`lib/realtime.ts`):**
  * `@microsoft/signalr` client hook invalidating SWR cache keys live and rendering live presence badges ("Sofia is viewing this ticket").

---

## Phase 2: Operational ERP Core — Multi-Warehouse Inventory, Orders, Barcodes & Immutable Finance

**Goal:** Incorporate every standout operational strength from **DenisHumen/OpenCRM**, **ERPNext**, and **Dolibarr** so physical, studio, repair, retail, and service businesses can run 100% inside Helix CRM.

### 2.1. Multi-Warehouse Ledger & Stock Reservations (*from OpenCRM*)
* **Backend Domain (`Domain/InventoryEntities.cs`):**
  * `Warehouse : OrgEntity`: `Name`, `Code`, `Address`, `IsDefault`, `IsActive`.
  * `ProductBarcode : OrgEntity`: `ProductId`, `Barcode` (unique per org), `UnitName` (e.g. `"Unit"`, `"Pack of 10"`, `"Box of 50"`), `QuantityMultiplier` (`decimal(18,3)`, e.g., `1.000`, `10.000`, `50.000`).
  * `StockMovement : OrgEntity` *(Immutable ledger)*: `WarehouseId`, `ProductId`, `MovementType` (`Receipt` | `Issue` | `TransferIn` | `TransferOut` | `WriteOff` | `Return` | `Correction`), `QuantityDelta` (`decimal(18,3)`), `UnitCost` (`decimal(18,2)`), `RelatedType`, `RelatedId`, `Reason`, `Reference`.
  * `StockReservation : OrgEntity`: `WarehouseId`, `ProductId`, `OrderId`, `Quantity` (`decimal(18,3)`), `Status` (`Active` | `Fulfilled` | `Released`).
  * **Balance Formula:** `OnHand = SUM(StockMovement.QuantityDelta)`, `Reserved = SUM(Active StockReservation.Quantity)`, `Available = OnHand - Reserved`.
* **Backend API (`Features/Inventory/WarehouseController.cs`):**
  * Warehouse CRUD, Stock balance projection endpoint (`GET /api/v1/inventory/balances?warehouseId=&lowStockOnly=true`), Stock Movement post (`Receipt`, `Issue`, `Transfer`, `Adjustment`), Barcode lookup (`GET /api/v1/products/by-barcode/{code}` returning product + multiplier).
* **Frontend:**
  * `app/(app)/warehouse/page.tsx`: Stock balances by warehouse, low-stock alerts, movement ledger log, stock transfer/receipt modal.
  * Upgrade `components/products/product-dialog.tsx`: Add `ReorderLevel`, `CostPrice`, `TrackInventory`, and multi-pack `ProductBarcode` rows + in-app SVG Barcode renderer (`JsBarcode` or pure React SVG Code128 encoder).
  * Global `useBarcodeScanner` keyboard-wedge hook: Detects rapid barcode scanner input to jump straight to a job/order or add scanned items (`quantity * multiplier`) into an Order/Quote/Invoice.

### 2.2. Orders, Work Orders & Printable Paperwork with QR Tracking
* **Backend Domain (`Domain/OrderEntities.cs`):**
  * `Order : OrgEntity`: `Number` (continuous yearly sequence `ORD-2026-0001`), `OrderType` (`SalesOrder` | `WorkOrder` | `RepairJob`), `Status` (`New` | `InProgress` | `Ready` | `Completed` | `Cancelled`), `AccountId`, `ContactId`, `DealId`, `QuoteId`, `WarehouseId`, `AssignedToId`, `DueDate`, `CompletedAt`, `Subtotal`, `TaxTotal`, `Total`, `CostTotal`, `PublicTrackingToken` (random 32-char token), `PasscodeHash` (optional PIN), `Notes`.
  * `OrderLine : OrgEntity`: `OrderId`, `ProductId`, `Description`, `Quantity` (`decimal(18,3)`), `UnitPrice`, `UnitCost`, `LineTotal`, `ReserveStock` (bool).
* **Backend API (`Features/Orders/OrdersController.cs`):**
  * CRUD, `POST /api/v1/orders/from-quote/{quoteId}`, `POST /api/v1/orders/{id}/create-invoice`, `PATCH /api/v1/orders/{id}/status` (automatically converts active `StockReservation` into `StockMovement(Issue)` when status transitions to `Completed`!).
  * Public anonymous endpoint `GET /api/v1/public/track/{token}` (rate-limited, PIN-verified if configured) returning sanitized order status, stage timeline, and due date.
* **Frontend:**
  * `app/(app)/orders/page.tsx` (Kanban + Table) and `app/(app)/orders/[id]/page.tsx` with Printable **Intake Receipt**, **Work Order**, and **Completion Certificate** templates featuring embedded **Code128 Barcode** + **QR Code** pointing to `/track/{token}`.
  * `app/track/[token]/page.tsx` (Public no-login status tracker).
  * `app/(app)/labels/page.tsx` — Printable thermal/A4 barcode & QR label sheets for stock shelves, products, and jobs.

### 2.3. Immutable Financial Cashbook, Expenses & Deal/Order P&L
* **Backend Domain (`Domain/FinanceEntities.cs`):**
  * `FinancialCategory : OrgEntity`: `Name`, `Type` (`Income` | `Expense`), `MonthlyBudget` (`decimal(18,2)`).
  * `FinancialLedgerEntry : OrgEntity` *(Strictly immutable—no PUT/DELETE)*: `EntryNumber`, `Type` (`Income` | `Expense` | `Reversal`), `CategoryId`, `Amount` (`decimal(18,2)`), `Currency`, `BaseCurrencyAmount` (`decimal(18,2)`), `TransactionDate`, `AccountId`, `DealId`, `OrderId`, `InvoiceId`, `PaymentMethod`, `Reference`, `Description`, `ReversesEntryId` (Guid?).
  * `PurchaseOrder : OrgEntity` & `PurchaseOrderLine` (Supplier restocking linking directly to `StockMovement(Receipt)` upon receiving goods).
* **Backend API (`Features/Finance/FinanceController.cs`):**
  * `GET /api/v1/finance/ledger` (filter by date range, type, category, deal/order).
  * `POST /api/v1/finance/ledger` (record expense or manual income).
  * `POST /api/v1/finance/ledger/{id}/reverse` (creates opposing entry to fix mistakes cleanly).
  * `GET /api/v1/finance/pnl` (Cashflow, Profit vs Budget, Per-Deal/Order Gross Margin = Revenue - Material Cost - Direct Expenses).
  * Hook `InvoicesController.RecordPayment` to automatically append an `Income` entry to `FinancialLedgerEntry`.
* **Frontend (`app/(app)/finance/page.tsx`):**
  * Cashbook ledger table, Record Expense / Reversal modal, Category Budget progress bars, and P&L Margin breakdown charts.

### 2.4. Public Client Showcases & Self-Service Customer Portal (*from OpenCRM + HubSpot*)
* **Backend Domain:**
  * `PublicShareLink : OrgEntity`: `Token`, `ResourceType` (`Board` | `Quote` | `Invoice` | `Order` | `AccountPortal`), `ResourceId`, `Title`, `PasscodeHash`, `ExpiresAt`, `IsPublished`, `ViewCount`, `UniqueVisitorCount`, `LastViewedAt`.
  * `PublicShareVisit : OrgEntity`: `ShareLinkId`, `VisitorHash` (salted IP+UA hash), `VisitedAt`.
  * `PortalSession` (magic-link email token for `Contact` to log into `/portal` and view all their Quotes, Invoices, Orders, and Tickets).
* **Frontend:**
  * `app/share/[token]/page.tsx` — Passcode gate + live read-only Kanban Board / Quote approval (with digital acceptance signature) / Invoice payment view.
  * `app/portal/page.tsx` — Full branded Customer Self-Service Portal (My Orders, My Quotes, My Invoices, Submit/Reply to Tickets).
  * Showcase Management & Visitor Analytics panel in CRM Settings / Board header.

---

## Phase 3: Omnichannel Engagement, Marketing Automation & Help Center

**Goal:** Rival **Chatwoot**, **HubSpot Marketing**, **Close**, and **Zendesk** in one unified codebase.

### 3.1. Visual DAG Workflow & Sequence Automation Engine
* **Upgrade `AutomationRule`:** Add `TriggerConfigJson`, `GraphJson` (nodes: `Trigger`, `Condition`, `Delay`, `SendEmail`, `CreateTask`, `UpdateField`, `AssignOwner`, `HttpWebhook`, `SlackNotify`), and `WorkflowExecutionLog` table (`Status`, `StepIndex`, `NextRunAt`, `PayloadJson`, `ErrorMessage`).
* **Background Runner (`WorkflowSchedulerDaemon`):** Polls `WorkflowExecutionLog` where `NextRunAt <= UtcNow` to resume delayed multi-day drip sequences reliably across restarts.
* **Frontend (`app/(app)/workflows/page.tsx`):** Visual node-based workflow builder (using React Flow or custom interactive SVG node canvas) + execution run history inspector.

### 3.2. Marketing Automation, Dynamic Segments & Web Lead Forms
* **Backend Domain:**
  * `AudienceSegment : OrgEntity`: `Name`, `EntityType` (`Lead` | `Contact`), `FilterRulesJson`, `IsDynamic`, `CachedCount`.
  * `EmailCampaign : OrgEntity`: `Name`, `SegmentId`, `TemplateId`, `Subject`, `HtmlBody`, `Status` (`Draft` | `Scheduled` | `Sending` | `Sent`), `ScheduledAt`, `SentCount`, `OpenCount`, `ClickCount`, `BounceCount`, `UnsubscribeCount`.
  * `WebForm : OrgEntity`: `Name`, `Slug`, `FieldsJson`, `DefaultOwnerId`, `DefaultSource`, `RedirectUrl`, `AllowedOrigins`, `SubmissionCount`.
* **Backend API:**
  * `POST /api/v1/public/forms/{slug}/submit` (CORS-validated, honeypot/rate-limited, creates `Lead`, runs `LeadScoring` + `LeadAutopilot` + `Workflows` immediately).
  * Tracking endpoints: `GET /api/v1/t/open/{messageId}.gif` (1x1 pixel), `GET /api/v1/t/click/{linkToken}`, `GET /api/v1/t/unsubscribe/{token}` (auto-inserts into `EmailSuppression`!).
* **Frontend:**
  * `app/(app)/campaigns/page.tsx` & `app/(app)/forms/page.tsx` (drag-and-drop form builder + copyable `<script>`/`<iframe>` embed snippet).

### 3.3. Omnichannel Live Chat Widget, WhatsApp / SMS & VoIP Telephony
* **Backend (`Features/Channels/`):**
  * `ChannelConfig : OrgEntity`: `ChannelType` (`LiveChat` | `WhatsApp` | `Sms` | `TwilioVoice`), `CredentialsCipher`, `WidgetConfigJson`, `IsActive`.
  * `POST /api/v1/public/chat/messages` + SignalR `ChatHub` for website visitors to chat live; creates/updates `Contact` + `Ticket` in real time.
  * Webhook receivers for **WhatsApp Business Cloud API** and **Twilio SMS/Voice** routing messages directly into the Ticket conversation thread (`TicketsController`), with outbound reply dispatching back over the originating channel!
  * Click-to-Call drawer in Topbar (`components/shell/softphone-drawer.tsx`) logging `ActivityType.Call` with duration, outcome, and recording URL.
* **Frontend:**
  * Embeddable `public/widget.js` lightweight chat bubble script.
  * Unified Omnichannel Inbox badge & channel filter in `/tickets`.

### 3.4. Public Knowledge Base & CSAT Surveys
* **Backend Domain:**
  * `KbCategory : OrgEntity` & `KbArticle : OrgEntity` (`Title`, `Slug`, `MarkdownBody`, `IsPublished`, `ViewCount`, `HelpfulYes`, `HelpfulNo`).
  * `TicketSatisfaction : OrgEntity`: `TicketId`, `Score` (1–5), `Comment`, `SubmittedAt`.
* **Frontend:**
  * `app/help/page.tsx` & `app/help/[slug]/page.tsx` — Public searchable Help Center.
  * Ticket composer "Insert KB Article" action + automated CSAT survey link sent on `TicketStatus.Resolved`.

---

## Phase 4: Composable Custom Objects, Custom Report Builder & Scoped Public API

**Goal:** Match **Twenty** and **Attio** on data flexibility and **OpenCRM** on storefront integration.

### 4.1. Dynamic Custom Objects, N:M Relations & Customizable Page Layouts (*from Twenty*)
* **Backend Domain:**
  * `CustomObjectDefinition : OrgEntity`: `Slug`, `SingularLabel`, `PluralLabel`, `Icon`, `IsActive`.
  * `CustomObjectRecord : OrgEntity`: `ObjectDefinitionId`, `PrimaryTitle`, `DataJson` (PostgreSQL `jsonb` with GIN index), `OwnerId`.
  * `RecordRelation : OrgEntity`: `SourceType`, `SourceId`, `TargetType`, `TargetId`, `RelationLabel` (supports linking Custom Objects to Accounts, Deals, Contacts, or each other).
  * `PageLayoutDefinition : OrgEntity`: `EntityType`, `TabsJson` (ordered layout of Field Groups, Summary KPI cards, Notes, Tasks, Related Lists, Email Timeline, Call Recordings).
* **Frontend:**
  * `Settings -> Objects` & `Settings -> Page Layouts` visual editor + dynamic route `app/(app)/objects/[slug]/page.tsx` rendering Table, Kanban (if status/select field exists), and modular Detail pages automatically from metadata!

### 4.2. Custom Report Builder & Historical Pipeline Snapshots
* **Backend Domain:**
  * `PipelineSnapshot : OrgEntity`: Daily background snapshot of every pipeline's stage count, raw value, and weighted value (`SnapshotDate`) enabling true historical trend comparison (*"How did Q4 pipeline look 30 days ago?"*).
  * `CustomReport : OrgEntity`: `Name`, `DataSource` (`Deals` | `Leads` | `Invoices` | `Tickets` | `FinancialLedger`), `GroupByField`, `Metric` (`Count` | `Sum` | `Avg`), `MetricField`, `FiltersJson`, `ChartType` (`bar` | `line` | `pie` | `table`).
* **Frontend (`app/(app)/reports/builder/page.tsx`):** Interactive report creator with live chart preview, CSV export, and pin-to-Dashboard option.

### 4.3. Scoped Storefront / Developer API Keys, OAuth2 Sync & Outbound Webhooks
* **Backend Domain:**
  * `ApiKey : OrgEntity`: `Name`, `KeyPrefix`, `KeyHash` (SHA-256), `ScopesJson` (`catalog:read`, `stock:read`, `orders:write`, `crm:read`, `crm:write`, `mcp:access`), `RateLimitPerMinute`, `ExpiresAt`, `LastUsedAt`, `IsActive`.
  * `WebhookSubscription : OrgEntity` + `WebhookDeliveryLog : OrgEntity` (HMAC-SHA256 `X-Helix-Signature`, exponential backoff retries via background daemon).
  * `ConnectedCalendarAccount : OrgEntity`: OAuth2 encrypted refresh tokens for **Google Workspace (Gmail + Google Calendar)** and **Microsoft 365 (Outlook + Graph Calendar)** bi-directional sync (`CalendarSyncDaemon`).
* **Auth Middleware (`ApiKeyAuthHandler`):** Supports `X-Api-Key` alongside Cookie JWT / Bearer JWT, enforcing scoped claims and ASP.NET Core `RateLimiter`.

---

## Phase 5: AI-Native Autonomous Copilot, `pgvector` RAG & Enterprise Ops

**Goal:** Deliver 2026-leading autonomous CRM intelligence while preserving self-hosted privacy (supporting OpenAI, Anthropic, Azure OpenAI, or local Ollama).

### 5.1. Provider-Agnostic AI Engine, `pgvector` Semantic Search & Native MCP Server (*from Twenty*)
* **Database:** Enable PostgreSQL `CREATE EXTENSION IF NOT EXISTS vector;` and add `RecordEmbedding` table (`EntityType`, `EntityId`, `ContentText`, `Embedding vector(1536)` with HNSW index).
* **AI Worker (`Features/Ai/EmbeddingDaemon.cs`):** Asynchronously indexes Accounts, Contacts, Deals, Tickets, Emails, and KB Articles on create/update.
* **AI Copilot Endpoints (`Features/Ai/CopilotController.cs`):**
  * `POST /api/v1/ai/ask` — Natural-language workspace Q&A + action suggestions grounded strictly in tenant-filtered `RecordEmbedding` results.
  * `POST /api/v1/ai/draft-reply` — Drafts context-aware ticket replies or sales follow-up emails using conversation history + KB articles.
  * `POST /api/v1/ai/summarize` — One-click summary of long email/ticket threads or call transcripts with extracted next steps.
* **Native Model Context Protocol (MCP) Server (`Features/Ai/McpController.cs`):**
  * Exposes `/mcp` (Streamable HTTP / JSON-RPC) authenticated via scoped `ApiKey` (`mcp:access`) or OAuth token.
  * Dynamically publishes MCP tools (`crm_describe_schema`, `crm_search_records`, `crm_get_record`, `crm_create_record`, `crm_update_record`, `crm_log_activity`) reflecting the workspace's enabled modules, custom objects, and RBAC/FLS permissions so Claude, Cursor, ChatGPT, and Antigravity can operate directly on Helix CRM.
* **Frontend:** Slide-over **Helix AI Copilot** drawer (`⌘J`) accessible from anywhere in the app + inline "Draft with AI" & "Summarize Thread" buttons on Deals, Accounts, and Tickets + MCP setup guide in `Settings -> Integrations`.

### 5.2. Multi-Language (i18n), Multi-Currency FX & Ops Console
* **i18n:** `next-intl` (or lightweight dictionary context) supporting English, Spanish, French, German, Bengali, Russian, Ukrainian—plus localized Quote/Invoice/Order print templates.
* **Multi-Currency FX:** `ExchangeRate` table (`FromCurrency`, `ToCurrency`, `Rate`, `EffectiveDate`) normalizing all Deals/Invoices/Expenses into `Organization.Currency` for accurate global reports.
* **Admin Backup, Diagnostics & Testing (`Settings -> System Ops`):**
  * `GET /api/v1/ops/diagnostics` — DB connectivity, pending migrations check, daemon heartbeat status, email queue lag, disk usage.
  * `POST /api/v1/ops/backup` — Streaming encrypted/ZIP JSON export of all tenant records for zero-lock-in portability.
  * **Test Suites:** Expand xUnit (`HelixCrm.Tests`) with PostgreSQL Testcontainers integration tests for inventory ledger math, invoice reconciliation, and RBAC scope; add **Playwright E2E** suite covering full sales-to-cash-to-support flows.

---

## Summary Execution Checklist for Agents

| Phase | Core Deliverables | Key New Backend Folders | Key New Frontend Routes |
| :--- | :--- | :--- | :--- |
| **Phase 1** | Module Switches, Saved Views, Bulk Ops, Teams/FLS, Attachments, SignalR | `Features/Config/Modules*`, `Features/Documents/`, `Hubs/CrmHub.cs` | `settings` (Modules, Teams/FLS) |
| **Phase 2** | Multi-Warehouse Inventory, Barcodes/QR, Orders/Jobs, Immutable Finance/P&L, Public Showcases & Portal | `Features/Inventory/`, `Features/Orders/`, `Features/Finance/`, `Features/Portal/` | `/warehouse`, `/orders`, `/labels`, `/finance`, `/track/[token]`, `/share/[token]`, `/portal` |
| **Phase 3** | Visual DAG Workflows, Campaigns & Segments, Web Forms, Live Chat/WhatsApp, Knowledge Base & CSAT | `Features/Workflows/`, `Features/Marketing/`, `Features/Channels/`, `Features/KnowledgeBase/` | `/workflows`, `/campaigns`, `/forms`, `/help` |
| **Phase 4** | Custom Objects Engine, Custom Report Builder, Pipeline Snapshots, Scoped API Keys & Webhooks | `Features/Objects/`, `Features/Dashboard/CustomReports*`, `Features/Developers/` | `/objects/[slug]`, `/reports/builder`, `settings` (API & Webhooks) |
| **Phase 5** | `pgvector` Semantic Search, AI Copilot Drawer, i18n, Multi-Currency FX, Ops Diagnostics & Playwright E2E | `Features/Ai/`, `Features/Ops/` | AI Copilot Drawer (`⌘J`), Ops Console |
