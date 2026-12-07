# Helix 2.0 — Phase 2 (Client 360 + Full Rollout) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `superpowers:subagent-driven-development` (recommended) or `superpowers:executing-plans` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make every client's full story readable and actionable in one workspace, then roll the Phase 1 design system across every module — so Helix stops being a set of lists and becomes a product a team can learn in minutes.

**Architecture:** One org-scoped aggregate read per client page (extend `GET /api/v1/accounts/{id}` instead of adding a parallel route), a normalized timeline shared by account and contact pages, a Files tab on the existing `/attachments` API, Notes as `ActivityType.Note`, and a consistency pass that removes the last hard-coded currency/colour strings and applies the Phase 1 tokens, guidance and states everywhere.

**Tech Stack:** Next.js 16 (App Router, `proxy.ts`, `cacheComponents`), React 19, Tailwind v4 (CSS-variable tokens in `globals.css`, no config file), SWR, Radix UI, lucide-react, Vitest. Backend: .NET 10, EF Core, PostgreSQL 17.

**Spec:** `docs/superpowers/specs/2026-12-04-helix-2-crm-overhaul-design.md` (§7.4 Client 360, §7.6 rollout, §8 Phase 2)
**Prior plan:** `docs/superpowers/plans/2026-12-04-helix-2-phase-1-foundation.md`
**Branch convention:** `helix-2-phase-2`, one commit per task, individual task review + whole-branch review.

## Global Constraints

- **Read Next.js 16 guides before writing frontend code.** Per `frontend/AGENTS.md`, read the relevant file under `frontend/node_modules/next/dist/docs/` first — at minimum `01-app/01-getting-started/03-layouts-and-pages.md`, `04-linking-and-navigating.md`, `05-server-and-client-components.md`, `10-error-handling.md`, `16-proxy.md`, and `02-guides/instant-navigation.md`.
- Tailwind v4 with **no config file**: tokens live in `frontend/src/app/globals.css`. Add tokens; never introduce `tailwind.config.*` or `postcss.config.*`.
- Every page stays a **client component using SWR**. No React Query, no Redux, no server actions, no raw `fetch` in components — go through `frontend/src/lib/api.ts`.
- **Money is decimal major units** (`decimal(18,2)`). No minor-unit or storage migration.
- **One workspace currency**, default **BDT**. Never hard-code `$`, `USD`, a hex colour, or a status label in a component; use `money()`, `useMoney()`, `CURRENCIES`, and semantic tokens.
- **Multi-tenancy is a security boundary.** Every new query filters by the `OrgEntity` global filter or an explicit organization id. Integration tests must prove another org's id returns 404.
- **Modules are a security boundary.** New UI surfaces check `enabled.<module>` (via `useEnabledModules` after Task 8) and hide themselves when the module is off; the backend module gate remains authoritative.
- **Inbound mail is derived, no schema change** (design §7.4): inbound `EmailMessage` rows reach an account through its tickets (`RelatedType = "Ticket"` → ticket belongs to the account) or through a contact's email address.
- Copy stays EN. WCAG 2.2 AA. Reduced motion honoured. Existing suites stay green (frontend 69, backend 178 unit + 31 integration at Phase 2 start).
- No new chart or animation dependency. Hand-rolled SVG charts, re-tokenized.

## Review Focus

1. **One request per client page.** The account workspace must not fan out into a dozen SWR keys; the aggregate endpoint carries header, KPIs, every tab's data and the timeline. (Test: Task 1; network check: Task 10.)
2. **Timeline correctness.** Merged items sort newest-first, never duplicate an email that is already represented as an activity, and survive a null `createdAt`. (Test: Task 3 pure function.)
3. **Inbound derivation is org-safe and bounded.** Inbound mail is matched only through this account's tickets/contacts, capped, and never leaks another org's mail. (Test: Task 1 integration.)
4. **Files are org-scoped and safe.** Upload rejects oversize/unknown types with a readable error, download goes through the authenticated endpoint, delete is confirmed. (Tests: Task 1 integration + Task 5 manual.)
5. **Notes and activities are the same model.** A note is an `ActivityType.Note`; creating one from the Notes tab shows up in the timeline and the activity list without a second table. (Test: Task 6.)
6. **Rollout leaves no `$` or hex behind.** A grep-based guard test fails on new hard-coded currency symbols or raw hex in components. (Test: Task 8.)
7. **Accessibility on the new surfaces.** Tabs are keyboard-operable with correct `aria-controls`/`role=tabpanel`; the file picker and note editor are labelled; focus returns on close. (Manual QA: Task 10.)

