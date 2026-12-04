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
