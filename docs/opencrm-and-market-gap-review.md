# OpenCRM (`DenisHumen/OpenCRM`) Review, Market Research & Helix CRM Gap Analysis

> **Purpose:** Complete comparative audit between **DenisHumen/OpenCRM**, **all major CRM market categories**, and **Helix CRM** (our `.NET 10 + Next.js 16 / React 19 + Tailwind CSS + PostgreSQL 17` platform) to identify every missing feature, architectural enhancement, and differentiator needed to build the definitive all-in-one CRM.

---

## 1. Deep-Dive Review of OpenCRM (`DenisHumen/OpenCRM`)

### 1.1. What OpenCRM Is & Its Philosophy
OpenCRM is a self-hosted, local-first operational CRM built in **Python (FastAPI) + MySQL 8 + Redis + React/TypeScript (Vite)** tailored for high-throughput SMBs (studios, repair benches, sign shops, agencies, boutiques) that run 5–50+ jobs/week without a dedicated IT team. Its brilliance lies in **operational pragmatism**—bridging the gap between pure sales pipelines and real-world physical/service fulfillment.

### 1.2. OpenCRM's 15-Module Architecture vs. Helix CRM

| # | OpenCRM Module | How OpenCRM Implements It | Helix CRM Current Status | Gap & Action Required |
| :--- | :--- | :--- | :--- | :--- |
| 1 | **Clients** *(Core)* | Unified client card combining calls, emails, notes, receipts, and material usage. | **Shipped** (`Account` + `Contact` + `Activity` timeline). | Add unified **material/order/financial ledger rollups** and **portal access** on Account/Contact profiles. |
| 2 | **Deals / Jobs** *(Core)* | Configurable terminology (Deals/Orders/Requests/Bookings), due dates, amount paid, full stage-history log, 5 industry presets. | **Shipped** (`Deal`, `Pipeline`, `Stage`, `AuditLog`). | Add **configurable workspace terminology**, **dedicated `StageHistory` table** (time-in-stage analytics), and **industry onboarding presets**. |
| 3 | **Companies** | B2B company records linked to client contacts. | **Shipped** (`Account` with Contacts/Deals/Quotes/Invoices/Tickets). | Add **Parent-Child Account Hierarchies** & multi-company contact associations. |
| 4 | **Boards** | Multiple visual Kanban boards + **Public Showcases** (`/b/{token}`) with passcode, expiry, and visitor analytics. | **Partial** (Deals & Leads Kanban exist; no Public Showcase or generic Project/Job boards). | Build **Public Board/Quote/Order Showcases** with PIN/passcode, expiration, and view-tracking analytics. |
| 5 | **Warehouse** | Multi-location stock movements (`Receipt`, `Issue`, `WriteOff`, `Return`, `Correction`, `Transfer`), **3-decimal precision** (`0.001`), **ledger-computed balances** (never static counters), and **stock reservations**. | **MISSING** (Only static `Product` catalog exists). | Build full **Multi-Warehouse Inventory Ledger** (`Warehouse`, `StockMovement`, `StockReservation`, `BarcodeMapping`). |
| 6 | **Finance** | Immutable cashbook ledger (income + expenses by category, periodic budgets, profit range). **No edit/delete**—mistakes corrected via opposing reversal entries; integer minor units. | **Partial** (`Invoice` + `InvoicePayment` exist for receivables; no Expenses, Budgets, Job Costing, or Immutable Ledger). | Build **Immutable Financial Ledger**, **Expenses & Categories**, **Budgets**, and **Per-Deal/Order P&L**. |
| 7 | **Orders** | Operational fulfillment orders tying client, pipeline job, warehouse stock consumption, and payments together. | **MISSING** (Has `Quote` & `Invoice`, no fulfillment `Order` / `WorkOrder`). | Build **Orders & Fulfillment** (`Order`, `OrderLine`, `StockReservation`, `FulfillmentStatus`). |
| 8 | **Forms (Paperwork)** | Printable intake receipts, completion certificates, work orders with continuous yearly numbering, multi-language printouts, **barcodes**, and **QR tracking links**. | **Partial** (`window.print()` on Quotes & Invoices only). | Build **Document Template Engine**, **SVG Barcode (Code128)** & **QR Code** generator, and **Public QR Status Page**. |
| 9 | **Labels** | Printable barcode/QR labels for stock items, shelves, and jobs; supports multi-pack barcodes (unit = 1, pack = 10, box = 50) + keyboard-emulator scanner input. | **MISSING** (Only free-text `TagsJson`). | Build **Barcode & Label Studio** (multi-unit barcode lookup + keyboard-wedge scanner hook + printable label sheets). |
| 10 | **Reports** | Operational, sales, inventory, and financial profit reports. | **Partial** (Sales, Leads, Support reports exist; no Inventory, Cashbook, or Custom Report Builder). | Expand with **P&L, Inventory Valuation, Aging Receivables, SLA Compliance**, and a **Custom Report Builder**. |
| 11 | **Reminders** | Scheduled task/call reminders and alerts. | **Shipped** (`Activity` due buckets + `Notification` bell). | Add **real-time SignalR push**, **browser push notifications**, and **snooze/recurring reminders**. |
| 12 | **Message Templates** | Reusable communication templates across email/SMS/chat. | **Partial** (`CannedResponse` exists for Tickets; not connected to Email composer or dynamic merge variables). | Upgrade to **Unified Variable-Rich Templates** (`{{contact.firstName}}`, `{{invoice.total}}`) across Email, Tickets, SMS, and Sequences. |
| 13 | **Mail** | Built-in mail integration tied to client feeds. | **Shipped** (`EmailAccount`, `EmailOutbox`, `InboundEmailDaemon`, `EmailThreading`, `EmailSuppression`). | Add **Email Sequence/Drip Engine**, **Open/Click Tracking Pixel**, and **OAuth2 (Google/Microsoft)** mailbox connection. |
| 14 | **Calls** | Dedicated call logging, call outcome tracking, and call history inside unified feed. | **Partial** (`ActivityType.Call` with `DurationMinutes` and `Outcome`). | Add **VoIP / Click-to-Call (Twilio/SIP/WebRTC)**, **Call Recording storage**, and **AI Call Transcription/Summary**. |
| 15 | **Monitoring & Module Switches** | Workspace **15-module toggle switches** (hides UI, search, API, RBAC cleanly with dependency checks & zero data loss) + **Showcase & System Monitoring**, **Built-in Backups**, **Self-Diagnostics**. | **MISSING** (Static sidebar & endpoints; no module switches, no backup/export, no system diagnostics). | Build **Dynamic Feature/Module Registry (`OrganizationModule`)**, **Dependency Resolver**, **API Endpoint Gate**, **Workspace Backup/Restore**, and **System Health Console**. |