---

## Decisions for this phase

- **Aggregate route:** extend `GET /api/v1/accounts/{id}` rather than add `GET /accounts/{id}/workspace`. Same "one request" intent, one DTO, no duplicated query path. The DTO keeps the name `AccountDetailDto`; new fields are additive.
- **Timeline model:** a discriminated union built on the client from the aggregate response. No timeline table.
- **Notes:** `Activity` with `Type = "Note"`; no `Note` entity.
- **Files:** the existing `AttachmentsController` (`/api/v1/attachments`) is the only file API; the frontend gets its first attachment UI.
- **Health:** a deterministic label (`Healthy | Watch | At risk`) computed on the backend from data freshness, urgent (`Priority == "Urgent"`) open tickets and canonically overdue invoices, so every surface that shows health agrees. Unit-tested.
- **Contact 360:** lighter page (identity, account context, KPIs, Deals, Tickets, Activity & Comms, Files, Notes); no separate aggregate endpoint — extend `GET /api/v1/contacts/{id}` additively.
- **Guide "seen" state** stays `localStorage` (design allows Phase 1 or 2; moving it server-side is not worth a schema change yet).

---

## File Structure

New backend files:

- `backend/src/HelixCrm.Api/Features/Accounts/AccountWorkspaceQueries.cs` — invoice/attachment/email/timeline queries + KPI math extracted from the controller.
- `backend/src/HelixCrm.Api/Features/Shared/AccountHealth.cs` — deterministic health scoring.
- `backend/tests/HelixCrm.IntegrationTests/AccountWorkspaceIntegrationTests.cs` — aggregate shape, AR/won math, inbound derivation, org scoping.
- `backend/tests/HelixCrm.Tests/AccountHealthTests.cs` — health boundaries.

New frontend files:

- `frontend/src/lib/timeline.ts` — `TimelineItem`, `buildTimeline`, `filterTimeline` (pure, unit-tested).
- `frontend/src/lib/timeline.test.ts` — merge/sort/dedupe/filter tests.
- `frontend/src/components/accounts/account-workspace.tsx` — header + KPI row + quick actions (extracted from the page).
- `frontend/src/components/accounts/workspace-tabs.tsx` — tab bodies (Overview, Deals, Quotes & Invoices, Tickets, Activity & Comms, Files, Notes, People).
- `frontend/src/components/shared/timeline.tsx` — `<Timeline>` renderer with filter chips.
- `frontend/src/components/shared/files-panel.tsx` — upload/list/download/delete attachments.
- `frontend/src/components/shared/notes-panel.tsx` — note list + composer.
- `frontend/src/components/contacts/contact-workspace.tsx` — contact 360 layout.
- `frontend/src/lib/hooks/use-enabled-modules.ts` — shared enabled-module map (absorbs the three duplicated `useMemo`s).
- `frontend/src/components/shared/not-found-card.tsx` — shared 404 card.
- `frontend/src/lib/rollout.test.ts` — grep guard for hard-coded `$`/hex in components.

Modified files (high level):

- `backend/.../Accounts/AccountsController.cs`, `Contacts/ContactsController.cs`, DTOs.
- `frontend/src/lib/types.ts` — additive workspace/contact/file/timeline types.
- `frontend/src/lib/api.ts` — `useAttachments`, `mutateAttachments`, contact workspace fields.
- `frontend/src/app/(app)/accounts/[id]/page.tsx`, `contacts/[id]/page.tsx` — rebuilt on the workspace components.
- `frontend/src/lib/guides.ts` — entries for the new tabs/surfaces.
- `frontend/src/components/shell/*`, `settings/*`, module pages — consistency pass.
- `frontend/src/app/(app)/loading.tsx` + `not-found.tsx` — deferred-minor fixes.
- `docs/roadmap.md`, `docs/features.md` — record the shipped workspace.

---

## Task 1: Aggregate account workspace data (backend)

