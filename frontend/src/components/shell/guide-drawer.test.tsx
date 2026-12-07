// @vitest-environment jsdom

import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { TooltipProvider } from "@radix-ui/react-tooltip";
import { PageHeader } from "@/components/ui/layout";
import { InfoTip } from "@/components/ui/info-tip";

const nav = vi.hoisted(() => ({ pathname: "/accounts" }));

vi.mock("next/navigation", () => ({
  usePathname: () => nav.pathname,
}));

beforeAll(() => {
  // Radix/Floating UI use ResizeObserver, which jsdom does not implement.
  if (!("ResizeObserver" in globalThis)) {
    class ResizeObserverStub {
      observe() {}
      unobserve() {}
      disconnect() {}
    }
    globalThis.ResizeObserver = ResizeObserverStub as unknown as typeof ResizeObserver;
  }

  // Pointer capture is used by Radix's dismissable layer.
  if (!HTMLElement.prototype.hasPointerCapture) {
    HTMLElement.prototype.hasPointerCapture = () => false;
    HTMLElement.prototype.setPointerCapture = () => {};
    HTMLElement.prototype.releasePointerCapture = () => {};
  }
});

beforeEach(() => {
  nav.pathname = "/accounts";
});

afterEach(() => {
  cleanup();
});

describe("guide drawer focus management", () => {
  it("moves focus into the drawer and returns it to the guide button on Escape", async () => {
    const user = userEvent.setup();
    render(
      <TooltipProvider>
        <PageHeader title="Accounts" />
      </TooltipProvider>,
    );

    const guideButton = screen.getByRole("button", { name: "How to use Accounts" });
    expect(guideButton.getAttribute("aria-haspopup")).toBe("dialog");
    expect(guideButton.getAttribute("aria-expanded")).toBe("false");

    await user.click(guideButton);

    const dialog = await screen.findByRole("dialog");
    expect(guideButton.getAttribute("aria-expanded")).toBe("true");
    await waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true));

    await user.keyboard("{Escape}");

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(guideButton));
    expect(guideButton.getAttribute("aria-expanded")).toBe("false");
  });

  it("returns focus to the intro button when that opener was used", async () => {
    const user = userEvent.setup();
    render(
      <TooltipProvider>
        <PageHeader title="Accounts" />
      </TooltipProvider>,
    );

    const introButton = await screen.findByRole("button", { name: "How to use it" });
    expect(introButton.getAttribute("aria-haspopup")).toBe("dialog");

    await user.click(introButton);

    const dialog = await screen.findByRole("dialog");
    expect(introButton.getAttribute("aria-expanded")).toBe("true");
    await waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true));

    await user.keyboard("{Escape}");

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(introButton));
  });
});

describe("InfoTip", () => {
  it("renders a focusable trigger with an accessible name", () => {
    render(
      <TooltipProvider>
        <InfoTip label="About page guidance">Short guidance for each page.</InfoTip>
      </TooltipProvider>,
    );

    const trigger = screen.getByRole("button", { name: "About page guidance" });
    trigger.focus();
    expect(document.activeElement).toBe(trigger);
  });
});

describe("PageHeader without a guide", () => {
  it("renders no drawer or guide controls and does not throw", () => {
    nav.pathname = "/nope";

    render(<PageHeader title="Not found" />);

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(screen.queryByRole("button", { name: /How to use/ })).toBeNull();
  });
});
