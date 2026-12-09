// @vitest-environment jsdom

import { afterEach, describe, expect, it, vi } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import { MoneyProvider, useMoney } from "./money";

const state = vi.hoisted(() => ({
  me: null as null | { organization: { currency: string } },
}));

vi.mock("@/lib/api", () => ({
  useMe: () => ({ data: state.me }),
}));

function Probe() {
  const { currency, format } = useMoney();
  return <span data-testid="probe">{`${currency}|${format(1234.5)}`}</span>;
}

afterEach(() => {
  cleanup();
  state.me = null;
});

describe("MoneyProvider", () => {
  it("falls back to BDT before the workspace resolves", () => {
    render(
      <MoneyProvider>
        <Probe />
      </MoneyProvider>,
    );

    expect(screen.getByTestId("probe").textContent).toBe("BDT|৳1,235");
  });

  it("formats with the workspace currency once it loads", () => {
    state.me = { organization: { currency: "USD" } };
    render(
      <MoneyProvider>
        <Probe />
      </MoneyProvider>,
    );

    expect(screen.getByTestId("probe").textContent).toBe("USD|$1,235");
  });
});
