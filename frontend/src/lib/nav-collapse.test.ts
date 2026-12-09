// @vitest-environment jsdom

import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { COLLAPSED_STORAGE_KEY, readCollapsedSections } from "./nav-collapse";

beforeAll(() => {
  // Node 26 defines a global `localStorage` getter that returns undefined when
  // no --localstorage-file is supplied, so jsdom's implementation is not used.
  const store = new Map<string, string>();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (key: string) => store.get(key) ?? null,
      setItem: (key: string, value: string) => {
        store.set(key, String(value));
      },
      removeItem: (key: string) => {
        store.delete(key);
      },
      clear: () => {
        store.clear();
      },
      key: (index: number) => Array.from(store.keys())[index] ?? null,
      get length() {
        return store.size;
      },
    } satisfies Storage,
  });
});

beforeEach(() => {
  window.localStorage.clear();
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe("readCollapsedSections", () => {
  it("returns an empty map when nothing is stored", () => {
    expect(readCollapsedSections()).toEqual({});
  });

  it("keeps boolean section values and ignores junk", () => {
    window.localStorage.setItem(
      COLLAPSED_STORAGE_KEY,
      JSON.stringify({ Workspace: true, Insights: false, Customer: "nope" }),
    );

    expect(readCollapsedSections()).toEqual({ Workspace: true, Insights: false });
  });

  it("falls back to expanded sections for corrupt JSON", () => {
    window.localStorage.setItem(COLLAPSED_STORAGE_KEY, "{not-json");

    expect(readCollapsedSections()).toEqual({});
  });

  it("falls back when storage itself throws", () => {
    vi.spyOn(window.localStorage, "getItem").mockImplementation(() => {
      throw new Error("blocked");
    });

    expect(readCollapsedSections()).toEqual({});
  });
});
