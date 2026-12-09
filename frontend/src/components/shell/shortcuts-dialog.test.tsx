// @vitest-environment jsdom

import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { AppShell } from "./app-shell";
import { ShortcutsDialog } from "./shortcuts-dialog";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn() }),
  usePathname: () => "/",
}));

vi.mock("@/lib/api", () => ({
  useModules: () => ({ data: { modules: [] } }),
  useSearch: () => ({ data: null, isLoading: false }),
}));

vi.mock("./sidebar", () => ({ Sidebar: () => null }));
vi.mock("./topbar", () => ({ Topbar: () => null }));
vi.mock("./workspace-provider", () => ({
  useWorkspace: () => ({
    me: { organization: { name: "Acme" }, user: { role: "Admin" } },
  }),
}));

beforeAll(() => {
  if (!("ResizeObserver" in globalThis)) {
    class ResizeObserverStub {
      observe() {}
      unobserve() {}
      disconnect() {}
    }
    globalThis.ResizeObserver = ResizeObserverStub as unknown as typeof ResizeObserver;
  }

  if (!HTMLElement.prototype.hasPointerCapture) {
    HTMLElement.prototype.hasPointerCapture = () => false;
    HTMLElement.prototype.setPointerCapture = () => {};
    HTMLElement.prototype.releasePointerCapture = () => {};
  }
});

afterEach(() => {
  cleanup();
});

describe("ShortcutsDialog", () => {
  it("lists the global keyboard shortcuts", () => {
    render(<ShortcutsDialog open onOpenChange={() => {}} />);

    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(screen.getByText("Keyboard shortcuts")).toBeTruthy();
    expect(screen.getAllByText("Open search")).toHaveLength(2);
    expect(screen.getByText("Open settings")).toBeTruthy();
    expect(screen.getByText("Show keyboard shortcuts")).toBeTruthy();
    expect(screen.getByText("Close dialogs")).toBeTruthy();
  });
});

describe("AppShell shortcuts binding", () => {
  it("opens on ? and returns focus to the opener when Escape closes it", async () => {
    const user = userEvent.setup();
    render(
      <AppShell>
        <button type="button">Workspace home</button>
      </AppShell>,
    );

    const opener = screen.getByRole("button", { name: "Workspace home" });
    await user.click(opener);

    await user.keyboard("?");

    const dialog = await screen.findByRole("dialog");
    expect(screen.getByText("Keyboard shortcuts")).toBeTruthy();
    await waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true));

    await user.keyboard("{Escape}");

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(opener));
  });

  it("does not open while the user is typing", async () => {
    const user = userEvent.setup();
    render(
      <AppShell>
        <input aria-label="Quick note" />
      </AppShell>,
    );

    const input = screen.getByRole("textbox", { name: "Quick note" }) as HTMLInputElement;
    await user.click(input);
    await user.keyboard("?");

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(input.value).toBe("?");
  });

  it("does not open while the user is typing in a textarea or select", async () => {
    const user = userEvent.setup();
    render(
      <AppShell>
        <textarea aria-label="Details" />
        <select aria-label="Priority">
          <option>Low</option>
        </select>
      </AppShell>,
    );

    const textarea = screen.getByRole("textbox", { name: "Details" }) as HTMLTextAreaElement;
    await user.click(textarea);
    await user.keyboard("?");

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(textarea.value).toBe("?");

    const select = screen.getByRole("combobox", { name: "Priority" });
    select.focus();
    await user.keyboard("?");

    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("opens from the command palette footer and restores focus to the palette opener", async () => {
    const user = userEvent.setup();
    render(
      <AppShell>
        <button type="button">Workspace home</button>
      </AppShell>,
    );

    const opener = screen.getByRole("button", { name: "Workspace home" });
    await user.click(opener);

    await user.keyboard("{Control>}k{/Control}");
    await screen.findByRole("dialog");

    const hint = await screen.findByRole("button", { name: /Keyboard shortcuts/ });
    await user.click(hint);

    await waitFor(() => {
      const dialogs = screen.getAllByRole("dialog");
      expect(dialogs).toHaveLength(1);
      expect(within(dialogs[0]).getByText("Keyboard shortcuts")).toBeTruthy();
    });

    await user.keyboard("{Escape}");

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(opener));
  });
});