### 1.3. OpenCRM's High-Value Architectural Gems to Adopt in .NET + Next.js
1. **Dynamic Feature Switches with Dependency Enforcement:** A central `OrganizationModule` table + `.NET EndpointFilter` / Middleware + React `useModules()` hook. Disabling `Warehouse` cleanly hides Warehouse/Labels from UI, Global Search (`⌘K`), Reports, and returns `404/403` on API calls—without deleting a single database row.
2. **Ledger-First Math (Zero Data Drift):**
   - Monetary values stored as `decimal(18,2)` (or integer minor units) with immutable ledger entries for financial corrections.
   - Inventory stock calculated from `SUM(StockMovements)` (or transactionally locked ledger projections) with `decimal(18,3)` precision for fractional materials (meters, kg, liters).
3. **Zero-Friction Physical-Digital Bridge:**
   - **Plug-and-play Barcode Scanner Support:** Global/modal keyboard-wedge listener (`useBarcodeScanner`) that captures rapid scanner bursts without needing special browser permissions or drivers, supporting **unit/pack/box barcodes** on a single product.
   - **QR Customer Self-Service:** Every printed quote, invoice, repair/work order, or completion certificate embeds a QR code pointing to `/track/{publicToken}` so customers check status without calling support.
4. **Shop-Site / Storefront Scoped API:** Dedicated `ApiKey` entity with granular scopes (`catalog:read`, `stock:read`, `orders:write`), rate limiting (Redis or .NET `RateLimiter`), and delta-sync (`?updatedSince=`) endpoints for WooCommerce/Shopify/custom storefronts.

