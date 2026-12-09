export const COLLAPSED_STORAGE_KEY = "helix-nav-collapsed";

/**
 * Reads the persisted sidebar section collapse state.
 *
 * Storage is best-effort: private mode, blocked cookies or corrupt JSON all
 * fall back to every section expanded rather than breaking the shell.
 */
export function readCollapsedSections(): Record<string, boolean> {
  try {
    const raw = localStorage.getItem(COLLAPSED_STORAGE_KEY);
    if (!raw) return {};
    const parsed: unknown = JSON.parse(raw);
    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) return {};
    const collapsed: Record<string, boolean> = {};
    for (const [label, value] of Object.entries(parsed as Record<string, unknown>)) {
      if (typeof value === "boolean") collapsed[label] = value;
    }
    return collapsed;
  } catch {
    // storage unavailable (private mode / blocked cookies) — sections stay expanded
    return {};
  }
}
