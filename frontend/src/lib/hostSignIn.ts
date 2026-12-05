"use client";

import { useSyncExternalStore } from "react";

const KEY = "helix-host-sign-in";

interface HostSignInInfo {
  url: string;
  name: string;
}

/** Remembers, in this browser only, where the host platform signs people in, so the login page can offer it. */
export function rememberHostSignIn(url?: string | null, name?: string | null) {
  try {
    if (url && /^https?:\/\//i.test(url)) {
      window.localStorage.setItem(KEY, JSON.stringify({ url, name: name?.trim() || "your platform" }));
    }
  } catch {
    // Private mode: the button is a convenience, not a requirement.
  }
}

let cachedRaw: string | null = null;
let cachedValue: HostSignInInfo | null = null;

function read(): HostSignInInfo | null {
  try {
    const raw = window.localStorage.getItem(KEY);
    if (raw === cachedRaw) return cachedValue;
    cachedRaw = raw;
    const parsed = raw ? (JSON.parse(raw) as Partial<HostSignInInfo>) : null;
    cachedValue =
      parsed && typeof parsed.url === "string" && /^https?:\/\//i.test(parsed.url)
        ? { url: parsed.url, name: typeof parsed.name === "string" ? parsed.name : "your platform" }
        : null;
    return cachedValue;
  } catch {
    return null;
  }
}

function subscribe(callback: () => void) {
  window.addEventListener("storage", callback);
  return () => window.removeEventListener("storage", callback);
}

export function useHostSignIn(): HostSignInInfo | null {
  return useSyncExternalStore(subscribe, read, () => null);
}
