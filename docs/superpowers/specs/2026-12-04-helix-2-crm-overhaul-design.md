# Helix 2.0 — CRM/ERP UI‑UX & Usability Overhaul (Design)

Status: **Draft for approval**
Date: 2026‑12‑04
Owner: product + frontend (Helix CRM)

---

## 1. Intent and why

Helix CRM should stop feeling like a generic admin panel and become a proper,
polished CRM/ERP that a team can learn in minutes:

- every client's full story in one place,
- everything manageable from inside the product,
- **BDT as the default currency**, changeable by the workspace,
- **in‑app visual guidance** for every module and function,
- a **UI/UX layer strong enough to be the headline feature**,
- while staying simple to use and cheap to maintain.

Why now: the current UI is visually generic (indigo‑on‑gray), navigation is
hard‑coded in three places and already out of sync, there is no tooltip or
onboarding/help system, and currency is USD‑only and admin‑only with no BDT.
The product is functionally rich but under‑presented and hard to learn.

---

## 2. Goals

- **G1 Design system v2** — a real token layer (color incl. an accent picker,
  type scale, spacing, radius, elevation, motion), light + dark, WCAG AA.
- **G2 One shell, one nav** — a single source of truth for navigation; a
  module‑aware, grouped, collapsible, searchable app shell that works on mobile.
- **G3 360° client record** — one workspace per client unifying deals, quotes,
  invoices, tickets, email, calls, activity, files, notes and people, with
  next‑action and quick actions.
- **G4 In‑app guidance** — per‑module "what is this / how to use it" panels,
  field tooltips, a first‑run guided checklist, a shortcut cheat‑sheet, and
  empty states that teach.
- **G5 Currency** — default **BDT**, one workspace currency that an admin can
  change, correct `৳` formatting everywhere.
- **G6 Consistency & maintainability** — reusable primitives, no duplicated
  navigation, no hard‑coded color/currency strings, covered by tests.

## 3. Non‑goals

- No external **client portal** (deferred; internal 360° record only for now).
- No port of OpenCRM's MySQL workarounds, raw SSE/Redis, Rust stage, or
  own‑mail‑server SSH installer.
- Not building the full set of new ERP modules in this effort; the system and
  shell land first, modules follow in phases.
- No change to the auth model, tenancy model, or data‑integrity rules.
- No FX conversion or multi‑currency reporting: the workspace uses **one**
  currency, and changing it does not convert historical amounts.

## 4. Anti‑goals (what would make this a failure)

- Prettier but slower, or prettier but more confusing.
- Breaking existing routes, data, multi‑tenant scoping, or the existing test
  suite.
- Pulling in heavy chart/animation dependencies that hurt performance.
- Color or currency values hard‑coded inside components again.

## 5. Constraints

- **Next.js 16** (`cacheComponents`, `partialPrefetching`, `proxy.ts` instead of
  middleware), **React 19**, **Tailwind v4** using CSS variables in one file
  (`frontend/src/app/globals.css`) — there is no Tailwind config file.
- Per `frontend/AGENTS.md`, the relevant guides under
  `frontend/node_modules/next/dist/docs/` must be read before writing code
  (notably `01-app/01-getting-started/16-proxy.md`, `08-caching.md`,
  `05-server-and-client-components.md`, `02-guides/instant-navigation.md`).
- Backend is **.NET 10** + PostgreSQL, multi‑tenant. Every ported query/entity
  must be organization‑scoped.
- Money is stored today as **decimal major units** (`decimal(18,2)`) and
  quantities as decimals; this effort must not introduce a storage or
  minor‑unit migration. Existing tests must keep passing (104 unit, 12
  integration).
- Must run via `docker compose`.
- All current pages are client components using **SWR**; the data layer stays
  SWR unless a later decision changes it.

---

## 6. Approaches considered

- **A — Foundation first (chosen).** Rebuild the design system + app shell +
  guidance + currency as one coherent foundation, then roll the system across
  every module and build the client 360 record.
  *Trade‑off:* bigger up‑front lift; best ceiling; everything after it is
  cheaper and consistent.
- **B — Incremental in place.** Retheme the existing structure and bolt on
  guidance + currency + client 360 without rebuilding the shell.
  *Trade‑off:* faster first paint; the nav stays duplicated and the visual
  language stays inconsistent — it fights the "advanced UI" goal.
