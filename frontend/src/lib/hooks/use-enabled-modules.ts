"use client";

import { useMemo } from "react";
import { useModules } from "@/lib/api";

/**
 * The workspace's enabled modules as a flat `{ key: boolean }` map.
 *
 * Shared by the sidebar, topbar, command palette and record workspaces so the
 * module gate is defined once. `can` treats an unknown module as enabled: only
 * an explicit `false` from the server hides a surface.
 */
export function useEnabledModules() {
  const { data, isLoading, error } = useModules();

  const enabled = useMemo<Record<string, boolean>>(
    () =>
      Object.fromEntries(
        (data?.modules ?? []).map((module) => [module.key, module.isEnabled] as const),
      ),
    [data],
  );

  return {
    enabled,
    can: (key: string) => enabled[key] !== false,
    isLoading,
    error,
  };
}