**Files:**
- Create: `backend/src/HelixCrm.Api/Features/Accounts/AccountWorkspaceQueries.cs`
- Create: `backend/src/HelixCrm.Api/Features/Shared/AccountHealth.cs`
- Modify: `backend/src/HelixCrm.Api/Features/Accounts/AccountsController.cs`
- Create: `backend/tests/HelixCrm.IntegrationTests/AccountWorkspaceIntegrationTests.cs`
- Create: `backend/tests/HelixCrm.Tests/AccountHealthTests.cs`

**Interfaces (produced):**
```csharp
public record InvoiceRefDto(Guid Id, string Number, string Status, decimal Total,
    decimal AmountPaid, decimal BalanceDue, string Currency, DateTime IssueDate, DateTime? DueDate);
public record AttachmentRefDto(Guid Id, string FileName, string ContentType, long SizeBytes,
    string UploadedByName, DateTime CreatedAt);
public record EmailRefDto(Guid Id, string Direction, string Status, string Subject,
    string FromAddress, string ToAddress, string? ContactName, DateTime? SentAt,
    DateTime? ReceivedAt, Guid? TicketId, string? TicketNumber, DateTime CreatedAt);
public record AccountKpisDto(decimal OpenPipeline, int OpenDealCount, decimal WonRevenue,
    decimal OutstandingAr, int OpenTicketCount, int UrgentTicketCount, DateTime? LastActivityAt);
public record AccountHealthDto(string Label, int Score, string[] Reasons);
```
`AccountDetailDto` gains: `List<InvoiceRefDto> Invoices`, `List<AttachmentRefDto> Attachments`, `List<EmailRefDto> Emails`, `AccountKpisDto Kpis`, `AccountHealthDto Health`.

- [ ] **Step 1: Write the failing integration tests**

Seed two organizations; in org A create an account with one open deal (৳100), one won deal (৳40), one paid invoice (total ৳60, paid ৳60), one sent invoice (total ৳50, balance ৳50), one overdue invoice (balance ৳25), a contact, a ticket owned by the account, and one inbound email linked to that ticket. Assert:

```csharp
Assert.Equal(100m, dto.Kpis.OpenPipeline);
Assert.Equal(1, dto.Kpis.OpenDealCount);
Assert.Equal(60m, dto.Kpis.WonRevenue);          // received cash = payments
Assert.Equal(75m, dto.Kpis.OutstandingAr);       // 50 + 25 balances
Assert.Contains(dto.Emails, e => e.Direction == "Inbound" && e.TicketNumber == ticket.Number);
Assert.Single(dto.Attachments);
```

Then request the same id as a user from org B and assert `404`.

- [ ] **Step 2: Run tests to confirm they fail**

```bash
cd backend
dotnet test tests/HelixCrm.IntegrationTests --filter AccountWorkspace
```
Expected: compile error / failing assertions.

- [ ] **Step 3: Implement the queries**

In `AccountWorkspaceQueries.cs`, one method per section, all `AsNoTracking()`, all implicitly org-scoped by `OrgEntity`, ordered and capped (`Take(200)`):

- Invoices: `db.Invoices.Where(i => i.AccountId == id)`.
- Attachments: `db.Attachments.Where(a => a.RelatedType == EntityTypes.Account && a.RelatedId == id)` joined to the uploader.
- Emails: outbound `EmailMessage` rows where `RelatedType == "Account" && RelatedId == id` **or** `ContactId` in the account's contacts, plus inbound rows whose `RelatedId` is one of the account's ticket ids; order by `ReceivedAt ?? SentAt ?? CreatedAt`; cap 200. Deduplicate by `Id`.
- KPIs: open pipeline from open deals; `WonRevenue` = sum of `InvoicePayment.Amount` for the account's invoices; `OutstandingAr` = sum of `BalanceDue` where status is `Sent | PartiallyPaid | Overdue`; ticket counts from open/pending and urgent priority; `LastActivityAt` = max activity/email timestamp.
- Health: `AccountHealth.Compute(dataFreshnessScore, urgentOpenTickets, overdueInvoices)` → score 0–100 and label.

- [ ] **Step 4: Wire into `Get(Guid id)`**

Replace the inline queries with the helpers, keep the existing response fields byte-for-byte compatible, and append the new lists. Do not change the route.

- [ ] **Step 5: Run the suite**

```bash
cd backend
dotnet test
```
Expected: all green, including the new workspace and health tests.

- [ ] **Step 6: Commit**

```bash
git add -A && git commit -m "feat(accounts): aggregate workspace data in the account detail endpoint"
```

