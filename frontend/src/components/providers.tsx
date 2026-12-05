"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";
import { SWRConfig } from "swr";
import { TooltipProvider } from "@radix-ui/react-tooltip";
import { Toaster } from "sonner";
import { fetcher } from "@/lib/api";
import { DEFAULT_ACCENT, normalizeAccent } from "@/lib/accents";

type Theme = "light" | "dark";

interface ThemeContextValue {
  theme: Theme;
  setTheme: (theme: Theme) => void;
  toggleTheme: () => void;
  accent: string;
  setAccent: (accent: string) => void;
}

const ThemeContext = createContext<ThemeContextValue>({
  theme: "light",
  setTheme: () => {},
  toggleTheme: () => {},
  accent: DEFAULT_ACCENT,
  setAccent: () => {},
});

export function useTheme() {
  return useContext(ThemeContext);
}

function ThemeProvider({ children }: { children: React.ReactNode }) {
  const [theme, setThemeState] = useState<Theme>("light");
  const [accent, setAccentState] = useState(DEFAULT_ACCENT);

  useEffect(() => {
    const isDark = document.documentElement.classList.contains("dark");
    // eslint-disable-next-line react-hooks/set-state-in-effect -- sync with the class set by the pre-hydration theme script
    setThemeState(isDark ? "dark" : "light");
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- sync with the attribute set by the pre-hydration theme script
    setAccentState(normalizeAccent(document.documentElement.dataset.accent));
  }, []);

  const setTheme = useCallback((next: Theme) => {
    setThemeState(next);
    document.documentElement.classList.toggle("dark", next === "dark");
    try {
      localStorage.setItem("helix-theme", next);
    } catch {
      // storage unavailable (private mode / blocked cookies) — theme still applies
    }
  }, []);

  const toggleTheme = useCallback(() => {
    setTheme(theme === "dark" ? "light" : "dark");
  }, [theme, setTheme]);

  const setAccent = useCallback((next: string) => {
    const normalized = normalizeAccent(next);
    setAccentState(normalized);
    document.documentElement.dataset.accent = normalized;
    try {
      localStorage.setItem("helix-accent", normalized);
    } catch {
      // storage unavailable (private mode / blocked cookies) — accent still applies
    }
  }, []);

  const value = useMemo(
    () => ({ theme, setTheme, toggleTheme, accent, setAccent }),
    [theme, setTheme, toggleTheme, accent, setAccent],
  );

  return <ThemeContext.Provider value={value}>{children}</ThemeContext.Provider>;
}

export function Providers({ children }: { children: React.ReactNode }) {
  return (
    <SWRConfig
      value={{
        fetcher,
        revalidateOnFocus: false,
        shouldRetryOnError: false,
        keepPreviousData: true,
      }}
    >
      <ThemeProvider>
        <TooltipProvider delayDuration={200}>{children}</TooltipProvider>
        <Toaster
          position="bottom-right"
          toastOptions={{
            style: {
              background: "var(--elevated)",
              color: "var(--foreground)",
              border: "1px solid var(--border)",
              borderRadius: "12px",
              boxShadow: "0 12px 32px -8px rgba(0,0,0,.24)",
            },
          }}
        />
      </ThemeProvider>
    </SWRConfig>
  );
}
