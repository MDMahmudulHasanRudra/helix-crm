"use client";

import { useEffect, useState } from "react";

/**
 * Current time that re-renders on an interval. Reading `Date.now()` during render is
 * impure (results differ between renders and between server and client), and a value
 * captured once would let SLA countdowns go stale while the page stays open.
 */
export function useNow(intervalMs = 30_000) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), intervalMs);
    return () => window.clearInterval(id);
  }, [intervalMs]);
  return now;
}