---

## Task 2: Contact 360 data (backend)

**Files:**
- Modify: `backend/src/HelixCrm.Api/Features/Contacts/ContactsController.cs`
- Modify: `backend/tests/HelixCrm.IntegrationTests/AccountWorkspaceIntegrationTests.cs` (or a new contact test file)

**Interfaces (produced):** `ContactDetailDto` gains `List<EmailRefDto> Emails`, `List<AttachmentRefDto> Attachments`, and `ContactKpisDto(int OpenDeals, decimal OpenPipeline, int OpenTickets, DateTime? LastActivityAt)`.

- [ ] **Step 1: Write the failing test** — a contact with one open deal and one ticket returns the KPI values; an inbound email addressed to the contact's email appears in `Emails`; another org's contact id returns 404.
- [ ] **Step 2: Implement** — reuse `AccountWorkspaceQueries` helpers where possible; match emails by `ContactId` or `ToAddress/FromAddress == contact.Email` (case-insensitive), capped at 100.
- [ ] **Step 3: Run** `dotnet test` — green.
- [ ] **Step 4: Commit** `feat(contacts): aggregate contact 360 data`.

---

## Task 3: Timeline model (frontend, pure)

**Files:**
- Create: `frontend/src/lib/timeline.ts`
- Create: `frontend/src/lib/timeline.test.ts`

**Interfaces (produced):**
```ts
export type TimelineKind = "activity" | "email" | "note";
export interface TimelineItem {
  id: string;
  kind: TimelineKind;
  at: string;              // ISO timestamp, never null
  title: string;
  body?: string | null;
  actor?: string | null;
  email?: EmailRef | null;
  activity?: Activity | null;
  direction?: "Inbound" | "Outbound" | null;
  status?: string | null;
}
export function buildTimeline(input: {
  activities: Activity[];
  emails: EmailRef[];
  notes?: Activity[];      // may overlap activities; dedupe by id
}): TimelineItem[];
export function filterTimeline(items: TimelineItem[], filter: "all" | "activity" | "email" | "note"): TimelineItem[];
```

- [ ] **Step 1: Write failing tests** — newest-first ordering; a note that also appears in `activities` is emitted once; an email already represented by an activity with `emailStatus` is emitted once; a null/missing timestamp is skipped rather than producing `Invalid Date`; filter chips return only their kind.
- [ ] **Step 2: Implement** the pure functions with no React imports.
- [ ] **Step 3: Run** `cd frontend && npm test` — green.
- [ ] **Step 4: Commit** `feat(frontend): timeline model for client and contact workspaces`.

---

## Task 4: Client Workspace page

**Files:**
- Create: `frontend/src/components/accounts/account-workspace.tsx`
- Create: `frontend/src/components/accounts/workspace-tabs.tsx`
- Create: `frontend/src/components/shared/timeline.tsx`
- Modify: `frontend/src/app/(app)/accounts/[id]/page.tsx`
- Modify: `frontend/src/lib/types.ts`, `frontend/src/lib/api.ts`
- Modify: `frontend/src/lib/guides.ts` (+ `guides.test.ts`)

**Behavior:**
- **Header:** monogram/logo, name, status, tags, domain, industry, location, owner, health pill with `InfoTip` explaining the reasons.
- **Quick actions:** Log activity · Email · Call · Schedule · New deal · New quote · New invoice · New ticket. Actions deep-link with `?accountId=` (or open the existing dialogs) and are hidden when their module is disabled.
- **KPI row:** Open pipeline · Won revenue · Outstanding AR · Open tickets, each `money()`-formatted with the workspace currency and an `InfoTip` defining it.
- **Tabs:** Overview · Deals · Quotes & Invoices · Tickets · Activity & Comms · People. (The **Files** and **Notes** tabs are added by Tasks 5 and 6; do not import components that do not exist yet.) Tabs use `TabsList/TabsTrigger/TabsContent` with counts; the tab list scrolls horizontally on small screens.
- **Activity & Comms:** `<Timeline items={buildTimeline(...)} />` with filter chips (All / Activity / Email / Note) and a teaching empty state.
- **Right rail:** Relationship, Custom fields, Quick actions, Health reasons.
- **Loading/empty/error:** skeleton mirrors the final layout; each tab has a teaching empty state with its primary action.

