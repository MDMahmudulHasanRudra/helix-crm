// @vitest-environment jsdom

import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ErrorBoundary from "@/app/(app)/error";
import NotFound from "@/app/(app)/not-found";

// next/link needs the App Router runtime, which these unit tests do not mount.
vi.mock("next/link", () => ({
  default: ({
    href,
    children,
    ...props
  }: {
    href: string;
    children: React.ReactNode;
  }) => (
    <a href={href} {...props}>
      {children}
    </a>
  ),
}));

beforeEach(() => {
  // The boundary logs the caught error by design; keep test output clean.
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("route error boundary", () => {
  it("shows the error message and calls reset when Reset is clicked", async () => {
    const user = userEvent.setup();
    const reset = vi.fn();

    render(<ErrorBoundary error={new Error("Database unreachable")} reset={reset} />);

    expect(screen.getByText("Database unreachable")).toBeTruthy();

    const resetButton = screen.getByRole("button", { name: "Reset" });
    resetButton.focus();
    expect(document.activeElement).toBe(resetButton);

    await user.click(resetButton);
    expect(reset).toHaveBeenCalledTimes(1);
  });
});

describe("route not-found page", () => {
  it("renders a link back to the dashboard", () => {
    render(<NotFound />);

    const link = screen.getByRole("link", { name: /dashboard/i });
    expect(link.getAttribute("href")).toBe("/dashboard");
  });
});
