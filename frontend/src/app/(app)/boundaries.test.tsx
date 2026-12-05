// @vitest-environment jsdom

import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ErrorBoundary from "@/app/(app)/error";
import AppNotFound from "@/app/(app)/not-found";
import RootNotFound from "@/app/not-found";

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
  it("shows the error message and calls retry when Reset is clicked", async () => {
    const user = userEvent.setup();
    const retry = vi.fn();

    render(<ErrorBoundary error={new Error("Database unreachable")} retry={retry} />);

    expect(screen.getByText("Database unreachable")).toBeTruthy();

    const resetButton = screen.getByRole("button", { name: "Reset" });
    resetButton.focus();
    expect(document.activeElement).toBe(resetButton);

    await user.click(resetButton);
    expect(retry).toHaveBeenCalledTimes(1);
  });

  it("renders a safe digest reference when the error carries one", () => {
    const error = Object.assign(new Error("Database unreachable"), { digest: "abc123" });

    render(<ErrorBoundary error={error} retry={vi.fn()} />);

    expect(screen.getByText("Database unreachable")).toBeTruthy();
    expect(screen.getByText(/abc123/)).toBeTruthy();
  });

  it("falls back to a generic message when the thrown value is not an Error", () => {
    render(<ErrorBoundary error={null} retry={vi.fn()} />);

    expect(
      screen.getByText("An unexpected error occurred. Please try again."),
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Reset" })).toBeTruthy();
  });
});

describe("route not-found page", () => {
  it("renders a link back to the dashboard", () => {
    render(<AppNotFound />);

    const link = screen.getByRole("link", { name: /dashboard/i });
    expect(link.getAttribute("href")).toBe("/dashboard");
  });
});

describe("root not-found page", () => {
  it("offers dashboard and login routes", () => {
    render(<RootNotFound />);

    expect(screen.getByRole("link", { name: /dashboard/i }).getAttribute("href")).toBe(
      "/dashboard",
    );
    expect(screen.getByRole("link", { name: /sign in/i }).getAttribute("href")).toBe("/login");
  });
});