- [ ] **Step 1: Add types + hooks** — extend `AccountDetail` in `types.ts`; add `EmailRef`, `InvoiceRef`, `AttachmentRef`, `AccountKpis`, `AccountHealth`; no new fetch hook (the page keeps `useAccount`).
- [ ] **Step 2: Build the components** — extract the current page's header/KPI/rail markup into `account-workspace.tsx`; keep the edit/delete/contact/activity dialogs wired.
- [ ] **Step 3: Add the guide entry** — update the Accounts guide with the workspace tabs and quick actions; `guides.test.ts` still passes.
- [ ] **Step 4: Verify** — `npm test`, `npm run lint`, `npm run build`.
- [ ] **Step 5: Commit** `feat(frontend): client workspace with 360 tabs and timeline`.

---

## Task 5: Files tab (attachments)

**Files:**
- Create: `frontend/src/components/shared/files-panel.tsx`
- Modify: `frontend/src/lib/api.ts` — `useAttachments(relatedType, relatedId, options?)`, `uploadAttachment(file, relatedType, relatedId)`, `deleteAttachment(id)`.
- Modify: `frontend/src/components/accounts/workspace-tabs.tsx`

**Behavior:**
- Drag-and-drop + keyboard-reachable "Choose file" input; accepts the same types the backend accepts; shows per-file progress state.
- List: name, size, type icon, uploader, date, download and delete actions (delete behind `ConfirmDialog`).
- Errors are human-readable (`toast.error`), never raw exception text.
- Empty state teaches: "Drop proposals, contracts or screenshots here."

- [ ] **Step 1: Add the API helpers** (multipart upload through the existing endpoint; `mutate` the attachments key on success).
- [ ] **Step 2: Build `FilesPanel`** with accessible labels and a busy state.
- [ ] **Step 3: Wire into the account workspace** and gate on the Documents/attachments module if one exists. (Task 7 wires the same panel into the contact workspace.)
- [ ] **Step 4: Verify** — tests/lint/build; manual upload/download/delete against Docker.
- [ ] **Step 5: Commit** `feat(frontend): files tab on client and contact workspaces`.

---

## Task 6: Notes tab

**Files:**
- Create: `frontend/src/components/shared/notes-panel.tsx`
- Modify: `frontend/src/components/accounts/workspace-tabs.tsx`, `frontend/src/components/shared/activity-dialog.tsx`

**Behavior:**
- Composer: textarea + "Add note"; posts an `Activity` with `type: "Note"`, `relatedType`, `relatedId`, `subject` derived from the first line.
- List: newest-first cards with author and relative time; edit/delete reuse the activity endpoints and confirm destructive actions.
- The note appears immediately in the Activity & Comms timeline (same SWR mutate).

- [ ] **Step 1: Add a preset mode to `ActivityDialog`** (`defaultType="Note"`, submit label "Add note") instead of a second form implementation.
- [ ] **Step 2: Build `NotesPanel`** on top of the activities API filtered by `type=Note`.
- [ ] **Step 3: Wire the account workspace + guide entry.** (Task 7 wires the same panel into the contact workspace.)
- [ ] **Step 4: Verify + commit** `feat(frontend): notes tab backed by activities`.

---

## Task 7: Contact 360 page

**Files:**
- Create: `frontend/src/components/contacts/contact-workspace.tsx`
- Modify: `frontend/src/app/(app)/contacts/[id]/page.tsx`, `frontend/src/lib/types.ts`, `frontend/src/lib/guides.ts`

**Behavior:** identity header (avatar, title, account link, owner, tags), KPI row (open deals, open pipeline, open tickets, last touch), tabs Overview · Deals · Tickets · Activity & Comms · Files · Notes, right rail with account context and quick actions (email, call, log activity, create deal/ticket).

- [ ] **Step 1: Extend the `ContactDetail` type** with `emails`, `attachments`, `kpis`.
- [ ] **Step 2: Build the page** reusing `Timeline`, `FilesPanel`, `NotesPanel`.
- [ ] **Step 3: Verify + commit** `feat(frontend): contact 360 workspace`.

---

## Task 8: Full module rollout + Phase 1 deferred minors

