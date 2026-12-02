"use client";

import { useState } from "react";

/**
 * Runs `reset` during render whenever `key` changes to a non-null value.
 *
 * This replaces `useEffect(() => { if (!open) return; setForm(...) }, [open, record])`.
 * That effect renders once with stale state and, worse, re-fires every time SWR
 * revalidates `record` (e.g. on window focus), wiping whatever the user had typed.
 * Keying the reset on "which record did the dialog open for" fixes both.
 * See https://react.dev/learn/you-might-not-need-an-effect#adjusting-some-state-when-a-prop-changes
 */
export function useResetOn(key: string | null | undefined, reset: () => void) {
  const [previous, setPrevious] = useState<string | null | undefined>(null);
  if (key !== previous) {
    setPrevious(key);
    if (key != null) reset();
  }
}