---

## 2. Deep-Dive Audit of Twenty (`twentyhq/twenty`) vs. Helix CRM

Twenty is the leading modern open-source Salesforce/Attio alternative (NestJS + PostgreSQL + Redis/BullMQ + React/TypeScript). Helix CRM already drew initial UI inspiration from Twenty (command palette `⌘K`, dense tables, dark-first tokens, custom fields), but a full audit of `twentyhq/twenty` (2025/2026) reveals several flagship capabilities still missing in Helix CRM:

| Twenty (`twentyhq/twenty`) Feature | How Twenty Works | Helix CRM Status | Gap & Action Required |
| :--- | :--- | :--- | :--- |
| **Notion-Like Shell & Command Menu (`⌘K`)** | Keyboard-first navigation, instant global search, quick actions. | **Shipped** (`CommandPalette`, `Sidebar`, dark/light theme). | Enhance `⌘K` with contextual record actions (`Create quote for...`, `Log call...`). |
| **Inline Spreadsheet Table Editing & Group-By** | Click any cell in a list view to edit inline; group rows by any select/owner/stage field. | **MISSING** (Must open modal dialog to edit). | Add **Inline Cell Editing** + **Dynamic Group-By** in `DataTable`. |
| **Custom Objects & N:M Relations** | Create entirely new objects (`Projects`, `Contracts`) and many-to-many relations dynamically. | **Partial** (Only `CustomFieldDefinition` on fixed core entities). | Build **Dynamic Custom Objects & Relations Engine** (`CustomObjectDefinition`, `RecordRelation`). |
| **Customizable Page Layouts & Widgets** | Admins reorder tabs, field sections, rich-text notes, call recordings, and summary widgets per object. | **MISSING** (Hardcoded detail pages). | Build **Metadata-Driven Page Layout Builder** (`PageLayoutDefinition`). |
| **Rich-Text Block Notes & `@Record` Links** | Notion-style block editor for notes with `@person`, `@company`, `@deal` bi-directional backlinks. | **Partial** (Plain-text `Activity` notes). | Upgrade Notes to **Rich-Text Markdown/Block Editor** with `@record` mentions. |
| **Trash / Recycle Bin Restore** | Soft-deleted records viewable & restorable from Trash before permanent purge. | **Partial** (`IsDeleted = true` exists in DB; no UI to restore). | Build **Trash / Recycle Bin Page** (`/trash`) with 1-click Restore & Purge. |
| **OAuth2 Google / Microsoft Mail & Calendar Sync** | 1-click OAuth2 sync for Gmail/Google Calendar and Outlook/M365. | **Partial** (SMTP/IMAP password auth works; no OAuth2 or Google/M365 Calendar sync). | Add **Google & Microsoft OAuth2 Sync** for Email + Calendar events. |
| **Visual Workflows & Code/Logic Functions** | Node-based workflows with triggers, conditions, HTTP requests, and serverless logic steps. | **Partial** (`AutomationRule` is single-step `Event -> Action`). | Upgrade to **Visual DAG Workflow Engine** + custom webhook/script steps. |
| **Model Context Protocol (MCP) Server** | Native `/mcp` endpoint with OAuth/API key auth so Claude, Cursor, ChatGPT, and IDEs can discover schema & query/mutate CRM data safely. | **MISSING** | Build **`.NET` MCP Server Endpoint (`/mcp`)** respecting `OrgEntity` tenant isolation & RBAC! |
| **Workspace Member Invitation Emails** | Sending real onboarding invite emails with secure signup tokens. | **Partial** (Admin creates user directly; no invite email token flow). | Add **Email Invite Token Flow** via `EmailOutbox`. |

