"use client";

import { useEffect } from "react";

const FALLBACK_MESSAGE = "An unexpected error occurred. Please try again.";

function readMessage(error: unknown): string {
  return error instanceof Error && error.message.trim().length > 0 ? error.message : FALLBACK_MESSAGE;
}

function readDigest(error: unknown): string | undefined {
  if (typeof error !== "object" || error === null || !("digest" in error)) return undefined;
  const digest = (error as { digest?: unknown }).digest;
  return typeof digest === "string" && digest.length > 0 ? digest : undefined;
}

export default function RouteError({
  error,
  retry,
}: {
  error: unknown;
  retry: () => void;
}) {
  useEffect(() => {
    // Surface the failure in the browser console until an error service is wired.
    console.error(error);
  }, [error]);

  const digest = readDigest(error);

  return (
    <div className="grid min-h-[60vh] place-items-center px-6 py-10">
      <div className="w-full max-w-sm rounded-xl border border-border bg-surface p-6 text-center shadow-soft">
        <h1 className="text-lg font-semibold text-foreground">Something went wrong</h1>
        <p className="mt-2 text-[13px] leading-relaxed text-muted">{readMessage(error)}</p>
        {digest ? (
          <p className="mt-1 font-mono text-[11px] text-faint">Reference: {digest}</p>
        ) : null}
        <button
          type="button"
          onClick={() => retry()}
          className="mt-4 inline-flex h-9 items-center rounded-lg bg-brand px-4 text-[13px] font-medium text-brand-foreground transition-colors hover:bg-brand-hover focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
        >
          Reset
        </button>
      </div>
    </div>
  );
}
