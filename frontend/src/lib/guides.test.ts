import { describe, expect, it } from "vitest";
import { GUIDES, guideForPath } from "./guides";
import { NAV_SECTIONS, SETTINGS_ITEM } from "./navigation";

describe("guides", () => {
  it("covers every nav item and settings", () => {
    const keys = [...NAV_SECTIONS.flatMap((s) => s.items.map((i) => i.guideKey)), SETTINGS_ITEM.guideKey];
    for (const key of keys) expect(GUIDES[key]).toBeDefined();
  });

  it("keys every guide by its own key", () => {
    for (const [key, guide] of Object.entries(GUIDES)) expect(guide.key).toBe(key);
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

  it("teaches the client workspace on the accounts guide", () => {
    const guide = GUIDES.accounts;
    expect(guide.how.toLowerCase()).toContain("tab");
    expect(guide.actions.map((action) => action.label).join(" ").toLowerCase()).toContain("quick action");
  });

  it("teaches the contact 360 workspace", () => {
    const guide = GUIDES.contacts;
    expect(guide.what.toLowerCase()).toContain("360");
    expect(guide.how.toLowerCase()).toContain("tab");
    expect(guide.actions.map((action) => action.label).join(" ").toLowerCase()).toContain("quick action");
  });

  it("resolves a guide for every navigation route and its children", () => {
    for (const item of [...NAV_SECTIONS.flatMap((section) => section.items), SETTINGS_ITEM]) {
      expect(guideForPath(item.href)?.key).toBe(item.guideKey);
      expect(guideForPath(`${item.href}/123`)?.key).toBe(item.guideKey);
    }
  });

  it("documents every workspace tab in the record guides", () => {
    const tabs: Record<string, string[]> = {
      accounts: ["overview", "deals", "quotes", "invoices", "tickets", "activity", "files", "notes", "people"],
      contacts: ["overview", "deals", "tickets", "activity", "files", "notes"],
    };

    for (const [key, expected] of Object.entries(tabs)) {
      const guide = GUIDES[key];
      const text = [
        guide.what,
        guide.how,
        ...guide.actions.flatMap((action) => [action.label, action.description ?? ""]),
      ]
        .join(" ")
        .toLowerCase();

      for (const tab of expected) expect(text).toContain(tab);
    }
  });
});
