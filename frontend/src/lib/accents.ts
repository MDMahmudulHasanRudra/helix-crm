export interface Accent {
  id: string;
  label: string;
  brand: string;
}

export const DEFAULT_ACCENT = "violet";

export const ACCENTS: Accent[] = [
  { id: "violet", label: "Helix Violet", brand: "#5b5bd6" },
  { id: "ocean", label: "Ocean", brand: "#0b7ec4" },
  { id: "emerald", label: "Emerald", brand: "#0f9f6e" },
  { id: "amber", label: "Amber", brand: "#b45309" },
  { id: "rose", label: "Rose", brand: "#be123c" },
  { id: "slate", label: "Graphite", brand: "#475569" },
];