export interface Accent {
  id: string;
  label: string;
  brand: string;
}

export const DEFAULT_ACCENT = "violet";

export const ACCENTS: Accent[] = [
  { id: "violet", label: "Helix Violet", brand: "#5b5bd6" },
  { id: "ocean", label: "Ocean", brand: "#0a6ea9" },
  { id: "emerald", label: "Emerald", brand: "#0a7a55" },
  { id: "amber", label: "Amber", brand: "#b45309" },
  { id: "rose", label: "Rose", brand: "#be123c" },
  { id: "slate", label: "Graphite", brand: "#475569" },
];

const KNOWN_ACCENTS = new Set(ACCENTS.map((accent) => accent.id));

/**
 * Coerce any stored/unknown accent value to a real accent id so a stale
 * localStorage entry can never leave the app without brand tokens.
 */
export function normalizeAccent(value: string | null | undefined): string {
  const candidate = value?.trim().toLowerCase();
  return candidate && KNOWN_ACCENTS.has(candidate) ? candidate : DEFAULT_ACCENT;
}