**Files (representative):**
- Create: `frontend/src/lib/hooks/use-enabled-modules.ts`
- Create: `frontend/src/components/shared/not-found-card.tsx`
- Create: `frontend/src/lib/rollout.test.ts`
- Modify: `frontend/src/components/shell/{sidebar,topbar,command-palette}.tsx` — consume `useEnabledModules`
- Modify: `frontend/src/app/(app)/loading.tsx` — content-only skeleton inside the shell
- Modify: `frontend/src/app/(app)/not-found.tsx`, `frontend/src/app/not-found.tsx` — shared card
- Modify: all module pages/dialogs — token, state and guide consistency
- Modify: `frontend/src/components/shell/app-shell.tsx` — route-change focus edge
- Modify: `frontend/src/lib/*.test.ts` — shared CSS walk helper

**Scope:**
1. `useEnabledModules()` replaces the three duplicated `useMemo` maps.
2. `NotFoundCard` shared by both not-found routes.
3. Loading boundary renders the page skeleton only (no nested `h-dvh` shell).
4. Focus returns to a sensible element when the route changes while the mobile drawer is open.
5. Restore the palette "create from any page" hint on desktop.
6. Add the missing tests: `MoneyProvider`/`useMoney`, `loading.tsx`, shortcuts footer path + `localStorage` throw + textarea/select typing guard, guide coverage for every nav route and workspace tab.
7. **Rollout audit:** every list/detail/dialog/settings page uses the v2 tokens, consistent focus/hover/disabled/error states, `Skeleton` while loading, a teaching `EmptyState`, and a guide entry. Fix the remaining hard-coded currency/hex strings found by `rollout.test.ts`.

- [ ] **Step 1: Write `rollout.test.ts`** — scan `src/**/*.tsx` for `\$[0-9]` and `#[0-9a-fA-F]{3,8}` outside `globals.css`/token files; assert none. Run it; record current offenders as the worklist.
- [ ] **Step 2: Implement 1–6**, committing in small groups.
- [ ] **Step 3: Do the audit page by page** (`dashboard, accounts, contacts, leads, deals, activities, calendar, tickets, quotes, invoices, products, reports, settings`) and fix drift.
- [ ] **Step 4: Verify** — `npm test`, `npm run lint`, `npm run build`; backend suite untouched but re-run.
- [ ] **Step 5: Commit** `refactor(frontend): module rollout consistency and deferred Phase 1 minors`.

---

## Task 9: Verification and manual QA

**Files:**
- Modify: `docs/roadmap.md`, `docs/features.md` — record the shipped workspace.
- Modify: `.superpowers/sdd/helix-2-phase-2/progress.md` — ledger.

- [ ] **Step 1: Full automated gate**

```bash
cd frontend && npm test && npm run lint && npm run build
cd ../backend && dotnet build HelixCrm.slnx && dotnet test
docker compose up -d --build && docker compose ps
```
Expected: all green; `helix-db` healthy, `helix-api` and `helix-web` up.

- [ ] **Step 2: Manual QA checklist (Playwright + installed Chrome, light and dark)**

1. Account workspace: one network request for the page; header/KPIs show `৳`; every tab opens with content and a teaching empty state where empty.
2. Timeline: filter chips work; an email appears once; newest first.
3. Files: upload, download, delete with confirmation; oversize file shows a readable error.
4. Notes: add a note; it appears in Notes and Activity & Comms immediately.
5. Contact 360: account context links back; KPIs match the account totals.
6. Module off (e.g. Tickets) hides the Tickets tab and quick action without breaking the page.
7. Keyboard: tabs (`←/→`, `Home/End`), file input, note composer, dialog focus return.
8. Mobile 390px: tab strip scrolls, rail stacks, drawer still traps focus and restores scroll.
9. Reduced motion: transitions clamp; contrast: body ≥ 4.5:1 in both themes for every accent.
10. Console clean on every route; no 404s except deliberate ones.

- [ ] **Step 3: Record evidence** in the progress ledger and commit docs.

---

## Definition of Done

- Account and contact pages answer "what is this client's whole story?" without leaving the page.
- One aggregate request per workspace; no client-side fan-out.
- Files and notes are first-class, org-scoped and safe.
- Every module is visually consistent with the Phase 1 system; no hard-coded `$`/hex remains (guard test).
- All deferred Phase 1 minors are closed or explicitly re-deferred with a reason.
- Frontend tests, lint, build and the backend suite are green; Docker stack verified; QA checklist signed off.
- `docs/roadmap.md` and `docs/features.md` reflect what shipped.
