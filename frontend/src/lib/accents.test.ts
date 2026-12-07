import { describe, expect, it } from "vitest";
import { readFileSync } from "node:fs";
import { ACCENTS, DEFAULT_ACCENT, normalizeAccent } from "./accents";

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

  it("keeps each swatch colour in sync with globals.css", () => {
    const css = readFileSync("src/app/globals.css", "utf8");
    for (const accent of ACCENTS) {
      const block = new RegExp(`:root\\[data-accent="${accent.id}"\\]\\s*\\{([^}]*)\\}`).exec(css);
      expect(block, `missing :root block for ${accent.id}`).not.toBeNull();
      const brand = /--brand:\s*(#[0-9a-f]{6})/i.exec(block![1]);
      expect(brand, `missing --brand for ${accent.id}`).not.toBeNull();
      expect(brand![1].toLowerCase()).toBe(accent.brand.toLowerCase());
    }
  });
});

describe("normalizeAccent", () => {
  it("returns a known id unchanged", () => {
    expect(normalizeAccent("ocean")).toBe("ocean");
  });

  it("normalizes case and surrounding whitespace", () => {
    expect(normalizeAccent("  Emerald ")).toBe("emerald");
  });

  it("falls back to the default for an unknown id", () => {
    expect(normalizeAccent("chartreuse")).toBe(DEFAULT_ACCENT);
  });

  it("falls back to the default for null, undefined and empty", () => {
    expect(normalizeAccent(null)).toBe(DEFAULT_ACCENT);
    expect(normalizeAccent(undefined)).toBe(DEFAULT_ACCENT);
    expect(normalizeAccent("")).toBe(DEFAULT_ACCENT);
    expect(normalizeAccent("   ")).toBe(DEFAULT_ACCENT);
  });
});