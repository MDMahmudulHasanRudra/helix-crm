// @vitest-environment jsdom

import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { OnboardingChecklist } from "./onboarding-checklist";

const state = vi.hoisted(() => ({
  accounts: { total: 0 },
  contacts: { total: 0 },
  deals: { total: 0 },
  mailboxes: [] as unknown[],
  users: [] as { id: string }[],
}));

vi.mock("@/lib/api", () => ({
  useAccounts: () => ({ data: state.accounts, isLoading: false }),
  useContacts: () => ({ data: state.contacts, isLoading: false }),
  useDeals: () => ({ data: state.deals, isLoading: false }),
  useEmailAccounts: () => ({ data: state.mailboxes, isLoading: false }),
}));

vi.mock("@/components/shell/workspace-provider", () => ({
  useWorkspace: () => ({ users: state.users }),
}));

beforeAll(() => {
  // Node 26 defines a global `localStorage` getter that returns undefined when
  // no --localstorage-file is supplied, so Vitest's jsdom environment never
  // copies jsdom's implementation. Install a small in-memory Storage instead.
  const store = new Map<string, string>();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (key: string) => store.get(key) ?? null,
      setItem: (key: string, value: string) => {
        store.set(key, String(value));
      },
      removeItem: (key: string) => {
        store.delete(key);
      },
      clear: () => {
        store.clear();
      },
      key: (index: number) => Array.from(store.keys())[index] ?? null,
      get length() {
        return store.size;
      },
    } satisfies Storage,
  });
});

beforeEach(() => {
  window.localStorage.clear();
  state.accounts.total = 0;
  state.contacts.total = 0;
  state.deals.total = 0;
  state.mailboxes = [];
  state.users = [];
});

afterEach(() => {
  cleanup();
});

describe("OnboardingChecklist", () => {
  it("renders every setup step with a link to its route", () => {
    render(<OnboardingChecklist />);

    expect(screen.getByText("Get started with Helix")).toBeTruthy();
    expect(screen.getByText("0 of 5 steps complete")).toBeTruthy();

    expect(screen.getByRole("link", { name: "Add your first account" }).getAttribute("href")).toBe("/accounts");
    expect(screen.getByRole("link", { name: "Add a contact" }).getAttribute("href")).toBe("/contacts");
    expect(screen.getByRole("link", { name: "Create a deal" }).getAttribute("href")).toBe("/deals");
    expect(screen.getByRole("link", { name: "Configure a mailbox" }).getAttribute("href")).toBe("/settings?tab=email");
    expect(screen.getByRole("link", { name: "Invite a teammate" }).getAttribute("href")).toBe("/settings?tab=team");
  });

  it("derives completion from the existing list hooks", () => {
    state.accounts.total = 1;
    state.contacts.total = 1;
    state.mailboxes = [{ id: "mailbox-1" }];
    state.users = [{ id: "me" }, { id: "teammate" }];

    render(<OnboardingChecklist />);

    expect(screen.getByText("4 of 5 steps complete")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Add your first account (completed)" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Add a contact (completed)" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Configure a mailbox (completed)" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Invite a teammate (completed)" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Create a deal" })).toBeTruthy();
  });

  it("hides once every step is complete", () => {
    state.accounts.total = 1;
    state.contacts.total = 1;
    state.deals.total = 1;
    state.mailboxes = [{ id: "mailbox-1" }];
    state.users = [{ id: "me" }, { id: "teammate" }];

    render(<OnboardingChecklist />);

    expect(screen.queryByText("Get started with Helix")).toBeNull();
  });

  it("stays hidden when previously dismissed", () => {
    window.localStorage.setItem("helix-onboarding-dismissed", "1");

    render(<OnboardingChecklist />);

    expect(screen.queryByText("Get started with Helix")).toBeNull();
  });

  it("hides on dismiss and persists the dismissal", async () => {
    const user = userEvent.setup();
    render(<OnboardingChecklist />);

    await user.click(screen.getByRole("button", { name: "Dismiss onboarding checklist" }));

    expect(screen.queryByText("Get started with Helix")).toBeNull();
    expect(window.localStorage.getItem("helix-onboarding-dismissed")).toBe("1");
  });
});
