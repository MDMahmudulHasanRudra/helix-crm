"use client";

import { useState } from "react";
import Link from "next/link";
import { Inbox, Mail, MessageSquare, StickyNote } from "lucide-react";
import { cn, formatDateTime, relativeTime } from "@/lib/utils";
import {
  filterTimeline,
  type TimelineFilter,
  type TimelineItem,
} from "@/lib/timeline";
import { EmptyState, SegmentedControl } from "@/components/ui/primitives";
import { ActivityIcon } from "@/components/shared/activity-feed";

const FILTERS: { value: TimelineFilter; label: string }[] = [
  { value: "all", label: "All" },
  { value: "activity", label: "Activity" },
  { value: "email", label: "Email" },
  { value: "note", label: "Note" },
];

function iconFor(item: TimelineItem) {
  if (item.kind === "email") {
    const inbound = item.direction === "Inbound";
    return (
      <span
        className={cn(
          "flex size-7 shrink-0 items-center justify-center rounded-lg border",
          inbound
            ? "border-info/20 bg-info-soft text-info"
            : "border-brand/20 bg-brand-soft text-brand",
        )}
      >
        {inbound ? <Inbox className="size-3.5" /> : <Mail className="size-3.5" />}
      </span>
    );
  }
  if (item.kind === "note") {
    return (
      <span className="flex size-7 shrink-0 items-center justify-center rounded-lg border border-border bg-surface-3 text-muted">
        <StickyNote className="size-3.5" />
      </span>
    );
  }
  return <ActivityIcon type={item.activity?.type ?? "Activity"} />;
}

function detailFor(item: TimelineItem): string | null {
  if (item.kind === "email" && item.email) {
    const from = item.email.fromAddress || "unknown sender";
    const to = item.email.toAddress || "unknown recipient";
    return `${from} → ${to}`;
  }
  if (item.kind === "activity" && item.body) return item.body;
  return null;
}

export function Timeline({
  items,
  emptyAction,
  className,
}: {
  items: TimelineItem[];
  emptyAction?: React.ReactNode;
  className?: string;
}) {
  const [filter, setFilter] = useState<TimelineFilter>("all");
  const visible = filterTimeline(items, filter);

  const counts: Record<TimelineFilter, number> = {
    all: items.length,
    activity: items.filter((item) => item.kind === "activity").length,
    email: items.filter((item) => item.kind === "email").length,
    note: items.filter((item) => item.kind === "note").length,
  };

  if (items.length === 0) {
    return (
      <EmptyState
        icon={<MessageSquare />}
        title="No conversations yet"
        description="Log a call or note, or email the client, and the whole story will collect here in one timeline."
        action={emptyAction}
        className={className}
      />
    );
  }

  return (
    <div className={className}>
      <div className="flex flex-wrap items-center justify-between gap-2 px-3 pt-3">
        <SegmentedControl
          size="sm"
          value={filter}
          onChange={setFilter}
          options={FILTERS.map((option) => ({
            value: option.value,
            label: (
              <span className="inline-flex items-center gap-1">
                {option.label}
                <span className="tabular-nums text-[10px] text-faint">{counts[option.value]}</span>
              </span>
            ),
          }))}
        />
      </div>

      {visible.length === 0 ? (
        <div className="px-4 py-8 text-center text-[12px] text-muted">
          No {filter === "all" ? "" : `${filter} `}items yet.
        </div>
      ) : (
        <ol className="mt-2 divide-y divide-border border-t border-border">
          {visible.map((item) => {
            const detail = detailFor(item);
            return (
              <li
                key={`${item.kind}:${item.id}`}
                className="flex items-start gap-2.5 px-4 py-3 transition-colors hover:bg-surface-2/40"
              >
                {iconFor(item)}
                <div className="min-w-0 flex-1">
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <div className="truncate text-[12.5px] font-medium text-foreground">
                        {item.title || "Untitled"}
                      </div>
                      {detail ? (
                        <p className="mt-0.5 line-clamp-2 break-words text-[11.5px] leading-snug text-muted">
                          {detail}
                        </p>
                      ) : null}
                    </div>
                    <time
                      dateTime={item.at}
                      title={formatDateTime(item.at)}
                      className="shrink-0 text-[10px] text-faint"
                    >
                      {relativeTime(item.at)}
                    </time>
                  </div>

                  <div className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-[10.5px] text-faint">
                    <span className="capitalize">{item.kind}</span>
                    {item.kind === "email" && item.direction ? (
                      <>
                        <span>·</span>
                        <span>{item.direction}</span>
                      </>
                    ) : null}
                    {item.actor ? (
                      <>
                        <span>·</span>
                        <span className="truncate">{item.actor}</span>
                      </>
                    ) : null}
                    {item.status ? (
                      <>
                        <span>·</span>
                        <span>{item.status}</span>
                      </>
                    ) : null}
                    {item.email?.ticketId ? (
                      <>
                        <span>·</span>
                        <Link
                          href={`/tickets/${item.email.ticketId}`}
                          className="text-muted hover:text-foreground"
                        >
                          {item.email.ticketNumber ?? "Ticket"}
                        </Link>
                      </>
                    ) : null}
                  </div>
                </div>
              </li>
            );
          })}
        </ol>
      )}
    </div>
  );
}
