"use client";

import * as DialogPrimitive from "@radix-ui/react-dialog";
import { CircleQuestionMark, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Badge, KeyHint } from "@/components/ui/primitives";
import type { GuideEntry } from "@/lib/guides";

export function GuideButton({
  guide,
  open,
  onOpen,
  buttonRef,
}: {
  guide: GuideEntry;
  open: boolean;
  onOpen: () => void;
  buttonRef?: React.Ref<HTMLButtonElement>;
}) {
  return (
    <Button
      ref={buttonRef}
      type="button"
      variant="outline"
      size="icon-sm"
      onClick={onOpen}
      aria-label={`How to use ${guide.title}`}
      aria-haspopup="dialog"
      aria-expanded={open}
    >
      <CircleQuestionMark className="size-3.5" aria-hidden="true" />
    </Button>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="mt-5 first:mt-0">
      <h3 className="text-[10.5px] font-semibold uppercase tracking-[0.06em] text-muted">{title}</h3>
      <div className="mt-2">{children}</div>
    </section>
  );
}

export function GuideDrawer({
  guide,
  open,
  onOpenChange,
  returnFocusRef,
  fallbackFocusRef,
}: {
  guide: GuideEntry;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  returnFocusRef?: React.RefObject<HTMLElement | null>;
  fallbackFocusRef?: React.RefObject<HTMLElement | null>;
}) {
  return (
    <DialogPrimitive.Root open={open} onOpenChange={onOpenChange}>
      <DialogPrimitive.Portal>
        <DialogPrimitive.Overlay className="fixed inset-0 z-50 bg-black/40 backdrop-blur-[2px] data-[state=open]:animate-in-fade" />
        <DialogPrimitive.Content
          onCloseAutoFocus={(event) => {
            // Two buttons can open this drawer, so Radix's single triggerRef is
            // always null. Take over the restore that Radix would otherwise
            // suppress (it calls preventDefault, then focuses the null trigger).
            event.preventDefault();
            const captured = returnFocusRef?.current;
            const target = captured?.isConnected ? captured : fallbackFocusRef?.current;
            target?.focus();
          }}
          className="fixed inset-y-0 right-0 z-50 flex w-[calc(100vw-2rem)] max-w-[420px] flex-col border-l border-border bg-elevated shadow-pop outline-none data-[state=open]:animate-slide-right"
        >
          <div className="flex items-start justify-between gap-3 border-b border-border px-5 py-4">
            <div className="min-w-0">
              <DialogPrimitive.Title className="text-[15px] font-semibold tracking-[-0.01em] text-foreground">
                How to use {guide.title}
              </DialogPrimitive.Title>
              <DialogPrimitive.Description className="mt-1 text-[12px] leading-relaxed text-muted">
                {guide.what}
              </DialogPrimitive.Description>
            </div>
            <DialogPrimitive.Close
              aria-label="Close guide"
              className="shrink-0 rounded-md p-1.5 text-muted transition-colors hover:bg-surface-2 hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/45 focus-visible:ring-offset-1 focus-visible:ring-offset-background"
            >
              <X className="size-4" aria-hidden="true" />
            </DialogPrimitive.Close>
          </div>

          <div className="flex-1 overflow-y-auto px-5 py-4">
            <Section title="How it works">
              <p className="text-[12.5px] leading-relaxed text-muted">{guide.how}</p>
            </Section>

            <Section title="Steps">
              <ol className="space-y-2.5">
                {guide.actions.map((action, index) => (
                  <li key={action.label} className="flex gap-2.5">
                    <span
                      aria-hidden="true"
                      className="mt-0.5 flex size-5 shrink-0 items-center justify-center rounded-full bg-brand-soft text-[10px] font-semibold text-brand"
                    >
                      {index + 1}
                    </span>
                    <span className="min-w-0">
                      <span className="block text-[12.5px] font-medium text-foreground">{action.label}</span>
                      {action.description ? (
                        <span className="mt-0.5 block text-[12px] leading-relaxed text-muted">
                          {action.description}
                        </span>
                      ) : null}
                    </span>
                  </li>
                ))}
              </ol>
            </Section>

            {guide.shortcuts?.length ? (
              <Section title="Shortcuts">
                <ul className="space-y-2">
                  {guide.shortcuts.map((shortcut) => (
                    <li key={`${shortcut.keys}-${shortcut.label}`} className="flex items-center justify-between gap-3">
                      <span className="text-[12px] text-muted">{shortcut.label}</span>
                      <KeyHint>{shortcut.keys}</KeyHint>
                    </li>
                  ))}
                </ul>
              </Section>
            ) : null}

            {guide.related?.length ? (
              <Section title="Related">
                <ul className="flex flex-wrap gap-1.5">
                  {guide.related.map((item) => (
                    <li key={item}>
                      <Badge tone="outline">{item}</Badge>
                    </li>
                  ))}
                </ul>
              </Section>
            ) : null}
          </div>
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}
