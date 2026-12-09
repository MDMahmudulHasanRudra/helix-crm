import { readdirSync, readFileSync } from "node:fs";
import { join, relative } from "node:path";
import { describe, expect, it } from "vitest";

/**
 * Guards the design system at the source level: UI code must go through the
 * currency formatter and the CSS token palette instead of pasting literals.
 *
 * Test files are excluded (they assert exact formatted output), and regex
 * replacement tokens such as `" $1"` are not currency amounts.
 */
const SRC = join(process.cwd(), "src");

function walk(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const full = join(dir, entry.name);
    if (entry.isDirectory()) return walk(full);
    return entry.isFile() && entry.name.endsWith(".tsx") && !entry.name.endsWith(".test.tsx")
      ? [full]
      : [];
  });
}

const files = walk(SRC);

function scan(pattern: RegExp, allowLine?: (line: string) => boolean): string[] {
  const hits: string[] = [];
  for (const file of files) {
    const lines = readFileSync(file, "utf8").split(/\r?\n/);
    lines.forEach((line, index) => {
      if (allowLine?.(line)) return;
      if (pattern.test(line)) {
        hits.push(`${relative(SRC, file).replaceAll("\\", "/")}:${index + 1}: ${line.trim()}`);
      }
    });
  }
  return hits;
}

describe("design-system rollout guard", () => {
  it("has no hard-coded currency amounts in UI source", () => {
    const hits = scan(/\$[0-9]/, (line) => line.includes(".replace("));
    expect(hits).toEqual([]);
  });

  it("has no hard-coded hex colours in UI source", () => {
    const hits = scan(/#[0-9a-fA-F]{3,8}\b/);
    expect(hits).toEqual([]);
  });
});
