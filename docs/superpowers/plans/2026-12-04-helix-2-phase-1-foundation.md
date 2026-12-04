# Helix 2.0 — Phase 1 (Foundation) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `superpowers:subagent-driven-development` (recommended) or `superpowers:executing-plans` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rebuild Helix's UI foundation — design tokens, one navigation source, in-app guidance, and BDT-default currency — so every later module inherits a coherent, learnable interface.

**Architecture:** Frontend-only foundation plus a small backend currency change. A `navigation.ts` config becomes the single source for sidebar/topbar/palette; a `guides.ts` registry feeds tooltips, per-page intros and the guide drawer; a `MoneyProvider` centralizes formatting; `globals.css` gains a three-layer token system with a runtime accent picker. Backend: `Organization.Currency` defaults to BDT with an admin-updatable endpoint (already exists).

**Tech Stack:** Next.js 16 (App Router, `proxy.ts`, `cacheComponents`), React 19, Tailwind v4 (CSS-variable tokens in `globals.css`, no config file), SWR, Radix UI, lucide-react, Vitest (new). Backend: .NET 10, EF Core, PostgreSQL.

**Spec:** `docs/superpowers/specs/2026-12-04-helix-2-crm-overhaul-design.md`

## Global Constraints

- **Read Next.js 16 guides before writing frontend code.** Per `frontend/AGENTS.md`, read the relevant file under `frontend/node_modules/next/dist/docs/` first — at minimum `01-app/01-getting-started/03-layouts-and-pages.md`, `04-linking-and-navigating.md`, `05-server-and-client-components.md`, `11-css.md`, `10-error-handling.md`, `16-proxy.md`, and `02-guides/instant-navigation.md`.
- Tailwind v4 with **no config file**: tokens live in `frontend/src/app/globals.css` (`:root`, `.dark`, `@theme inline`). Add tokens; do not introduce `tailwind.config.*` or `postcss.config.*`.
- Keep every existing semantic token name (`--brand`, `--surface`, `--border`, …) so current utilities and components keep working.
- **Money is decimal major units** (`decimal(18,2)`); do not add a minor-unit/storage migration.
- **One workspace currency**, default **BDT**, admin-changeable. No FX, no per-user currency column.
- Every page remains a client component using SWR; do not add React Query, Redux, or server actions.
- Money must render `—` for null/NaN and must never throw for an unknown currency code.
- Copy stays EN for this phase.
- Existing tests must stay green: 104 unit, 12 PostgreSQL integration.

## Review Focus

1. **Currency formatting on odd input** — `money()` must not throw or print `NaN`/`undefined` for an unknown code, a null value, a negative value, or compact mode. (Test: Task 1.)
2. **Nav never hides too much (or too little)** — a disabled module or a restricted role must not remove core items or Settings, and must not reveal items the API rejects. (Tests: Task 3.)
3. **Guidance must exist for every reachable route** — a route with no guide entry must not crash the page header or open an empty drawer. (Test: Task 6.)
4. **Guidance is keyboard/AT reachable** — tooltips and the guide drawer must be focusable and labelled. (Manual QA: Task 6.)
5. **Accent + dark mode contrast and no first-paint flash** — every accent keeps body text ≥ 4.5:1 in both themes, and the pre-hydration script applies the saved accent before paint. (Manual QA + metadata test: Task 4.)

---

## File Structure

New files:

- `frontend/vitest.config.ts` — test runner config.
- `frontend/src/lib/currency.ts` — currency catalog, symbols, `DEFAULT_CURRENCY`.
- `frontend/src/lib/utils.test.ts` — currency formatting tests.
- `frontend/src/lib/navigation.ts` — `NavSection`/`NavItem`, `NAV_SECTIONS`, `SETTINGS_ITEM`, `QUICK_CREATE`, `filterNav`, `navItemForPath`.
- `frontend/src/lib/navigation.test.ts` — nav filtering tests.
- `frontend/src/lib/scripts/…` — none.
- `frontend/src/lib/money.tsx` — `MoneyProvider`, `useMoney`.
- `frontend/src/lib/accents.ts` — accent metadata + `ACCENTS`.
- `frontend/src/lib/accents.test.ts` — accent metadata shape tests.
- `frontend/src/lib/guides.ts` — `GuideEntry`, `GUIDES`, `guideForPath`.
- `frontend/src/lib/guides.test.ts` — guide coverage tests.
- `frontend/src/components/ui/info-tip.tsx` — accessible tooltip.
- `frontend/src/components/ui/page-intro.tsx` — dismissible first-visit explainer.
- `frontend/src/components/shell/guide-drawer.tsx` — `GuideButton`, `GuideDrawer`.
- `frontend/src/components/shell/shortcuts-dialog.tsx` — keyboard cheat-sheet.
- `frontend/src/components/shared/onboarding-checklist.tsx` — dashboard first-run checklist.
- `frontend/src/app/(app)/loading.tsx`, `error.tsx`, `not-found.tsx` — route boundaries.
- `frontend/src/components/shell/shell-skeletons.tsx` — shared loading skeletons (extracted from `workspace-provider.tsx`).
- Backend: `backend/src/HelixCrm.Api/Common/CurrencyCatalog.cs`; migration under `backend/src/HelixCrm.Api/Migrations/`.

Modified files:

- `frontend/package.json` — add `vitest`, `test` scripts.
- `frontend/src/lib/utils.ts` — `money()` uses the currency catalog.
- `frontend/src/lib/api.ts` — add `useModules()`.
- `frontend/src/lib/types.ts` — `ModuleState`, `ModulesResponse`.
- `frontend/src/app/globals.css` — token system + accent blocks.
- `frontend/src/app/layout.tsx` — pre-hydration accent script.
- `frontend/src/components/providers.tsx` — accent in `ThemeProvider`, add `TooltipProvider`.
- `frontend/src/components/ui/layout.tsx` — `PageHeader` renders guide button + intro.
- `frontend/src/components/shell/sidebar.tsx`, `topbar.tsx`, `command-palette.tsx`, `app-shell.tsx` — consume nav config.
- `frontend/src/components/shared/charts.tsx`, `record-sections.tsx` — currency + `$` fix.
- `frontend/src/app/login/page.tsx` — BDT hero value.
- `frontend/src/components/settings/workspace-settings.tsx` — currency list, accent picker.
- `frontend/src/app/(app)/dashboard/page.tsx` — mount onboarding checklist.
- `backend/src/HelixCrm.Api/Domain/Entities.cs` — `Organization.Currency` default.
- `backend/src/HelixCrm.Api/Data/HelixDbContext.cs` — currency default value.
- `backend/src/HelixCrm.Api/Data/DbSeeder.cs` — seed BDT.
- `backend/src/HelixCrm.Api/Features/Config/OrganizationController.cs` — validate against catalog.
- `backend/tests/HelixCrm.IntegrationTests/OrganizationCurrencyIntegrationTests.cs` — new test.

