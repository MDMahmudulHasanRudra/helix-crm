/**
 * Browser chrome colours for the `themeColor` metadata. Kept with the other
 * theme tokens (not inline in a component) so the UI scan can treat tsx files
 * as colour-literal-free.
 */
export const THEME_COLORS = {
  light: "#f7f7f8",
  dark: "#0c0c0f",
} as const;
