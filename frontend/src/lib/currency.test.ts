import { readdirSync, readFileSync } from "node:fs";
import { join, relative } from "node:path";
import { describe, expect, it } from "vitest";
import { CURRENCIES, currencySymbol, DEFAULT_CURRENCY } from "./currency";

describe("currency catalog", () => {
  it("defaults to BDT and lists it first", () => {
    expect(DEFAULT_CURRENCY).toBe("BDT");
    expect(CURRENCIES[0].code).toBe("BDT");
  });

  it("has unique uppercase codes", () => {
    const codes = CURRENCIES.map((c) => c.code);
    expect(new Set(codes).size).toBe(codes.length);
    for (const code of codes) expect(code).toMatch(/^[A-Z]{3}$/);
  });

  it("has a non-empty label and symbol for every code", () => {
    for (const option of CURRENCIES) {
      expect(option.label.length, option.code).toBeGreaterThan(0);
      expect(option.symbol.length, option.code).toBeGreaterThan(0);
    }
  });

  it("resolves symbols case-insensitively and falls back for unknown codes", () => {
    expect(currencySymbol("BDT")).toBe("৳");
    expect(currencySymbol("bdt")).toBe("৳");
    expect(currencySymbol("XYZ")).toBe("XYZ ");
  });
});

describe("currency hard-coding guard", () => {
  it("keeps USD confined to the currency catalog", () => {
    // The workspace has exactly one currency; a stray "USD" literal in a
    // component silently reverts that surface to dollars.
    const offenders: string[] = [];
    const walk = (dir: string) => {
      for (const entry of readdirSync(dir, { withFileTypes: true })) {
        const full = join(dir, entry.name);
        if (entry.isDirectory()) walk(full);
        else if (/\.tsx?$/.test(entry.name) && !/\.test\.tsx?$/.test(entry.name)) {
          if (entry.name === "currency.ts") continue;
          const source = readFileSync(full, "utf8");
          if (/"USD"|'USD'/.test(source)) offenders.push(relative("src", full));
        }
      }
    };
    walk("src");
    expect(offenders, `USD literal(s) outside currency.ts — ${offenders.join(", ")}`).toEqual([]);
  });
});