---

## Task 1: Vitest + BDT currency formatting

**Files:**
- Modify: `frontend/package.json`
- Create: `frontend/vitest.config.ts`
- Create: `frontend/src/lib/currency.ts`
- Create: `frontend/src/lib/utils.test.ts`
- Modify: `frontend/src/lib/utils.ts`

**Interfaces:**
- Produces: `DEFAULT_CURRENCY: "BDT"`; `CURRENCIES: CurrencyOption[]`; `currencySymbol(code: string): string`; `money(value?: number | null, currency?: string, opts?: { compact?: boolean; decimals?: boolean }): string` (signature unchanged from today).

- [ ] **Step 1: Add the test runner**

Run:
```bash
cd frontend
npm install -D vitest
```
Then set `package.json` scripts to:
```json
"test": "vitest run",
"test:watch": "vitest"
```

- [ ] **Step 2: Configure Vitest**

`frontend/vitest.config.ts`:
```ts
import { defineConfig } from "vitest/config";

export default defineConfig({
  test: {
    environment: "node",
    include: ["src/**/*.test.ts"],
  },
});
```

- [ ] **Step 3: Write the failing tests**

`frontend/src/lib/utils.test.ts`:
```ts
import { describe, expect, it } from "vitest";
import { money } from "./utils";
import { currencySymbol, DEFAULT_CURRENCY } from "./currency";

describe("currency", () => {
  it("defaults to BDT", () => {
    expect(DEFAULT_CURRENCY).toBe("BDT");
  });

  it("resolves the taka symbol case-insensitively", () => {
    expect(currencySymbol("BDT")).toBe("৳");
    expect(currencySymbol("bdt")).toBe("৳");
    expect(currencySymbol("XYZ")).toBe("XYZ ");
  });
});

describe("money", () => {
  it("formats BDT with no decimals by default", () => {
    expect(money(1234.5, "BDT")).toBe("৳1,235");
  });

  it("formats BDT with decimals when asked", () => {
    expect(money(1234.5, "BDT", { decimals: true })).toBe("৳1,234.50");
  });

  it("puts the sign before the symbol", () => {
    expect(money(-500, "BDT")).toBe("-৳500");
  });

  it("compacts large amounts", () => {
    expect(money(1_250_000, "BDT", { compact: true })).toBe("৳1.3M");
  });

  it("renders a dash for null and NaN", () => {
    expect(money(null, "BDT")).toBe("—");
    expect(money(Number.NaN, "BDT")).toBe("—");
  });

  it("falls back for unknown codes instead of throwing", () => {
    expect(money(12, "XYZ")).toBe("XYZ 12");
  });
});
```

- [ ] **Step 4: Run the tests to verify they fail**

Run: `cd frontend && npm test`
Expected: FAIL — `currency.ts` does not exist.

- [ ] **Step 5: Implement the currency catalog**

`frontend/src/lib/currency.ts`:
```ts
export interface CurrencyOption {
  code: string;
  label: string;
  symbol: string;
}

/** BDT first: it is the product default. */
export const CURRENCIES: CurrencyOption[] = [
  { code: "BDT", label: "Bangladeshi Taka", symbol: "৳" },
  { code: "USD", label: "US Dollar", symbol: "$" },
  { code: "EUR", label: "Euro", symbol: "€" },
  { code: "GBP", label: "British Pound", symbol: "£" },
  { code: "INR", label: "Indian Rupee", symbol: "₹" },
  { code: "AED", label: "UAE Dirham", symbol: "د.إ" },
  { code: "SAR", label: "Saudi Riyal", symbol: "﷼" },
  { code: "MYR", label: "Malaysian Ringgit", symbol: "RM" },
  { code: "SGD", label: "Singapore Dollar", symbol: "S$" },
  { code: "PKR", label: "Pakistani Rupee", symbol: "₨" },
  { code: "LKR", label: "Sri Lankan Rupee", symbol: "Rs" },
  { code: "NPR", label: "Nepalese Rupee", symbol: "₨" },
  { code: "CAD", label: "Canadian Dollar", symbol: "CA$" },
  { code: "AUD", label: "Australian Dollar", symbol: "A$" },
  { code: "JPY", label: "Japanese Yen", symbol: "¥" },
];

export const DEFAULT_CURRENCY = "BDT";

const symbolByCode = new Map(CURRENCIES.map((c) => [c.code, c.symbol]));

export function currencySymbol(code: string): string {
  const upper = (code || DEFAULT_CURRENCY).toUpperCase();
  return symbolByCode.get(upper) ?? `${upper} `;
}
```

- [ ] **Step 6: Implement `money` in `frontend/src/lib/utils.ts`**

Replace the `currencySymbols` map and `money` body:
```ts
import { currencySymbol, DEFAULT_CURRENCY } from "./currency";

export function money(
  value?: number | null,
  currency = DEFAULT_CURRENCY,
  opts?: { compact?: boolean; decimals?: boolean },
) {
  if (value === null || value === undefined || Number.isNaN(value)) return "—";
  const symbol = currencySymbol(currency);
  const abs = Math.abs(value);
  const sign = value < 0 ? "-" : "";
  if (opts?.compact) {
    if (abs >= 1_000_000) return `${sign}${symbol}${trim(abs / 1_000_000)}M`;
    if (abs >= 1_000) return `${sign}${symbol}${trim(abs / 1_000)}k`;
    return `${sign}${symbol}${trim(abs)}`;
  }
  const digits = opts?.decimals ? 2 : 0;
  const formatted = new Intl.NumberFormat("en-US", {
    minimumFractionDigits: digits,
    maximumFractionDigits: digits,
  }).format(abs);
  return `${sign}${symbol}${formatted}`;
}
```
Keep the existing `trim` helper. Delete the old `currencySymbols` constant.

- [ ] **Step 7: Run tests to verify they pass**

Run: `cd frontend && npm test`
Expected: PASS (all 10 tests).

- [ ] **Step 8: Commit**

```bash
git add frontend/package.json frontend/package-lock.json frontend/vitest.config.ts frontend/src/lib/currency.ts frontend/src/lib/utils.ts frontend/src/lib/utils.test.ts
git commit -m "feat(frontend): add Vitest and BDT-first currency formatting"
```

