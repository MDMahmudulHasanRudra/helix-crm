import { readdirSync, readFileSync } from "node:fs";
import { join, relative } from "node:path";
import { describe, expect, it } from "vitest";
import { contrastRatio, relativeLuminance } from "./contrast";

/**
 * Regression gate for the accent palette: every accent block in globals.css
 * must keep body text and accent-on-soft text at WCAG AA (>= 4.5:1).
 * Reads the stylesheet from disk so a hand-edited hex is caught immediately.
 */
const CSS_PATH = "src/app/globals.css";
const css = readFileSync(CSS_PATH, "utf8");

const BLOCK_RE = /(:root|\.dark)\[data-accent="([a-z]+)"\]\s*\{([^}]*)\}/gi;
const TOKENS = ["brand", "brand-hover", "brand-soft", "brand-foreground", "ring"] as const;

interface AccentBlock {
  theme: "light" | "dark";
  accent: string;
  tokens: Record<(typeof TOKENS)[number], string>;
}

function parseBlocks(source: string): AccentBlock[] {
  const blocks: AccentBlock[] = [];
  for (const match of source.matchAll(BLOCK_RE)) {
    const body = match[3];
    const tokens = {} as AccentBlock["tokens"];
    for (const name of TOKENS) {
      const token = new RegExp(`--${name}:\\s*(#[0-9a-f]{6})`, "i").exec(body);
      if (token) tokens[name] = token[1];
    }
    blocks.push({
      theme: match[1] === ".dark" ? "dark" : "light",
      accent: match[2],
      tokens,
    });
  }
  return blocks;
}

const blocks = parseBlocks(css);

describe("accent blocks in globals.css", () => {
  it("finds all 12 accent blocks (6 accents x light/dark)", () => {
    expect(blocks).toHaveLength(12);
    const light = blocks.filter((b) => b.theme === "light").map((b) => b.accent);
    const dark = blocks.filter((b) => b.theme === "dark").map((b) => b.accent);
    expect(light).toHaveLength(6);
    expect(dark).toHaveLength(6);
  });

  it("defines every required token in every block", () => {
    for (const block of blocks) {
      for (const name of TOKENS) {
        expect(block.tokens[name], `${block.theme}/${block.accent} --${name}`).toBeDefined();
      }
    }
  });

  it.each(blocks.map((b) => [`${b.theme}/${b.accent}`, b] as const))(
    "keeps white-on-brand and brand-on-soft at AA: %s",
    (_label, block) => {
      const { brand, "brand-soft": soft, "brand-foreground": foreground } = block.tokens;

      const onBrand = contrastRatio(foreground, brand);
      expect(onBrand, `${block.theme}/${block.accent} ${foreground} on ${brand}`).toBeGreaterThanOrEqual(4.5);

      const onSoft = contrastRatio(brand, soft);
      expect(onSoft, `${block.theme}/${block.accent} ${brand} on ${soft}`).toBeGreaterThanOrEqual(4.5);
    },
  );

  it("never sets text colour to a fractional brand opacity", () => {
    // `text-brand/80` composites the accent over its backdrop and drops below
    // AA even when the full-opacity pair passes. Borders and backgrounds may
    // use opacity; text must not.
    const offenders: string[] = [];
    const walk = (dir: string) => {
      for (const entry of readdirSync(dir, { withFileTypes: true })) {
        const full = join(dir, entry.name);
        if (entry.isDirectory()) walk(full);
        else if (/\.tsx?$/.test(entry.name) && !/\.test\.tsx?$/.test(entry.name)) {
          const source = readFileSync(full, "utf8");
          for (const match of source.matchAll(/text-brand\/(\d+)/g)) {
            offenders.push(`${relative("src", full)}: ${match[0]}`);
          }
        }
      }
    };
    walk("src");
    expect(offenders, `replace with full-opacity text-brand — ${offenders.join(", ")}`).toEqual([]);
  });
});

describe("contrastRatio", () => {
  it("returns 21 for white against black", () => {
    expect(contrastRatio("#ffffff", "#000000")).toBeCloseTo(21, 5);
  });

  it("returns 1 for identical colours", () => {
    expect(contrastRatio("#5b5bd6", "#5b5bd6")).toBeCloseTo(1, 5);
  });

  it("is symmetric", () => {
    expect(contrastRatio("#0a6ea9", "#e7f3fb")).toBeCloseTo(
      contrastRatio("#e7f3fb", "#0a6ea9"),
      10,
    );
  });

  it("computes known luminance values", () => {
    expect(relativeLuminance("#ffffff")).toBeCloseTo(1, 5);
    expect(relativeLuminance("#000000")).toBeCloseTo(0, 5);
  });

  it("rejects malformed hex input", () => {
    expect(() => contrastRatio("#fff", "#000000")).toThrow();
  });
});