- **C — UI foundation only.** Design system + shell + guidance + currency now;
  defer client 360 and modules.
  *Trade‑off:* safest, but the headline ask ("every client in one place")
  arrives late.

The user chose **A** and **360° client record (internal)**. Why A fits: the
request is explicitly UI/UX‑led and system‑wide; rebuilding the foundation once
is what makes the rest simple and maintainable.

---

## 7. The design

### 7.1 Design tokens v2

Three layers, all in `globals.css` (semantic tokens) with a small TS map where
code needs to enumerate values (accent picker, charts):

1. **Primitive** — raw palette ramps (neutral + accent hues).
2. **Semantic** — `background/surface/border/foreground/muted/brand/success/
   warning/danger/info/...` (the names components already use, so most call
   sites keep working).
3. **Component** — only where a component needs its own token (e.g. table row
   hover), defined as semantic aliases.

Additions beyond today:

- **Accent picker.** A fixed set of curated accents (e.g. Helix Violet
  default, Ocean, Emerald, Amber, Rose, Slate). Selecting one rewrites the
  `--brand*` and `--ring` tokens at runtime; persisted per user. Default
  remains a distinctive Helix violet, not the design‑engine's generic navy.
- **Type scale tokens** (`--text-2xs…--text-3xl`) replacing arbitrary px values;
  body 14px UI / 16px reading, line‑height 1.5.
- **Spacing, radius, elevation, motion tokens.** Motion tokens replace the
  ad‑hoc animation classes (keeping `.animate-in-up` etc. as aliases) and honor
  `prefers-reduced-motion`.
- **Dark mode parity** for every token, contrast checked to ≥ 4.5:1 body.

### 7.2 Currency (BDT default, one workspace currency)

**Decision: A — one workspace currency.** There is no FX layer; every record,
aggregate and report is in the workspace currency. An admin can change that
currency; users do not each pick a different one.

- Extend the symbol map and support at least: **BDT ৳**, USD, EUR, GBP, INR,
  CAD, AUD, JPY, AED, SAR, MYR, SGD, PKR, LKR, NPR.
- **Backend:**
  - `Organization.Currency` defaults to **BDT** (seed + new organizations).
  - Workspace settings let an admin change it; `OrganizationDto` carries it.
  - No new user‑preference column and no FX table.
  - Record create paths stamp the workspace currency.
- **Formatting:** one `useMoney()` / `MoneyProvider` seeded from
  `organization.currency`; charts read from it instead of `"USD"`. Record
  create dialogs stop offering a per‑record currency and inherit the workspace
  currency.
- **Honesty note:** changing the workspace currency does **not** convert
  historical amounts (no FX). Amounts keep their numeric value and are
  interpreted in the new currency. This is acceptable because there is exactly
  one workspace currency by design; true cross‑currency history would be a
  separate project.
- **Fix** the hard‑coded `$` in `shared/record-sections.tsx` custom fields and
  the hard‑coded `$2.1M` on the login hero.

### 7.3 App shell and navigation (single source of truth)

- New `frontend/src/lib/navigation.ts` describing sections, items, icons,
  module keys, required permissions, badge sources and guide keys.
- **Sidebar** consumes it: grouped sections, collapsible, an inline nav filter,
  module‑aware (items whose module is disabled are hidden, matching the backend
  module gate), recent/favorite shortcuts, accurate teammate count.
- **Topbar breadcrumbs**, the **Create** menu, and the **command palette** are
  all generated from the same config — eliminating today's three divergent
  copies.
- Phase 1 gating is **role‑based + module‑enabled**, using the existing
  `GET /api/v1/modules` state. It does **not** reflect `PermissionPolicy`
  until that policy is actually enforced by the API, so the UI never promises
  access the backend does not enforce.
- Responsive: persistent rail on `lg+`, overlay drawer on small screens,
  full keyboard operation; route‑level `loading.tsx` / `error.tsx` /
  `not-found.tsx` added.

### 7.4 Client 360 record

Rebuild `accounts/[id]` as a **Client Workspace**:

- **Header:** identity, logo/monogram, health, owner, tags, and a primary
  quick‑action bar (log activity, email, call, schedule, create deal/quote/
  invoice/ticket).
- **KPI row:** open pipeline, won revenue (received cash), outstanding AR,
  open tickets.