---

## Task 2: BDT default on the backend

**Files:**
- Create: `backend/src/HelixCrm.Api/Common/CurrencyCatalog.cs`
- Modify: `backend/src/HelixCrm.Api/Domain/Entities.cs` (Organization, ~line 21)
- Modify: `backend/src/HelixCrm.Api/Data/HelixDbContext.cs` (~line 66)
- Modify: `backend/src/HelixCrm.Api/Data/DbSeeder.cs` (~line 44)
- Modify: `backend/src/HelixCrm.Api/Features/Config/OrganizationController.cs`
- Create: `backend/src/HelixCrm.Api/Migrations/<timestamp>_DefaultCurrencyBdt.cs`
- Create: `backend/tests/HelixCrm.IntegrationTests/OrganizationCurrencyIntegrationTests.cs`

**Interfaces:**
- Produces: `CurrencyCatalog.Default = "BDT"`; `CurrencyCatalog.Allowed: IReadOnlySet<string>`; `CurrencyCatalog.IsSupported(string? code): bool`.
- `PUT /api/v1/organization` returns `400` for an unsupported code and keeps the stored currency otherwise.

- [ ] **Step 1: Write the failing integration test**

`backend/tests/HelixCrm.IntegrationTests/OrganizationCurrencyIntegrationTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HelixCrm.Api.Common;
using Xunit;

namespace HelixCrm.IntegrationTests;

[Collection("postgres")]
public class OrganizationCurrencyIntegrationTests(HelixApiFixture fixture)
{
    [Fact]
    public async Task Seeded_workspace_defaults_to_bdt()
    {
        if (!fixture.Enabled) return;
        var org = await fixture.GetSeededOrganizationAsync();
        Assert.Equal(CurrencyCatalog.Default, org.Currency);
    }

    [Fact]
    public async Task Admin_can_change_currency_and_unknown_is_rejected()
    {
        if (!fixture.Enabled) return;
        var org = await fixture.GetSeededOrganizationAsync();
        var client = await fixture.LoginAsAdminAsync();

        try
        {
            var ok = await client.PutAsJsonAsync("/api/v1/organization", new
            {
                name = org.Name,
                currency = "USD",
                timeZone = org.TimeZone,
                logoUrl = (string?)null,
            });
            ok.EnsureSuccessStatusCode();
            var body = await ok.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("USD", body.GetProperty("currency").GetString());

            var bad = await client.PutAsJsonAsync("/api/v1/organization", new
            {
                name = org.Name,
                currency = "XXX",
                timeZone = org.TimeZone,
                logoUrl = (string?)null,
            });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }
        finally
        {
            await client.PutAsJsonAsync("/api/v1/organization", new
            {
                name = org.Name,
                currency = CurrencyCatalog.Default,
                timeZone = org.TimeZone,
                logoUrl = (string?)null,
            });
        }
    }
}
```

- [ ] **Step 2: Run it to verify it fails**

Run:
```powershell
$env:HELIX_TEST_POSTGRES='Host=localhost;Port=5434;Database=helix_crm;Username=helix;Password=helix_dev_password'; dotnet test backend/tests/HelixCrm.IntegrationTests --filter OrganizationCurrency
```
Expected: FAIL/compile error — `CurrencyCatalog` does not exist.

- [ ] **Step 3: Add the backend currency catalog**

`backend/src/HelixCrm.Api/Common/CurrencyCatalog.cs`:
```csharp
namespace HelixCrm.Api.Common;

/// <summary>Workspace currencies. Helix uses one currency per workspace; BDT is the default.</summary>
public static class CurrencyCatalog
{
    public const string Default = "BDT";

    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "BDT", "USD", "EUR", "GBP", "INR", "AED", "SAR", "MYR", "SGD",
        "PKR", "LKR", "NPR", "CAD", "AUD", "JPY",
    };

    public static bool IsSupported(string? code) =>
        !string.IsNullOrWhiteSpace(code) && Allowed.Contains(code.Trim());
}
```
Mirror the same code list in `frontend/src/lib/currency.ts` (keep them in sync by hand).

- [ ] **Step 4: Change the defaults and validate the endpoint**

- `Domain/Entities.cs` line ~21: `public string Currency { get; set; } = CurrencyCatalog.Default;` (add `using HelixCrm.Api.Common;` if needed — `Domain` usually references `Common`; if it introduces a cycle, inline `"BDT"`).
- `Data/HelixDbContext.cs` in `b.Entity<Organization>`: add `e.Property(x => x.Currency).HasMaxLength(8).HasDefaultValue(CurrencyCatalog.Default);`
- `Data/DbSeeder.cs` line ~44: set `Currency = CurrencyCatalog.Default`.
- `Features/Config/OrganizationController.cs`, in `Update`, validate before assigning:
```csharp
var currency = request.Currency.Clean(8) is { Length: > 0 } c ? c.ToUpperInvariant() : organization.Currency;
if (!CurrencyCatalog.IsSupported(currency))
    throw new ApiException(400, "Unsupported currency.");
organization.Currency = currency;
```

- [ ] **Step 5: Add the migration**

Run:
```bash
dotnet ef migrations add DefaultCurrencyBdt --project backend/src/HelixCrm.Api --startup-project backend/src/HelixCrm.Api
```
Then edit the generated migration's `Up` to also relabel existing workspaces:
```csharp
migrationBuilder.Sql("""UPDATE "Organizations" SET "Currency" = 'BDT' WHERE "Currency" = 'USD';""");
```

- [ ] **Step 6: Run the test and full backend suites**

Run:
```powershell
dotnet build backend
$env:HELIX_TEST_POSTGRES='Host=localhost;Port=5434;Database=helix_crm;Username=helix;Password=helix_dev_password'; dotnet test backend/tests/HelixCrm.IntegrationTests
dotnet test backend/tests/HelixCrm.UnitTests
```
Expected: PASS; no regressions.

- [ ] **Step 7: Commit**

```bash
git add backend
git commit -m "feat(api): default workspace currency to BDT with validation"
```

---

## Task 3: Navigation config, module hook, filtering tests

**Files:**
- Create: `frontend/src/lib/navigation.ts`
- Create: `frontend/src/lib/navigation.test.ts`
- Modify: `frontend/src/lib/types.ts`
- Modify: `frontend/src/lib/api.ts`

