"use client";

import { useEffect, useRef, useState } from "react";
import { usePathname, useRouter } from "next/navigation";
import { useResetOn } from "@/lib/use-reset-on";
import { Sidebar } from "./sidebar";
import { Topbar } from "./topbar";
import { CommandPalette } from "./command-palette";
import { ShortcutsDialog } from "./shortcuts-dialog";
import { useWorkspace } from "./workspace-provider";

function activeElement(): HTMLElement | null {
  if (typeof document === "undefined") return null;
  const active = document.activeElement;
  return active instanceof HTMLElement && active !== document.body ? active : null;
}

export function AppShell({ children }: { children: React.ReactNode }) {
  const { me } = useWorkspace();
  const router = useRouter();
  const pathname = usePathname();
  const [sidebarOpen, setSidebarOpen] = useState(false);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [shortcutsOpen, setShortcutsOpen] = useState(false);
  const paletteOpenerRef = useRef<HTMLElement | null>(null);
  const shortcutsOpenerRef = useRef<HTMLElement | null>(null);

  // A navigation closes the mobile drawer. The sidebar's own cleanup listener
  // then restores focus to whatever opened it, so this only needs to flip the
  // state rather than chase the opener here.
  useResetOn(pathname, () => setSidebarOpen(false));

  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      const target = event.target as HTMLElement | null;
      const typing =
        target &&
        (target.tagName === "INPUT" ||
          target.tagName === "TEXTAREA" ||
          target.tagName === "SELECT" ||
          target.isContentEditable);

      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k") {
        event.preventDefault();
        if (!paletteOpen) paletteOpenerRef.current = activeElement();
        setPaletteOpen(!paletteOpen);
        return;
      }

      if ((event.metaKey || event.ctrlKey) && event.key === ",") {
        event.preventDefault();
        router.push("/settings");
        return;
      }

      if (!typing && event.key === "?" && !shortcutsOpen) {
        event.preventDefault();
        shortcutsOpenerRef.current = activeElement();
        setShortcutsOpen(true);
        return;
      }

      if (!typing && event.key === "/" && !event.metaKey && !event.ctrlKey) {
        event.preventDefault();
        paletteOpenerRef.current = activeElement();
        setPaletteOpen(true);
      }
    }

    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [router, paletteOpen, shortcutsOpen]);

  function openPalette() {
    paletteOpenerRef.current = activeElement();
    setPaletteOpen(true);
  }

  function openShortcutsFromPalette() {
    // The palette footer button unmounts with the palette, so return focus to
    // whatever opened the palette instead of the now-missing hint.
    shortcutsOpenerRef.current = paletteOpenerRef.current;
    setPaletteOpen(false);
    setShortcutsOpen(true);
  }

  return (
    <div className="flex h-dvh overflow-hidden bg-background">
      <Sidebar orgName={me.organization.name} open={sidebarOpen} onClose={() => setSidebarOpen(false)} />
      <div className="flex min-w-0 flex-1 flex-col">
        <Topbar onOpenSidebar={() => setSidebarOpen(true)} onOpenPalette={openPalette} />
        <main className="flex-1 overflow-y-auto">
          <div className="mx-auto w-full max-w-[1500px] px-4 py-5 lg:px-6">{children}</div>
        </main>
      </div>
      <CommandPalette
        open={paletteOpen}
        onOpenChange={setPaletteOpen}
        onOpenShortcuts={openShortcutsFromPalette}
      />
      <ShortcutsDialog
        open={shortcutsOpen}
        onOpenChange={setShortcutsOpen}
        returnFocusRef={shortcutsOpenerRef}
        fallbackFocusRef={paletteOpenerRef}
      />
    </div>
  );
}
