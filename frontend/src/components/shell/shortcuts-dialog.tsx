"use client";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogHeader,
} from "@/components/ui/dialog";
import { KeyHint } from "@/components/ui/primitives";

interface Shortcut {
  keys: string[];
  spoken: string;
  label: string;
}

const SHORTCUTS: Shortcut[] = [
  { keys: ["⌘", "K"], spoken: "Command K", label: "Open search" },
  { keys: ["⌘", ","], spoken: "Command comma", label: "Open settings" },
  { keys: ["/"], spoken: "Slash", label: "Open search" },
  { keys: ["?"], spoken: "Question mark", label: "Show keyboard shortcuts" },
  { keys: ["Esc"], spoken: "Escape", label: "Close dialogs" },
];

export function ShortcutsDialog({
  open,
  onOpenChange,
  returnFocusRef,
  fallbackFocusRef,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  returnFocusRef?: React.RefObject<HTMLElement | null>;
  fallbackFocusRef?: React.RefObject<HTMLElement | null>;
}) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent
        size="sm"
        onCloseAutoFocus={(event) => {
          // The sheet can be opened from the keyboard, so there is no Radix
          // trigger to restore. Hand focus back to the element that had it.
          if (!returnFocusRef && !fallbackFocusRef) return;
          event.preventDefault();
          const captured = returnFocusRef?.current;
          const target = captured?.isConnected ? captured : fallbackFocusRef?.current;
          target?.focus();
        }}
      >
        <DialogHeader
          title="Keyboard shortcuts"
          description="Move around Helix without leaving the keyboard."
        />
        <DialogBody>
          <ul className="space-y-1">
            {SHORTCUTS.map((shortcut) => (
              <li
                key={`${shortcut.spoken}-${shortcut.label}`}
                className="flex items-center justify-between gap-4 rounded-lg px-2 py-1.5 odd:bg-surface-2/40"
              >
                <span className="text-[12.5px] text-muted">{shortcut.label}</span>
                <span className="flex shrink-0 items-center gap-1">
                  <span className="sr-only">{shortcut.spoken}</span>
                  <span aria-hidden="true" className="flex items-center gap-1">
                    {shortcut.keys.map((key) => (
                      <KeyHint key={key}>{key}</KeyHint>
                    ))}
                  </span>
                </span>
              </li>
            ))}
          </ul>
        </DialogBody>
        <DialogFooter>
          <Button type="button" variant="outline" size="sm" onClick={() => onOpenChange(false)}>
            Close
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