**Interfaces:**
- Produces: `ModuleKey`; `NavItem { href; label; icon: LucideIcon; moduleKey?; roles?: Role[]; guideKey: string; description: string }`; `NavSection { label; items: NavItem[]; defaultOpen?: boolean }`; `NAV_SECTIONS: NavSection[]`; `SETTINGS_ITEM: NavItem`; `QUICK_CREATE: { href; label; icon: LucideIcon; moduleKey?: ModuleKey }[]`; `filterNav(sections: NavSection[], opts: { role: Role; enabled: Record<string, boolean> }): NavSection[]`; `navItemForPath(pathname: string): NavItem | undefined`.
- Produces: `useModules(): { data?: ModulesResponse; ... }`.
- Consumes: `Role` from `lib/types`.

- [ ] **Step 1: Add the module types and hook**

In `frontend/src/lib/types.ts`:
```ts
export interface ModuleState {
  key: string;
  label: string;
  defaultLabel: string;
  category: string;
  description: string;
  isCore: boolean;
  isEnabled: boolean;
  dependencies: string[];
}

export interface ModulesResponse {
  modules: ModuleState[];
  presets: string[];
}
```
In `frontend/src/lib/api.ts`:
```ts
export function useModules() {
  return useResource<ModulesResponse>("/modules");
}
```

- [ ] **Step 2: Write the failing tests**

`frontend/src/lib/navigation.test.ts`:
```ts
import { Building2, LifeBuoy } from "lucide-react";
import { describe, expect, it } from "vitest";
import {
  filterNav,
  navItemForPath,
  NAV_SECTIONS,
  SETTINGS_ITEM,
  type NavSection,
} from "./navigation";

const sample: NavSection[] = [
  {
    label: "Workspace",
    items: [
      { href: "/accounts", label: "Accounts", icon: Building2, moduleKey: "accounts", guideKey: "accounts", description: "" },
      { href: "/tickets", label: "Tickets", icon: LifeBuoy, moduleKey: "tickets", guideKey: "tickets", description: "" },
    ],
  },
];

describe("filterNav", () => {
  it("hides disabled modules", () => {
    const result = filterNav(sample, { role: "Rep", enabled: { accounts: true, tickets: false } });
    expect(result.flatMap((s) => s.items.map((i) => i.href))).toEqual(["/accounts"]);
  });

  it("keeps core items when no module map is loaded", () => {
    const result = filterNav(sample, { role: "Rep", enabled: {} });
    expect(result.flatMap((s) => s.items.map((i) => i.href))).toEqual(["/accounts", "/tickets"]);
  });

  it("drops sections that become empty", () => {
    const result = filterNav(sample, { role: "Rep", enabled: { accounts: false, tickets: false } });
    expect(result).toEqual([]);
  });

  it("hides role-restricted items from other roles", () => {
    const restricted: NavSection[] = [{ label: "X", items: [{ href: "/admin", label: "Admin", icon: Building2, roles: ["Admin"], guideKey: "x", description: "" }] }];
    expect(filterNav(restricted, { role: "Rep", enabled: {} })).toEqual([]);
    expect(filterNav(restricted, { role: "Admin", enabled: {} })).toHaveLength(1);
  });
});

describe("navItemForPath", () => {
  it("matches nested routes", () => {
    expect(navItemForPath("/accounts/123")?.href).toBe("/accounts");
  });
});

describe("NAV_SECTIONS coverage", () => {
  it("keeps every nav item reachable and settings present", () => {
    const hrefs = NAV_SECTIONS.flatMap((s) => s.items.map((i) => i.href));
    expect(hrefs).toContain("/dashboard");
    expect(SETTINGS_ITEM.href).toBe("/settings");
    expect(new Set(hrefs).size).toBe(hrefs.length);
  });
});
```

- [ ] **Step 3: Run tests to verify they fail**

Run: `cd frontend && npm test`
Expected: FAIL — `navigation.ts` does not exist.

- [ ] **Step 4: Implement `frontend/src/lib/navigation.ts`**

Import the current icons and describe the same sections as `sidebar.tsx` (Workspace / Customer success / Insights), plus `moduleKey`, `guideKey`, `description` and a separate `SETTINGS_ITEM` and `QUICK_CREATE`. Exact contents:

```ts
import {
  Activity, BarChart3, Building2, CalendarDays, CircleDollarSign, Contact,
  FileText, LayoutDashboard, LifeBuoy, Package, Receipt, Sparkles, Settings,
  type LucideIcon,
} from "lucide-react";
import type { Role } from "./types";

export type ModuleKey = "accounts" | "contacts" | "leads" | "deals" | "activities" | "calendar" | "tickets" | "quotes" | "invoices" | "products" | "reports";

export interface NavItem {
  href: string;
  label: string;
  icon: LucideIcon;
  moduleKey?: ModuleKey;
  roles?: Role[];
  guideKey: string;
  description: string;
}

export interface NavSection {
  label: string;
  items: NavItem[];
  defaultOpen?: boolean;
}

export const NAV_SECTIONS: NavSection[] = [
  { label: "Workspace", defaultOpen: true, items: [
    { href: "/dashboard", label: "Dashboard", icon: LayoutDashboard, guideKey: "dashboard", description: "Your daily command centre" },
    { href: "/accounts", label: "Accounts", icon: Building2, moduleKey: "accounts", guideKey: "accounts", description: "Companies and clients" },
    { href: "/contacts", label: "Contacts", icon: Contact, moduleKey: "contacts", guideKey: "contacts", description: "People you work with" },
    { href: "/leads", label: "Leads", icon: Sparkles, moduleKey: "leads", guideKey: "leads", description: "Unqualified opportunities" },
    { href: "/deals", label: "Deals", icon: CircleDollarSign, moduleKey: "deals", guideKey: "deals", description: "Pipeline and revenue" },
    { href: "/activities", label: "Activities", icon: Activity, moduleKey: "activities", guideKey: "activities", description: "Tasks, calls and notes" },
    { href: "/calendar", label: "Calendar", icon: CalendarDays, moduleKey: "calendar", guideKey: "calendar", description: "Your schedule" },
  ] },
  { label: "Customer success", defaultOpen: true, items: [
    { href: "/tickets", label: "Tickets", icon: LifeBuoy, moduleKey: "tickets", guideKey: "tickets", description: "Support inbox" },
    { href: "/quotes", label: "Quotes", icon: FileText, moduleKey: "quotes", guideKey: "quotes", description: "Proposals and pricing" },
    { href: "/invoices", label: "Invoices", icon: Receipt, moduleKey: "invoices", guideKey: "invoices", description: "Billing and payments" },
    { href: "/products", label: "Products", icon: Package, moduleKey: "products", guideKey: "products", description: "Catalog and pricing" },
  ] },
  { label: "Insights", defaultOpen: true, items: [
    { href: "/reports", label: "Reports", icon: BarChart3, moduleKey: "reports", guideKey: "reports", description: "Performance analytics" },
  ] },
];

export const SETTINGS_ITEM: NavItem = {
  href: "/settings", label: "Settings", icon: Settings, guideKey: "settings",
  description: "Profile, team and workspace",
};

export const QUICK_CREATE: { href: string; label: string; icon: LucideIcon; moduleKey?: ModuleKey }[] = [
  { href: "/accounts", label: "Account", icon: Building2, moduleKey: "accounts" },
  { href: "/contacts", label: "Contact", icon: Contact, moduleKey: "contacts" },
  { href: "/leads", label: "Lead", icon: Sparkles, moduleKey: "leads" },
  { href: "/deals", label: "Deal", icon: CircleDollarSign, moduleKey: "deals" },
  { href: "/tickets", label: "Ticket", icon: LifeBuoy, moduleKey: "tickets" },
  { href: "/quotes", label: "Quote", icon: FileText, moduleKey: "quotes" },
];

export function navItemForPath(pathname: string): NavItem | undefined {
  const all = [...NAV_SECTIONS.flatMap((s) => s.items), SETTINGS_ITEM];
  return all.find((item) => pathname === item.href || pathname.startsWith(`${item.href}/`));
}

export function filterNav(
  sections: NavSection[],
  opts: { role: Role; enabled: Record<string, boolean> },
): NavSection[] {
  return sections
    .map((section) => ({
      ...section,
      items: section.items.filter((item) => {
        if (item.roles && !item.roles.includes(opts.role)) return false;
        if (item.moduleKey && opts.enabled[item.moduleKey] === false) return false;
        return true;
      }),
    }))
    .filter((section) => section.items.length > 0);
}
```
Note: only treat a module as hidden when the map explicitly says `false`; an empty/loading map shows everything (still gated by the API).