---

## 3. Comprehensive Market Research: All 8 Types of CRM Software

To build an **all-in-one CRM system that beats every CRM on the market**, Helix CRM must cover every CRM category seamlessly inside one coherent UX (avoiding Zoho's disjointed UI and HubSpot's steep pricing walls):

| CRM Category | Market Leaders | Core Capabilities Required | Helix CRM Current State | Target Evolution |
| :--- | :--- | :--- | :--- | :--- |
| **1. Operational CRM (SFA)** | Pipedrive, Salesforce, Close | Pipeline Kanban, Lead capture & scoring, Activity management, Territories, Sales Quotas, Playbooks, Power Dialer. | Strong core (`Account`, `Contact`, `Lead`, `Deal`, `Pipeline`, `Activity`, `Calendar`). | Add **Sales Quotas & Forecasting (Commit/Best-Case)**, **Sales Sequences/Cadences**, **Territory/Team Hierarchies**, **Saved Views**. |
| **2. Analytical & RevOps CRM** | Salesforce Analytics, HubSpot Ops, Insightly | Custom Report Builder, Cohort retention, Attribution, Time-in-stage velocity, Pipeline Snapshots, Anomaly detection. | Fixed `DashboardController` + `ReportsController` + `AutonomousMonitor` stale/freshness checks. | Add **Drag-and-Drop Custom Report Builder**, **Daily Pipeline Snapshots** (historical trend comparisons), **Win/Loss Attribution**, **CSV/PDF Scheduled Digests**. |
| **3. Collaborative & Omnichannel CRM** | Chatwoot, Intercom, Front | Unified Inbox (Email, WhatsApp, Live Chat, SMS, Social), @mentions, internal threads, collision detection (who is viewing), SLA routing. | Strong Email (`EmailOutbox`, `InboundEmailDaemon`) + Ticket thread + Canned Responses. | Add **Live Chat Website Widget**, **WhatsApp Business / SMS (Twilio) Channel**, **Real-time SignalR Presence & Typing Indicators**, **@Mentions**. |
| **4. Marketing Automation CRM** | HubSpot Marketing, ActiveCampaign, Brevo | Dynamic Audience Segments, Email Broadcasts, Multi-step Drip Journeys, Web Forms & Landing Hooks, UTM tracking, Suppression & GDPR consent. | `EmailSuppression` table exists; no segments, campaigns, or web forms. | Build **Dynamic Segments**, **Email Campaign & Sequence Builder**, **Embeddable Lead Forms**, **Open/Click/UTM Tracking**. |
| **5. Service & Field Service CRM** | Zendesk, Salesforce Field Service, Zoho FSM | Knowledge Base (Help Center), Customer Portal, CSAT/NPS Surveys, SLA Policies by tier, Work Orders & Field Dispatch. | Ticket Inbox + SLA escalation daemon + Canned Responses. | Build **Public Help Center / Knowledge Base**, **Customer Self-Service Portal**, **CSAT Surveys**, **Field/Job Work Orders**. |
| **6. ERP-Integrated Operational CRM** | OpenCRM, ERPNext, Dolibarr, Odoo | Product Catalog, Quotes, Invoices, Payments, Multi-Warehouse Stock, Barcodes, Purchase Orders, Suppliers, Expense Cashbook. | `Product`, `Quote`, `Invoice`, `InvoicePayment` already built! | Build **Multi-Warehouse Inventory & Barcodes**, **Orders & Fulfillment**, **Purchase Orders & Vendors**, **Immutable Expense/Profit Ledger**, **Recurring Subscriptions**. |
| **7. Composable / Relational CRM** | Twenty, Attio, EspoCRM | **Custom Objects** (beyond custom fields), arbitrary N:M relationships, Saved Views (Table/Kanban/Calendar), Role & Field-Level Security (FLS). | Fixed core entities + `CustomFieldDefinition` JSONB (`Account`, `Contact`, `Lead`, `Deal`). | Build **Custom Objects & Relations Engine**, **Per-User Saved Views & Column Chooser**, **Field-Level Permissions (FLS)**, **Bulk Edit & Selection Bar**. |
| **8. Autonomous & AI-Native CRM** | Attio AI, Salesforce Agentforce, ServiceNow | Autonomous daemons, Semantic/Vector search (`pgvector`), AI Email/Reply drafting, Call/Thread summarization, Natural-language Copilot, Visual Workflow DAG. | `AutonomousDaemon` (SLA, Stale Deals, Lead Routing, Freshness, Fuzzy Duplicates) + basic `AutomationEngine`. | Upgrade to **Visual DAG Workflow Builder** (conditions, delays, branching, webhooks), **AI Copilot (BYO LLM / OpenAI / Anthropic / Local Ollama)**, **pgvector Semantic Search & RAG**. |

