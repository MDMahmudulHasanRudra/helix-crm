import { describe, expect, it } from "vitest";
import { ACCENTS, DEFAULT_ACCENT } from "./accents";

describe("accents", () => {
  it("has a default that exists", () => {
    expect(ACCENTS.some((a) => a.id === DEFAULT_ACCENT)).toBe(true);
  });

  it("has unique ids and valid hex colours", () => {
    const ids = ACCENTS.map((a) => a.id);
    expect(new Set(ids).size).toBe(ids.length);
    for (const a of ACCENTS) expect(a.brand).toMatch(/^#[0-9a-f]{6}$/i);
  });

  it("offers at least six accents", () => {
    expect(ACCENTS.length).toBeGreaterThanOrEqual(6);
  });
});