- [ ] **Step 5: Run tests to verify they pass**

Run: `cd frontend && npm test`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add frontend/src/lib/navigation.ts frontend/src/lib/navigation.test.ts frontend/src/lib/types.ts frontend/src/lib/api.ts
git commit -m "feat(frontend): single navigation source with module/role filtering"
```

---

## Task 4: Design tokens v2 + accent picker

**Files:**
- Modify: `frontend/src/app/globals.css`
- Modify: `frontend/src/app/layout.tsx`
- Modify: `frontend/src/components/providers.tsx`
- Create: `frontend/src/lib/accents.ts`
- Create: `frontend/src/lib/accents.test.ts`
- Modify: `frontend/src/components/settings/workspace-settings.tsx` (AppearanceSettings)

**Interfaces:**
- Produces: `ACCENTS: { id; label; brand: string }[]`; `DEFAULT_ACCENT: "violet"`; `useTheme()` gains `accent: string` and `setAccent(accent: string): void`.
- Produces CSS: `<html data-accent="violet">`; blocks `:root[data-accent="…"]` and `.dark[data-accent="…"]` set `--brand`, `--brand-hover`, `--brand-soft`, `--brand-foreground`, `--ring`.

Before coding, read `frontend/node_modules/next/dist/docs/01-app/01-getting-started/11-css.md`.

- [ ] **Step 1: Write the failing test**

`frontend/src/lib/accents.test.ts`:
```ts
import { describe, expect, it } from "vitest";
import { ACCENTS, DEFAULT_ACCENT } from "./accents";

