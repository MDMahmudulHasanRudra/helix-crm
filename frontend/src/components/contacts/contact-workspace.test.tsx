// @vitest-environment jsdom

import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import { TooltipProvider } from "@radix-ui/react-tooltip";
import { ContactWorkspace } from "./contact-workspace";
import type { ContactDetail } from "@/lib/types";

const state = vi.hoisted(() => ({
  enabled: {} as Record<string, boolean>,
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn(), replace: vi.fn(), back: vi.fn() }),
}));

vi.mock("@/lib/hooks/use-enabled-modules", () => ({
  useEnabledModules: () => ({
    enabled: state.enabled,
    can: (key: string) => state.enabled[key] !== false,
    isLoading: false,
    error: null,
  }),
}));

vi.mock("@/components/contacts/contact-dialog", () => ({ ContactDialog: () => null }));
vi.mock("@/components/shared/activity-dialog", () => ({ ActivityDialog: () => null }));
vi.mock("@/components/tickets/ticket-dialog", () => ({ TicketDialog: () => null }));
vi.mock("@/components/shared/confirm-dialog", () => ({ ConfirmDialog: () => null }));

const contact: ContactDetail = {
  id: "contact-1",
  firstName: "Talia",
  lastName: "Cohen",
  fullName: "Talia Cohen",
  email: "talia@acme.test",
  accountId: "account-1",
  accountName: "Acme Industries",
  isPrimary: true,
  tags: [],
  createdAt: "2026-01-01T00:00:00Z",
  updatedAt: "2026-01-02T00:00:00Z",
  deals: [],
  activities: [],
  tickets: [],
  customFields: [],
  audit: [],
  emails: [],
  attachments: [],
  kpis: { openDeals: 0, openPipeline: 0, openTickets: 0 },
};

function tabNames() {
  return screen.getAllByRole("tab").map((tab) =>
    (tab.textContent ?? "").replace(/\s*\d+$/, "").replace(/\s+/g, " ").trim(),
  );
}

function renderWorkspace() {
  render(
    <TooltipProvider>
      <ContactWorkspace contact={contact} onRefresh={() => {}} />
    </TooltipProvider>,
  );
}

beforeEach(() => {
  state.enabled = {};
});

afterEach(() => {
  cleanup();
});

describe("ContactWorkspace module gate", () => {
  it("shows every record tab while the modules are enabled", () => {
    renderWorkspace();

    expect(tabNames()).toEqual([
      "Overview",
      "Deals",
      "Tickets",
      "Activity & Comms",
      "Files",
      "Notes",
    ]);
  });

  it("hides module tabs but keeps Overview and Files when modules are off", () => {
    state.enabled = { deals: false, tickets: false, activities: false };
    renderWorkspace();

    expect(tabNames()).toEqual(["Overview", "Files"]);
    expect(screen.getByRole("tabpanel")).toBeTruthy();
  });

  it("hides the quick action that belongs to a disabled module", () => {
    state.enabled = { deals: false, tickets: false, activities: false };
    renderWorkspace();

    expect(screen.queryByRole("button", { name: "New ticket" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Create deal" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Log activity" })).toBeNull();
    // Actions that describe the record rather than a module stay available.
    expect(screen.getByRole("button", { name: "Email" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Open account" })).toBeTruthy();
  });
});