---

## 4. Complete Feature Audit: What Helix CRM Already Has vs. What Is Missing

### 4.1. What Helix CRM Already Excels At (Verified in Codebase)
1. **Clean Modern Shell & Stack:** `.NET 10`, `EF Core 10`, `PostgreSQL 17`, `Next.js 16`, `React 19`, `Tailwind CSS`, `Scalar OpenAPI`, `Docker Compose`.
2. **Multi-Tenant Foundation:** `OrgEntity` with global EF Core query filters (`OrganizationId` + `!IsDeleted`), synchronous `AuditLog` field-diff tracking, PBKDF2-SHA256 + brute-force account lockout (`FailedLoginAttempts` / `LockoutEndAt`).
3. **Core Sales & Support:** Accounts, Contacts, Leads (with 1-click conversion), Configurable Multi-Pipelines & Kanban Deals, Activities, Calendar (Month + Agenda), Tickets (with internal notes & Canned Responses).
4. **Commercial Revenue:** Products, Quotes, Invoices, `from-quote` conversion, `InvoicePayment` partial/full payment reconciliation, RFC 4180 CSV Exports & CSV Import endpoints.
5. **Email Infrastructure:** Encrypted SMTP/IMAP mailbox settings (`SecretProtector`), durable `EmailOutbox`, `InboundEmailDaemon`, RFC 5322 threading (`Message-Id`, `In-Reply-To`, `References`), and `EmailSuppression`.
6. **Autonomous Engine:** Background `AutonomousDaemon` running SLA escalation, deal stagnation penalty, lead auto-scoring & routing, contact freshness decay, and fuzzy `DuplicateDetectionService`.

### 4.2. Prioritized Missing Capabilities (Ranked by Market Impact)

#### Tier A — Platform Completeness & UX Power (Beat Twenty, Attio & EspoCRM)
1. **Modular Feature Toggles & Business Presets (*from OpenCRM*):** Workspace settings switches to enable/disable modules cleanly across UI, Search, and API without losing data.
2. **Saved Views, Inline Cell Editing, Group-By & Bulk Action Toolbar (*from Twenty*):** Save filtered views ("My Hot Leads", "Overdue Enterprise Deals") per user/team; click-to-edit cells directly in tables; group rows by stage/owner; multi-row checkboxes for bulk assign, stage change, tag, export, or delete.
3. **Trash / Recycle Bin & Member Invite Emails (*from Twenty*):** Restore soft-deleted records (`IsDeleted = true`) from `/trash` and send tokenized workspace invitation emails via `EmailOutbox`.
4. **Field-Level Security (FLS) & Granular Teams:** Team/Department groups, record sharing rules (`Own Only`, `Team`, `All`), and field-level visibility/read-only rules (e.g., hide `AnnualRevenue` or `CostPrice` from Junior Reps).
5. **Custom Objects, N:M Relations & Customizable Page Layouts (*from Twenty*):** Allow admins to define brand-new objects (e.g., `Projects`, `Vehicles`, `Contracts`) and customize record detail tabs/widgets dynamically without code deployments.
6. **File Attachments, Rich-Text Block Notes & Document Vault:** Upload/attach files (contracts, photos, PDFs) to any entity with previews, plus Notion-style rich-text notes with `@record` backlinks.
7. **Real-Time Collaboration (SignalR):** Live board updates when teammates drag deals, live ticket collision warnings ("Jordan is replying..."), `@mentions` in notes, and instant toast notifications.

