"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import { Cable, ChevronDown, Inbox, Search, Users, X } from "lucide-react";
import { cn } from "@/lib/utils";
import { Badge } from "@/components/ui/primitives";
import { useModules } from "@/lib/api";
import {
  filterNav,
  NAV_SECTIONS,
  navItemForPath,
  SETTINGS_ITEM,
} from "@/lib/navigation";
import { useWorkspace } from "./workspace-provider";

const COLLAPSED_STORAGE_KEY = "helix-nav-collapsed";

function readCollapsedSections(): Record<string, boolean> {
  try {
    const raw = localStorage.getItem(COLLAPSED_STORAGE_KEY);
    if (!raw) return {};
    const parsed: unknown = JSON.parse(raw);
    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) return {};
    const collapsed: Record<string, boolean> = {};
    for (const [label, value] of Object.entries(parsed as Record<string, unknown>)) {
      if (typeof value === "boolean") collapsed[label] = value;
    }
    return collapsed;
  } catch {
    // storage unavailable (private mode / blocked cookies) — sections stay expanded
    return {};
  }
}

export function Sidebar({
  orgName,
  open,
  onClose,
}: {
  orgName: string;
  open: boolean;
  onClose: () => void;
}) {
  const pathname = usePathname();
  const { me, users } = useWorkspace();
  const { data: modulesData } = useModules();
  const [filter, setFilter] = useState("");
  const [collapsed, setCollapsed] = useState<Record<string, boolean>>({});
  const drawerRef = useRef<HTMLDivElement>(null);
  const returnFocusRef = useRef<HTMLElement | null>(null);
  const onCloseRef = useRef(onClose);

  useEffect(() => {
    onCloseRef.current = onClose;
  }, [onClose]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- read persisted collapse state after mount to avoid a hydration mismatch
    setCollapsed(readCollapsedSections());
  }, []);

  // Mobile drawer: move focus in, trap Tab, close on Escape, and return focus
  // to whatever opened the drawer.
  useEffect(() => {
    if (!open) return;
    returnFocusRef.current =
      document.activeElement instanceof HTMLElement ? document.activeElement : null;

    const panel = drawerRef.current;
    const focusableSelector =
      'a[href], button:not([disabled]), input:not([disabled]), [tabindex]:not([tabindex="-1"])';
    panel?.querySelector<HTMLElement>(focusableSelector)?.focus();

    function onKeyDown(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.preventDefault();
        onCloseRef.current();
        return;
      }
      if (event.key !== "Tab" || !panel) return;

      const items = Array.from(panel.querySelectorAll<HTMLElement>(focusableSelector));
      if (items.length === 0) return;
      const first = items[0];
      const last = items[items.length - 1];

      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first.focus();
      }
    }

    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    document.addEventListener("keydown", onKeyDown);

    return () => {
      document.removeEventListener("keydown", onKeyDown);
      document.body.style.overflow = previousOverflow;
      const target = returnFocusRef.current;
      if (target?.isConnected) target.focus();
    };
  }, [open]);

  const enabled = useMemo<Record<string, boolean>>(
    () =>
      Object.fromEntries(
        (modulesData?.modules ?? []).map((module) => [module.key, module.isEnabled] as const),
      ),
    [modulesData],
  );

  const sections = useMemo(
    () => filterNav(NAV_SECTIONS, { role: me.user.role, enabled }),
    [me.user.role, enabled],
  );

  const term = filter.trim().toLowerCase();
  const visibleSections = useMemo(() => {
    if (!term) return sections;
    return sections
      .map((section) => ({
        ...section,
        items: section.items.filter((item) => item.label.toLowerCase().includes(term)),
      }))
      .filter((section) => section.items.length > 0);
  }, [sections, term]);

  const activeItem = navItemForPath(pathname);
  const settingsActive = activeItem?.href === SETTINGS_ITEM.href;
  const SettingsIcon = SETTINGS_ITEM.icon;

  function toggleSection(label: string, defaultOpen: boolean) {
    setCollapsed((current) => {
      const isCollapsed = current[label] ?? !defaultOpen;
      const next = { ...current, [label]: !isCollapsed };
      try {
        localStorage.setItem(COLLAPSED_STORAGE_KEY, JSON.stringify(next));
      } catch {
        // storage unavailable — the collapse still applies for this session
      }
      return next;
    });
  }

  const content = (
    <div className="flex h-full w-[236px] flex-col border-r border-border bg-sidebar">
      <div className="flex h-14 items-center justify-between px-3">
        <Link href="/dashboard" onClick={onClose} className="flex min-w-0 items-center gap-2.5 rounded-lg px-1 py-1">
          <span className="relative flex size-7 shrink-0 items-center justify-center overflow-hidden rounded-[8px] bg-brand text-brand-foreground shadow-soft">
            <Cable className="size-4" strokeWidth={2.2} />
          </span>
          <span className="min-w-0">
            <span className="block truncate text-[13px] font-semibold leading-tight tracking-[-0.01em] text-foreground">
              {orgName}
            </span>
            <span className="block text-[10px] leading-tight text-faint">Helix CRM</span>
          </span>
          <ChevronDown className="ml-auto size-3 shrink-0 text-faint" />
        </Link>
        <button
          type="button"
          onClick={onClose}
          className="rounded-md p-1.5 text-muted hover:bg-surface-2 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/45 lg:hidden"
          aria-label="Close navigation"
        >
          <X className="size-4" />
        </button>
      </div>

      <div className="px-2 pb-1 pt-1">
        <div className="relative">
          <Search className="pointer-events-none absolute left-2 top-1/2 size-3.5 -translate-y-1/2 text-faint" />
          <input
            type="text"
            value={filter}
            onChange={(event) => setFilter(event.target.value)}
            placeholder="Filter navigation…"
            aria-label="Filter navigation"
            className="h-8 w-full rounded-md border border-border bg-surface pl-7 pr-7 text-[12px] text-foreground outline-none placeholder:text-faint focus-visible:border-border-strong focus-visible:ring-2 focus-visible:ring-ring/30"
          />
          {filter ? (
            <button
              type="button"
              onClick={() => setFilter("")}
              aria-label="Clear navigation filter"
              className="absolute right-1 top-1/2 -translate-y-1/2 rounded p-1 text-faint hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/45"
            >
              <X className="size-3" />
            </button>
          ) : null}
        </div>
      </div>

      <nav aria-label="Primary" className="flex flex-1 flex-col gap-4 overflow-y-auto px-2 py-2">
        {visibleSections.map((section, sectionIndex) => {
          const sectionCollapsed =
            !term && (collapsed[section.label] ?? !(section.defaultOpen ?? true));
          const listId = `nav-section-${sectionIndex}`;
          return (
            <div key={section.label}>
              <button
                type="button"
                onClick={() => toggleSection(section.label, section.defaultOpen ?? true)}
                aria-expanded={!sectionCollapsed}
                aria-controls={listId}
                disabled={!!term}
                className={cn(
                  "flex w-full items-center justify-between rounded-md px-2 pb-1.5 text-[10px] font-semibold uppercase tracking-[0.08em] text-faint transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/40",
                  term ? "opacity-50 cursor-not-allowed" : "hover:text-muted",
                )}
              >
                {section.label}
                <ChevronDown
                  aria-hidden="true"
                  className={cn(
                    "size-3 transition-transform motion-reduce:transition-none",
                    sectionCollapsed && "-rotate-90",
                  )}
                />
              </button>
              {sectionCollapsed ? (
                // Always render the active item so aria-current="page" stays in the tree
                section.items
                  .filter((item) => activeItem?.href === item.href)
                  .map((item) => {
                    const active = activeItem?.href === item.href;
                    const Icon = item.icon;
                    return (
                      <Link
                        key={item.href}
                        href={item.href}
                        onClick={onClose}
                        aria-current={active ? "page" : undefined}
                        className={cn(
                          "group relative flex h-8 items-center gap-2.5 rounded-md px-2 text-[13px] font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/40",
                          active
                            ? "bg-sidebar-active text-foreground"
                            : "text-muted hover:bg-sidebar-active/60 hover:text-foreground",
                        )}
                      >
                        <Icon
                          aria-hidden="true"
                          className={cn(
                            "size-[15px] shrink-0",
                            active ? "text-brand" : "text-faint group-hover:text-muted",
                          )}
                          strokeWidth={1.9}
                        />
                        <span className="truncate">{item.label}</span>
                      </Link>
                    );
                  })
              ) : (
                <div id={listId} className="space-y-0.5">
                  {section.items.map((item) => {
                    const active = activeItem?.href === item.href;
                    const Icon = item.icon;
                    return (
                      <Link
                        key={item.href}
                        href={item.href}
                        onClick={onClose}
                        aria-current={active ? "page" : undefined}
                        className={cn(
                          "group relative flex h-8 items-center gap-2.5 rounded-md px-2 text-[13px] font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/40",
                          active
                            ? "bg-sidebar-active text-foreground"
                            : "text-muted hover:bg-sidebar-active/60 hover:text-foreground",
                        )}
                      >
                        <Icon
                          aria-hidden="true"
                          className={cn(
                            "size-[15px] shrink-0",
                            active ? "text-brand" : "text-faint group-hover:text-muted",
                          )}
                          strokeWidth={1.9}
                        />
                        <span className="truncate">{item.label}</span>
                      </Link>
                    );
                  })}
                </div>
              )}
            </div>
          );
        })}
        {visibleSections.length === 0 ? (
          <p className="px-2 py-2 text-[11.5px] text-muted">No pages match “{filter.trim()}”.</p>
        ) : null}
      </nav>

      <div className="border-t border-border p-2">
        {enabled.tickets !== false && (
          <div className="mb-2 rounded-lg border border-brand/15 bg-brand-soft p-2.5">
            <div className="flex items-center gap-1.5 text-[11px] font-semibold text-brand">
              <Inbox className="size-3.5" />
              Shared inbox
            </div>
            <p className="mt-1 text-[10.5px] leading-snug text-muted">
              Every customer conversation in one place.
            </p>
            <Link
              href="/tickets"
              onClick={onClose}
              className="mt-2 inline-flex h-6 items-center rounded-md bg-brand px-2 text-[10.5px] font-medium text-brand-foreground hover:bg-brand-hover focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/45"
            >
              Open inbox
            </Link>
          </div>
        )}
        <Link
          href={SETTINGS_ITEM.href}
          onClick={onClose}
          aria-current={settingsActive ? "page" : undefined}
          className={cn(
            "flex h-8 items-center gap-2.5 rounded-md px-2 text-[13px] font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/40",
            settingsActive
              ? "bg-sidebar-active text-foreground"
              : "text-muted hover:bg-sidebar-active/60 hover:text-foreground",
          )}
        >
          <SettingsIcon className="size-[15px] text-faint" strokeWidth={1.9} aria-hidden="true" />
          {SETTINGS_ITEM.label}
          <Badge tone="outline" className="ml-auto h-4 px-1.5 text-[9px]">
            ⌘,
          </Badge>
        </Link>
        <div className="mt-1 flex h-8 items-center gap-2.5 rounded-md px-2 text-[13px] font-medium text-muted">
          <Users className="size-[15px] text-faint" strokeWidth={1.9} aria-hidden="true" />
          <span>
            {users.length} teammate{users.length === 1 ? "" : "s"}
          </span>
        </div>
      </div>
    </div>
  );

  return (
    <>
      <aside className="hidden lg:flex">{content}</aside>
      {open ? (
        <div className="fixed inset-0 z-50 flex lg:hidden">
          <div
            className="absolute inset-0 bg-black/50 animate-in-fade"
            onClick={onClose}
            aria-hidden="true"
          />
          <div
            ref={drawerRef}
            role="dialog"
            aria-modal="true"
            aria-label="Navigation"
            className="relative animate-slide-right"
          >
            {content}
          </div>
        </div>
      ) : null}
    </>
  );
}
