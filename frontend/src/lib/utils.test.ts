import { describe, expect, it } from "vitest";
import { formatBytes, money } from "./utils";
import { currencySymbol, DEFAULT_CURRENCY } from "./currency";

describe("currency", () => {
  it("defaults to BDT", () => {
    expect(DEFAULT_CURRENCY).toBe("BDT");
  });

  it("resolves the taka symbol case-insensitively", () => {
    expect(currencySymbol("BDT")).toBe("৳");
    expect(currencySymbol("bdt")).toBe("৳");
    expect(currencySymbol("XYZ")).toBe("XYZ ");
  });
});

describe("money", () => {
  it("formats BDT with no decimals by default", () => {
    expect(money(1234.5, "BDT")).toBe("৳1,235");
  });

  it("formats BDT with decimals when asked", () => {
    expect(money(1234.5, "BDT", { decimals: true })).toBe("৳1,234.50");
  });

  it("puts the sign before the symbol", () => {
    expect(money(-500, "BDT")).toBe("-৳500");
  });

  it("compacts large amounts", () => {
    expect(money(1_250_000, "BDT", { compact: true })).toBe("৳1.3M");
  });

  it("renders a dash for null and NaN", () => {
    expect(money(null, "BDT")).toBe("—");
    expect(money(Number.NaN, "BDT")).toBe("—");
  });

  it("falls back for unknown codes instead of throwing", () => {
    expect(money(12, "XYZ")).toBe("XYZ 12");
  });
});

describe("formatBytes", () => {
  it("formats bytes, kilobytes and megabytes", () => {
    expect(formatBytes(0)).toBe("0 B");
    expect(formatBytes(512)).toBe("512 B");
    expect(formatBytes(2048)).toBe("2.0 KB");
    expect(formatBytes(10 * 1024)).toBe("10 KB");
    expect(formatBytes(1.5 * 1024 * 1024)).toBe("1.5 MB");
  });
});