#### Tier B — Operational, Inventory & Financial Depth (Beat OpenCRM, Dolibarr & Odoo)
7. **Orders & Work Orders + Public QR Tracking:** Fulfillment tracking separate from Sales Deals, with printable intake forms, completion certificates, **Code128 Barcodes**, and **QR Customer Tracking Links**.
8. **Multi-Warehouse Inventory & Unit/Pack Barcodes:** `Warehouse`, ledger-calculated `StockMovement` (`decimal(18,3)`), `StockReservation`, low-stock alerts, and keyboard-scanner lookup.
9. **Immutable Cashbook Ledger, Expenses & Job Costing:** Track vendor bills, deal/job expenses, category budgets, and real-time net profit margins per Deal/Account.
10. **Subscriptions & Recurring Billing:** Automated recurring invoice generation (monthly/annual retainers), MRR/ARR analytics, and churn tracking.
11. **Public Client Showcases & Customer Portal:** External passcode/token-protected portal where clients view active projects/boards, accept/sign quotes, pay/download invoices, and submit/track support tickets.

#### Tier C — Omnichannel, Marketing & Outbound Velocity (Beat HubSpot, Chatwoot & Close)
12. **Visual Workflow & Sequence Automation Builder:** Upgrade linear `AutomationRule` to a multi-step **DAG Workflow Engine** (Trigger $\to$ If/Else Condition $\to$ Wait/Delay $\to$ Send Email/Webhook/Update Field/Create Record).
13. **Marketing Campaigns, Dynamic Segments & Web Lead Forms:** Embeddable JS/iframe lead-capture forms, audience segmentation queries, bulk campaign sender honoring `EmailSuppression`, and open/click/UTM tracking.
14. **Omnichannel Live Chat Widget, WhatsApp & SMS:** Embeddable website chat widget (`<script src="...">`) + Twilio/WhatsApp Cloud API webhook adapters routing directly into the shared Ticket Inbox.
15. **Knowledge Base & CSAT Surveys:** Public `/help` portal with SEO-friendly articles, ticket-deflection suggestions, and automatic 1-click CSAT rating emails upon ticket resolution.
16. **VoIP / Click-to-Call & Call Intelligence:** Twilio/WebRTC softphone drawer in the CRM topbar with automatic call logging and recording attachment.

#### Tier D — AI-Native Copilot, MCP Server, Semantic Search & Scale (Beat Twenty, Salesforce Agentforce & 2026 Market)
18. **AI Copilot & Semantic RAG (`pgvector`):** Provider-agnostic AI service (OpenAI, Anthropic, Azure OpenAI, or local Ollama) with `pgvector` embeddings for natural-language queries (*"Show all healthcare deals over $50k stalled this month"*), AI email/reply drafting, and thread/call summarization.
19. **Native Model Context Protocol (MCP) Server (*from Twenty*):** Expose a secure `/mcp` endpoint (with scoped API keys / OAuth) allowing Claude, Cursor, ChatGPT, and external agents to discover workspace custom objects/fields and perform permission-checked CRM actions.
20. **OAuth2 Google/Microsoft Sync, Developer API Keys & Outbound Webhooks:** 1-click Gmail/Google Calendar & Outlook/M365 sync, scoped `X-Api-Key` management (`Shop-site` endpoints), and HMAC-signed outbound webhooks with retry queue.
21. **Full Internationalization (i18n) & Multi-Currency FX:** Multi-language UI and localized PDF/print documents + automatic exchange rate conversion to workspace base currency.
22. **Ops, Backups, Testing & Observability:** Admin backup/restore exporter, Playwright E2E test suite, PostgreSQL integration tests, OpenTelemetry metrics, and strict migration health gates.