describe("accents", () => {
  it("has a default that exists", () => {
    expect(ACCENTS.some((a) => a.id === DEFAULT_ACCENT)).toBe(true);
  });

  it("has unique ids and valid hex colours", () => {
    const ids = ACCENTS.map((a) => a.id);
    expect(new Set(ids).size).toBe(ids.length);
    for (const a of ACCENTS) expect(a.brand).toMatch(/^#[0-9a-f]{6}$/i);
  });

  it("offers at least six accents", () => {
    expect(ACCENTS.length).toBeGreaterThanOrEqual(6);
  });
});
```

- [ ] **Step 2: Run it to verify it fails**

Run: `cd frontend && npm test`
Expected: FAIL — `accents.ts` does not exist.

- [ ] **Step 3: Implement the accent catalog**

`frontend/src/lib/accents.ts`:
```ts
export interface Accent {
  id: string;
  label: string;
  brand: string;
}

export const DEFAULT_ACCENT = "violet";

export const ACCENTS: Accent[] = [
  { id: "violet", label: "Helix Violet", brand: "#5b5bd6" },
  { id: "ocean", label: "Ocean", brand: "#0b7ec4" },
  { id: "emerald", label: "Emerald", brand: "#0f9f6e" },
  { id: "amber", label: "Amber", brand: "#b45309" },
  { id: "rose", label: "Rose", brand: "#be123c" },
  { id: "slate", label: "Graphite", brand: "#475569" },
];
```

- [ ] **Step 4: Extend `globals.css` with tokens and accent blocks**

Keep every current token. Add, after the `.dark` block, one block per accent (light then dark) overriding only brand tokens, e.g.:
```css
:root[data-accent="ocean"] {
  --brand: #0b7ec4; --brand-hover: #0a6ea9; --brand-soft: #e7f3fb; --brand-foreground: #ffffff; --ring: #0b7ec4;
}
.dark[data-accent="ocean"] {
  --brand: #56b6f0; --brand-hover: #7cc6f5; --brand-soft: #0e1e2a; --brand-foreground: #08131c; --ring: #56b6f0;
}
```
Repeat for `emerald`, `amber`, `rose`, `slate`, using the matching `--success`/`--warning`/`--danger` hues already in the file as the light/dark source. Also add a type scale to `@theme inline` (`--text-2xs: 0.6875rem; --text-xs: 0.75rem; --text-sm: 0.8125rem; --text-base: 0.875rem; --text-lg: 1rem; --text-xl: 1.3125rem`) and motion tokens (`--motion-fast: 120ms; --motion-base: 200ms; --motion-slow: 320ms; --ease-standard: cubic-bezier(0.22,1,0.36,1)`), then redefine `.animate-in-up`/`.animate-in-fade`/`.animate-slide-right` in terms of them.

- [ ] **Step 5: Apply the accent pre-hydration and in the theme provider**

In `frontend/src/app/layout.tsx`, extend the inline script (before paint) to read `localStorage["helix-accent"]` and set `document.documentElement.dataset.accent` (fallback to `"violet"`).
In `frontend/src/components/providers.tsx`:
```ts
const [accent, setAccentState] = useState("violet");
useEffect(() => {
  setAccentState(document.documentElement.dataset.accent ?? "violet");
}, []);
const setAccent = useCallback((next: string) => {
  setAccentState(next);
  document.documentElement.dataset.accent = next;
  localStorage.setItem("helix-accent", next);
}, []);
```
Add `accent`, `setAccent` to the context value.

- [ ] **Step 6: Add the accent picker to `AppearanceSettings`**

In `frontend/src/components/settings/workspace-settings.tsx`, inside `AppearanceSettings`, render a row of swatch buttons from `ACCENTS`, marking the active one, calling `setAccent(accent.id)` on click, and show the accent label. Each swatch: `aria-label={accent.label}` and `style={{ background: accent.brand }}`.

- [ ] **Step 7: Run tests and the production build**

Run: `cd frontend && npm test && npm run build`
Expected: PASS and a clean build.

- [ ] **Step 8: Manual QA**

In the browser: switch each accent in light and dark; confirm brand buttons, sidebar active state and focus rings change, body text stays legible, and a hard refresh keeps the chosen accent without a flash. Record results in the commit message.

- [ ] **Step 9: Commit**

```bash
git add frontend/src/app/globals.css frontend/src/app/layout.tsx frontend/src/components/providers.tsx frontend/src/lib/accents.ts frontend/src/lib/accents.test.ts frontend/src/components/settings/workspace-settings.tsx
git commit -m "feat(frontend): design tokens v2 with runtime accent picker"
```

---

## Task 5: MoneyProvider, chart defaults, `$` fixes

**Files:**
- Create: `frontend/src/lib/money.tsx`
- Modify: `frontend/src/app/(app)/layout.tsx`
- Modify: `frontend/src/components/shared/charts.tsx`
- Modify: `frontend/src/components/shared/record-sections.tsx`
- Modify: `frontend/src/app/login/page.tsx`

**Interfaces:**
- Produces: `MoneyProvider({ children })`; `useMoney(): { currency: string; format: (value?: number | null, opts?: { compact?: boolean; decimals?: boolean }) => string }`.
- Consumes: `useMe()`.

- [ ] **Step 1: Implement `MoneyProvider`**

`frontend/src/lib/money.tsx`:
```tsx
"use client";
import { createContext, useContext, useMemo } from "react";
import { useMe } from "@/lib/api";
import { money } from "@/lib/utils";
import { DEFAULT_CURRENCY } from "@/lib/currency";

interface MoneyContextValue {
  currency: string;
  format: (value?: number | null, opts?: { compact?: boolean; decimals?: boolean }) => string;
}

const MoneyContext = createContext<MoneyContextValue>({
  currency: DEFAULT_CURRENCY,
  format: (value, opts) => money(value, DEFAULT_CURRENCY, opts),
});

export function useMoney() {
  return useContext(MoneyContext);
}

export function MoneyProvider({ children }: { children: React.ReactNode }) {
  const { data: me } = useMe();
  const currency = me?.organization.currency ?? DEFAULT_CURRENCY;
  const value = useMemo<MoneyContextValue>(
    () => ({ currency, format: (v, opts) => money(v, currency, opts) }),
    [currency],
  );
  return <MoneyContext.Provider value={value}>{children}</MoneyContext.Provider>;
}
```

- [ ] **Step 2: Mount it in the authenticated layout**

`frontend/src/app/(app)/layout.tsx`: wrap `AppShell` in `MoneyProvider` inside `WorkspaceProvider`:
```tsx
<WorkspaceProvider><MoneyProvider><AppShell>{children}</AppShell></MoneyProvider></WorkspaceProvider>
```

- [ ] **Step 3: Default chart currency from the provider**

In `frontend/src/components/shared/charts.tsx`, for `AreaChart`, `BarChart` and `StageBars` (the three that call `money`), change the prop to optional and resolve it inside the component:
```tsx
export function AreaChart({ data, currency, ... }) {
  const { currency: workspaceCurrency } = useMoney();
  const activeCurrency = currency ?? workspaceCurrency;
  // replace `money(x, currency)` with `money(x, activeCurrency)`
}
```
Do the same in `BarChart` and `StageBars`, and remove the `currency = "USD"` defaults.

- [ ] **Step 4: Fix the hard-coded `$` in custom fields**

In `frontend/src/components/shared/record-sections.tsx`, `CustomValue`:
```tsx
import { useMoney } from "@/lib/money";
// inside CustomValue:
const { format } = useMoney();
if (field.fieldType === "currency") {
  const numeric = Number(value);
  return <>{Number.isNaN(numeric) ? value : format(numeric, { decimals: true })}</>;
}
```

- [ ] **Step 5: Fix the login hero value**

In `frontend/src/app/login/page.tsx` line ~96, change `{ value: "$2.1M", label: "Open pipeline" }` to `{ value: "৳2.1M", label: "Open pipeline" }`.

- [ ] **Step 6: Verify**

Run: `cd frontend && npm test && npm run build`
Expected: PASS. Manually open dashboard/reports and confirm chart axes/labels still render.

- [ ] **Step 7: Commit**

```bash
git add frontend/src/lib/money.tsx frontend/src/app/(app)/layout.tsx frontend/src/components/shared/charts.tsx frontend/src/components/shared/record-sections.tsx frontend/src/app/login/page.tsx
git commit -m "feat(frontend): central MoneyProvider and BDT chart formatting"
```

---

## Task 6: Guidance registry, tooltips, page intro

**Files:**
- Create: `frontend/src/lib/guides.ts`
- Create: `frontend/src/lib/guides.test.ts`
- Create: `frontend/src/components/ui/info-tip.tsx`
- Create: `frontend/src/components/ui/page-intro.tsx`
- Create: `frontend/src/components/shell/guide-drawer.tsx`
- Modify: `frontend/src/components/ui/layout.tsx`
- Modify: `frontend/src/components/providers.tsx`

**Interfaces:**
- Produces: `GuideEntry { key; title; what; how; actions: { label; description? }[]; shortcuts?: { keys: string; label: string }[]; related?: string[] }`; `GUIDES: Record<string, GuideEntry>`; `guideForPath(pathname: string): GuideEntry | undefined`; `InfoTip({ label, children })`; `PageIntro({ guide })`; `GuideButton({ guide })`.
- Consumes: `navItemForPath` (Task 3), `GUIDES` keys must match `guideKey` in `navigation.ts` and `SETTINGS_ITEM.guideKey`.

- [ ] **Step 1: Write the failing coverage test**

`frontend/src/lib/guides.test.ts`:
```ts
import { describe, expect, it } from "vitest";
import { GUIDES, guideForPath } from "./guides";
import { NAV_SECTIONS, SETTINGS_ITEM } from "./navigation";

describe("guides", () => {
  it("covers every nav item and settings", () => {
    const keys = [...NAV_SECTIONS.flatMap((s) => s.items.map((i) => i.guideKey)), SETTINGS_ITEM.guideKey];
    for (const key of keys) expect(GUIDES[key]).toBeDefined();
  });

  it("gives each guide a what and a how", () => {
    for (const guide of Object.values(GUIDES)) {
      expect(guide.what.length).toBeGreaterThan(10);
      expect(guide.how.length).toBeGreaterThan(10);
      expect(guide.actions.length).toBeGreaterThan(0);
    }
  });

  it("resolves guides for nested paths and returns undefined otherwise", () => {
    expect(guideForPath("/accounts/123")?.key).toBe("accounts");
    expect(guideForPath("/nope")).toBeUndefined();
  });
});
```

- [ ] **Step 2: Run it to verify it fails**

Run: `cd frontend && npm test`
Expected: FAIL — `guides.ts` does not exist.

- [ ] **Step 3: Implement `frontend/src/lib/guides.ts`**

```ts
import { navItemForPath } from "./navigation";

export interface GuideAction { label: string; description?: string }
export interface GuideShortcut { keys: string; label: string }
export interface GuideEntry {
  key: string; title: string; what: string; how: string;
  actions: GuideAction[]; shortcuts?: GuideShortcut[]; related?: string[];
}

export const GUIDES: Record<string, GuideEntry> = { /* one entry per guideKey */ };

export function guideForPath(pathname: string): GuideEntry | undefined {
  const item = navItemForPath(pathname);
  return item ? GUIDES[item.guideKey] : undefined;
}
```
Fill `GUIDES` with one entry for each of: `dashboard`, `accounts`, `contacts`, `leads`, `deals`, `activities`, `calendar`, `tickets`, `quotes`, `invoices`, `products`, `reports`, `settings`. Each `what` explains the module in one sentence; each `how` describes the main workflow; `actions` list 2–4 concrete steps; add shortcuts for `dashboard` (⌘K, ⌘,) and `deals`.

- [ ] **Step 4: Implement `InfoTip`**

`frontend/src/components/ui/info-tip.tsx`: a Radix tooltip wrapper `InfoTip({ label, children })` rendering an `Info` icon button (`aria-label={label}`) as the trigger, with `<TooltipPortal>`. Export nothing else. Radix tooltip is already a dependency.

- [ ] **Step 5: Add `TooltipProvider` globally**

In `frontend/src/components/providers.tsx`, wrap the app children in `<TooltipProvider delayDuration={200}>` (import from `@radix-ui/react-tooltip`).

- [ ] **Step 6: Implement `PageIntro` and `GuideButton`/`GuideDrawer`**

- `page-intro.tsx`: `PageIntro({ guide })` renders a dismissible panel ("New here?" + `guide.what` + a "How to use it" button that opens the drawer) and persists dismissal in `localStorage["helix-intro-" + guide.key]`.
- `guide-drawer.tsx`: `GuideButton({ guide })` is an outline button with a `CircleHelp` icon and `aria-label={`How to use ${guide.title}`}`; `GuideDrawer({ guide, open, onOpenChange })` is a right-side Radix Dialog listing `what`, `how`, `actions` and `shortcuts`. `PageIntro` and `GuideButton` open the same drawer via local state lifted into `PageHeader`.

- [ ] **Step 7: Integrate into `PageHeader`**

In `frontend/src/components/ui/layout.tsx`, `PageHeader` calls `usePathname()`, `guideForPath(pathname)`, and renders `GuideButton` next to the title (in the actions row) and `PageIntro` under the subtitle. When `guideForPath` returns `undefined`, render nothing extra (no crash). This gives every page guidance without editing each page.

- [ ] **Step 8: Run tests and build**

Run: `cd frontend && npm test && npm run build`
Expected: PASS.

- [ ] **Step 9: Manual QA**

Keyboard-only: Tab to the guide button, open the drawer, confirm focus moves into it, Escape closes and focus returns. Confirm a page with no guide (e.g. a 404) does not throw.

- [ ] **Step 10: Commit**

```bash
git add frontend/src/lib/guides.ts frontend/src/lib/guides.test.ts frontend/src/components/ui/info-tip.tsx frontend/src/components/ui/page-intro.tsx frontend/src/components/ui/layout.tsx frontend/src/components/shell/guide-drawer.tsx frontend/src/components/providers.tsx
git commit -m "feat(frontend): in-app guidance registry, tooltips and page intros"
```

---

## Task 7: Rebuild the sidebar, topbar and palette on the nav config

**Files:**
- Modify: `frontend/src/components/shell/sidebar.tsx`
- Modify: `frontend/src/components/shell/topbar.tsx`
- Modify: `frontend/src/components/shell/command-palette.tsx`
- Modify: `frontend/src/components/shell/app-shell.tsx`

**Interfaces:**
- Consumes: `NAV_SECTIONS`, `SETTINGS_ITEM`, `QUICK_CREATE`, `filterNav`, `navItemForPath` (Task 3); `useModules` (Task 3); `useWorkspace().users`.

- [ ] **Step 1: Sidebar consumes the config**

Replace the local `nav` array. Build `enabled` from `useModules()` (`Object.fromEntries((data?.modules ?? []).map((m) => [m.key, m.isEnabled]))`), filter with `filterNav(NAV_SECTIONS, { role: me.user.role, enabled })`. Add: a section collapse toggle per section (persist in `localStorage["helix-nav-collapsed"]`), an inline filter input at the top of the nav, `aria-current="page"` on the active link, and the teammate row rendering `{users.length} teammate{users.length === 1 ? "" : "s"}` from `useWorkspace().users`. Use `navItemForPath(pathname)` for active state.

- [ ] **Step 2: Topbar consumes the config**

Delete the `titles` map and the hard-coded Create items. Use `navItemForPath(pathname)?.label ?? "Workspace"` for the breadcrumb, and render the Create dropdown from `QUICK_CREATE` filtered by enabled modules and role.

- [ ] **Step 3: Command palette consumes the config**

Delete `quickLinks`. Build the "Go to" rows from `[...NAV_SECTIONS.flatMap((s) => s.items), SETTINGS_ITEM]`, filtered like the sidebar, so Products/Reports and Settings all appear. Keep the search-results behaviour unchanged.

- [ ] **Step 4: AppShell wires the shortcuts dialog trigger**

Add `?` (when not typing) to open `ShortcutsDialog` (Task 8) alongside the existing ⌘K / ⌘, handlers. If Task 8 is not yet done, leave a `TODO` comment referencing it — do not inline a second dialog.

- [ ] **Step 5: Verify**

Run: `cd frontend && npm test && npm run lint && npm run build`
Expected: PASS. Manually: collapse/expand sections, filter the nav, open the palette (Products + Reports present), open the mobile drawer, toggle a module off in Settings → confirm the nav item disappears after refresh.

- [ ] **Step 6: Commit**

```bash
git add frontend/src/components/shell
git commit -m "feat(frontend): rebuild sidebar, topbar and palette on one nav source"
```

---

## Task 8: Onboarding checklist and shortcuts cheat-sheet

**Files:**
- Create: `frontend/src/components/shared/onboarding-checklist.tsx`
- Create: `frontend/src/components/shell/shortcuts-dialog.tsx`
- Modify: `frontend/src/app/(app)/dashboard/page.tsx`
- Modify: `frontend/src/components/shell/app-shell.tsx`
- Modify: `frontend/src/components/shell/command-palette.tsx`

**Interfaces:**
- Consumes: `useWorkspace`, `useAccounts`/`useDeals`/`useTickets` (for step completion), `Dialog` from `ui/dialog`.

- [ ] **Step 1: Build the checklist**

`onboarding-checklist.tsx` renders a `Card` with steps: add an account, add a contact, create a deal, configure a mailbox, invite a teammate. Each step links to the relevant route; completion is derived from existing list hooks (`accounts.total > 0`, etc.), and the whole card hides when all steps are done or when dismissed (`localStorage["helix-onboarding-dismissed"]`).

- [ ] **Step 2: Mount it on the dashboard**

In `frontend/src/app/(app)/dashboard/page.tsx`, render `<OnboardingChecklist />` at the top of the content.

- [ ] **Step 3: Build the shortcuts dialog**

`shortcuts-dialog.tsx`: a `Dialog` listing ⌘K (search), ⌘, (settings), `/` (search), `?` (shortcuts), `Esc` (close). Export `ShortcutsDialog({ open, onOpenChange })`.

- [ ] **Step 4: Wire the `?` shortcut**

In `app-shell.tsx`, add `shortcutsOpen` state; open on `?` when not typing; render `<ShortcutsDialog ... />`. Add a "Keyboard shortcuts" hint to the palette footer that opens it.

- [ ] **Step 5: Verify and commit**

Run: `cd frontend && npm run lint && npm run build`
Expected: PASS.
```bash
git add frontend/src/components/shared/onboarding-checklist.tsx frontend/src/components/shell/shortcuts-dialog.tsx frontend/src/components/shell/app-shell.tsx frontend/src/components/shell/command-palette.tsx frontend/src/app/(app)/dashboard/page.tsx
git commit -m "feat(frontend): first-run checklist and keyboard shortcuts sheet"
```

---

## Task 9: Route-level loading, error and not-found

**Files:**
- Create: `frontend/src/components/shell/shell-skeletons.tsx`
- Create: `frontend/src/app/(app)/loading.tsx`
- Create: `frontend/src/app/(app)/error.tsx`
- Create: `frontend/src/app/(app)/not-found.tsx`
- Modify: `frontend/src/components/shell/workspace-provider.tsx` (reuse the extracted skeleton)

Before coding, read `frontend/node_modules/next/dist/docs/01-app/01-getting-started/10-error-handling.md`.

- [ ] **Step 1: Extract the shell skeleton**

Move the loading JSX from `workspace-provider.tsx` into `shell-skeletons.tsx` as `ShellSkeleton()`, and import it in both places.

- [ ] **Step 2: Add the boundaries**

- `(app)/loading.tsx`: return `<ShellSkeleton />`.
- `(app)/error.tsx`: `"use client"` component receiving `{ error, reset }`; render a centred card with the message and a Reset button calling `reset()`.
- `(app)/not-found.tsx`: a centred card with a link back to `/dashboard`.

Token-only styling (no hard-coded colours).

- [ ] **Step 3: Verify and commit**

Run: `cd frontend && npm run build`
Expected: PASS.
```bash
git add frontend/src/components/shell/shell-skeletons.tsx frontend/src/components/shell/workspace-provider.tsx "frontend/src/app/(app)/loading.tsx" "frontend/src/app/(app)/error.tsx" "frontend/src/app/(app)/not-found.tsx"
git commit -m "feat(frontend): route-level loading, error and not-found boundaries"
```

---

## Task 10: Full verification and Docker QA

**Files:** none (verification only).

- [ ] **Step 1: Run all frontend checks**

Run: `cd frontend && npm test && npm run lint && npm run build`
Expected: tests pass, lint clean, build clean.

- [ ] **Step 2: Run all backend checks**

Run:
```powershell
dotnet build backend
dotnet test backend/tests/HelixCrm.UnitTests
$env:HELIX_TEST_POSTGRES='Host=localhost;Port=5434;Database=helix_crm;Username=helix;Password=helix_dev_password'; dotnet test backend/tests/HelixCrm.IntegrationTests
```
Expected: all green (104 unit + integration).

- [ ] **Step 3: Rebuild and run the stack**

Run:
```bash
docker compose up -d --build
```
Then sign in as `avery@helixcrm.dev` / `Admin@123`.

- [ ] **Step 4: Manual QA checklist**

- Default currency shows **BDT (`৳`)** on dashboard, deals, invoices, reports and charts.
- Change Workspace currency → values relabel consistently.
- Switch theme (light/dark) and each accent; text stays legible; no first-paint flash.
- Sidebar: collapse/expand, filter, mobile drawer, teammate count matches the team.
- Palette: ⌘K shows Products + Reports + Settings; `/` opens it; `?` opens shortcuts.
- Guidance: every nav page shows a guide button; dashboard shows the checklist; a bad URL shows the not-found page.
- Accessibility: tab through the shell; focus rings visible; tooltip/drawer reachable and labelled.

- [ ] **Step 5: Commit any fixes**

```bash
git add -A
git commit -m "chore(frontend): Phase 1 verification fixes"
```

---

## Self-review notes

- **Spec coverage:** design tokens (Task 4), one nav source (Tasks 3, 7), guidance (Tasks 6, 8), currency BDT (Tasks 1, 2, 5), route boundaries (Task 9), tests (Tasks 1, 3, 4, 6; backend 2). Client 360 and module rollout are **Phase 2**, which gets its own plan.
- **Process:** each task ends with an independently testable deliverable and a commit; TDD order is explicit where a test exists.
