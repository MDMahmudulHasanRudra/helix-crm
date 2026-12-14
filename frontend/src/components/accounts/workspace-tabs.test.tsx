// @vitest-environment jsdom

import { afterEach, describe, expect, it } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import { WorkspaceTabs, type WorkspaceTabsActions } from "./workspace-tabs";
import type { AccountDetail } from "@/lib/types";

const account: AccountDetail = {
  id: "account-1",
  name: "Acme Industries",
  status: "Active",
  tags: [],
  createdAt: "2026-01-01T00:00:00Z",
  updatedAt: "2026-01-02T00:00:00Z",
  contacts: [],
  deals: [],
  activities: [],
  tickets: [],
  quotes: [],
  customFields: [],
  audit: [],
  invoices: [],
  attachments: [],
  emails: [],
  kpis: {
    openPipeline: 0,
    openDealCount: 0,
    wonRevenue: 0,
    outstandingAr: 0,
    openTicketCount: 0,
    urgentTicketCount: 0,
  },
  health: { label: "Healthy", score: 90, reasons: [] },
};

function actions(enabled: Record<string, boolean>): WorkspaceTabsActions {
  const noop = () => {};
  return {
    enabled,
    refresh: noop,
    logActivity: noop,
    addContact: noop,
    createDeal: noop,
    createQuote: noop,
    createInvoice: noop,
    createTicket: noop,
  };
}

function tabNames() {
  return screen.getAllByRole("tab").map((tab) =>
    (tab.textContent ?? "").replace(/\s*\d+$/, "").replace(/\s+/g, " ").trim(),
  );
}

afterEach(() => {
  cleanup();
});

describe("WorkspaceTabs module gate", () => {
  it("shows every record tab while the modules are enabled", () => {
    render(<WorkspaceTabs account={account} actions={actions({})} />);

    expect(tabNames()).toEqual([
      "Overview",
      "Deals",
      "Quotes & Invoices",
      "Tickets",
      "Activity & Comms",
      "Files",
      "Notes",
      "People",
    ]);
  });

  it("hides module tabs but keeps Overview and Files when modules are off", () => {
    render(
      <WorkspaceTabs
        account={account}
        actions={actions({
          deals: false,
          quotes: false,
          invoices: false,
          tickets: false,
          activities: false,
          contacts: false,
        })}
      />,
    );

    expect(tabNames()).toEqual(["Overview", "Files"]);
    expect(screen.getByRole("tabpanel")).toBeTruthy();
  });

  it("keeps billing while at least one billing module is enabled", () => {
    render(<WorkspaceTabs account={account} actions={actions({ quotes: false, invoices: false })} />);
    expect(screen.queryByRole("tab", { name: /^Quotes & Invoices/ })).toBeNull();

    cleanup();
    render(<WorkspaceTabs account={account} actions={actions({ quotes: false, invoices: true })} />);
    expect(screen.getByRole("tab", { name: /^Quotes & Invoices/ })).toBeTruthy();
  });

  it("treats activity and notes as one module gate", () => {
    render(<WorkspaceTabs account={account} actions={actions({ activities: false })} />);

    expect(screen.queryByRole("tab", { name: /^Activity & Comms/ })).toBeNull();
    expect(screen.queryByRole("tab", { name: /^Notes/ })).toBeNull();
    expect(screen.getByRole("tab", { name: /^Tickets/ })).toBeTruthy();
  });
});
