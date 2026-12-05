"use client";

import { useEffect, useState } from "react";
import { X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { InfoTip } from "@/components/ui/info-tip";
import type { GuideEntry } from "@/lib/guides";

export function PageIntro({
  guide,
  open,
  onOpen,
}: {
  guide: GuideEntry;
  open: boolean;
  onOpen: () => void;
}) {
  const storageKey = `helix-intro-${guide.key}`;
  const [visible, setVisible] = useState(false);

  useEffect(() => {
    let dismissed = false;
    try {
      dismissed = localStorage.getItem(storageKey) === "1";
    } catch {
      // storage unavailable (private mode / blocked cookies) — show the intro
    }
    // eslint-disable-next-line react-hooks/set-state-in-effect -- read dismissal after mount to avoid a hydration mismatch
    setVisible(!dismissed);
  }, [storageKey]);

  function dismiss() {
    try {
      localStorage.setItem(storageKey, "1");
    } catch {
      // storage unavailable — dismissal applies to this view only; the intro
      // may reappear after a remount because nothing was persisted
    }
    setVisible(false);
  }

  if (!visible) return null;

  return (
    <section
      aria-label={`${guide.title} introduction`}
      className="mt-2 flex items-start gap-3 rounded-xl border border-border bg-surface-2/60 px-3.5 py-3"
    >
      <div className="min-w-0 flex-1">
        <p className="flex items-center gap-1.5 text-[12px] font-semibold text-foreground">
          New here?
          <InfoTip label="About this introduction">
            Short guidance for each page. Dismiss it once you know the basics and reopen it from the guide button.
          </InfoTip>
        </p>
        <p className="mt-1 text-[12px] leading-relaxed text-muted">{guide.what}</p>
        <Button
          type="button"
          variant="outline"
          size="xs"
          className="mt-2"
          onClick={onOpen}
          aria-haspopup="dialog"
          aria-expanded={open}
        >
          How to use it
        </Button>
      </div>
      <button
        type="button"
        aria-label="Dismiss page introduction"
        onClick={dismiss}
        className="rounded-md p-1.5 text-muted transition-colors hover:bg-surface-3 hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/45 focus-visible:ring-offset-1 focus-visible:ring-offset-background"
      >
        <X className="size-3.5" aria-hidden="true" />
      </button>
    </section>
  );
}