- **Tabs — progressive disclosure:** Overview · Deals · Quotes & Invoices ·
  Tickets · Activity & Comms · Files · Notes · People (contacts).
- **Activity & Comms** merges activities, outbound email, calls and notes into
  one timeline. Inbound mail is **derived without a schema change** by joining
  inbound messages through the account's tickets and matching contact email
  addresses; a direct `AccountId` on inbound messages is a later improvement.
  "One‑to‑one connectivity" is therefore the client record as the hub.
- Backed by one org‑scoped aggregate endpoint
  `GET /api/v1/accounts/{id}/workspace` returning the sections + timeline, so
  the page does not fan out into a dozen client requests. Contacts get a
  lighter 360 page.

### 7.5 In‑app guidance system

- `frontend/src/lib/guides.ts` registry: one entry per module/function —
  `{ key, title, what, how, keyActions[], shortcuts[], related[] }`.
  Adding a module means adding one entry.
- Components:
  - `InfoTip` — accessible tooltip (Radix tooltip is already installed but
    unused), used on fields, KPIs and nav items.
  - `GuideButton` + `GuideDrawer` — "What is this? / How to use it" per page.
  - `PageIntro` — a dismissible first‑visit explainer under the page header.
  - `OnboardingChecklist` — dashboard checklist for first‑run setup.
  - Teaching variants of `EmptyState` and a keyboard **shortcut cheat‑sheet**.
- "Seen" state persists per user (localStorage first; server‑side later if
  wanted).

### 7.6 Field/empty/loading polish and module rollout

- Refresh primitives (`button`, `fields`, `dialog`, `data-table`, badges,
  charts) onto the v2 tokens; consistent focus, hover, disabled and error
  states; `Skeleton` everywhere.
- Roll the system across every existing module: lists, detail pages, create/
  edit dialogs, settings tabs.
- Then add operational/ERP modules per the earlier port plan, each inheriting
  `OrgEntity` and the same shell + guide entry.

---

## 8. Phasing

- **Phase 1 — Foundation.** Tokens v2 + accent picker; currency (BDT default,
  user preference, migration, formatting provider); `navigation.ts` + rebuilt
  sidebar/topbar/palette; primitives refresh; guidance framework + onboarding
  checklist; route‑level loading/error/not‑found.
- **Phase 2 — Client 360 + full rollout.** Client Workspace + contact 360 +
  aggregate endpoint; restyle all modules and settings.
- **Phase 3 — ERP depth.** Port operational modules from the earlier plan.

Each phase ships working and verified on its own; no phase leaves the app in a
broken state.

## 9. Decisions (settled) and what is left to the builder

Settled in review:

- **Persistence:** the workspace currency lives on `Organization.Currency`
  (admin‑changeable, default BDT); there is no per‑user currency column.
  Theme/accent stay `localStorage` in Phase 1 (as today); server‑side UI
  preferences are a later optional addition.
- **Inbound mail:** derived via tickets + contact email match; no schema change
  in this effort.
- **Nav gating:** role + module‑enabled only until `PermissionPolicy` is
  enforced by the API.
- **Charts:** keep the hand‑rolled SVG charts and re‑token them; no new chart
  library.
- **Frontend tests:** add **Vitest** + a `test` script for pure logic (currency,
  navigation, guides); no browser/E2E suite in this effort.
- **Phase 3 authority:** `docs/master-development-plan.md` + `docs/roadmap.md`;
  Phase 3 is follow‑on work, not part of this effort's execution scope.

Left to the builder:

- Final accent palette hexes and contrast verification per theme.
- Whether "guide seen" state persists server‑side in Phase 1 or Phase 2
  (recommend Phase 2).
- Exact KPI set on the client header per module availability.
- i18n (EN/RU) is out of scope for this effort; copy stays EN for now.

## 10. Testing and verification

- Unit (Vitest): currency formatting + workspace‑currency resolution,
  `navigation.ts` filtering, guide registry shape.
- Backend: workspace currency default BDT + admin update tests; existing suites
  green.
- Visual/UX QA in Docker: light + dark, 375/768/1024/1440, keyboard‑only,
  focus visibility, reduced‑motion, contrast.
- Build green (`dotnet build`, `next build`), full test run, and a manual
  click‑through of every route.
