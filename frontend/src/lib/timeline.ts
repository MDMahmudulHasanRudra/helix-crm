import type { Activity, EmailRef } from "./types";

export type TimelineKind = "activity" | "email" | "note";
export type TimelineFilter = "all" | TimelineKind;

export interface TimelineItem {
  id: string;
  kind: TimelineKind;
  /** ISO timestamp, always valid. */
  at: string;
  title: string;
  body?: string | null;
  actor?: string | null;
  email?: EmailRef | null;
  activity?: Activity | null;
  direction?: "Inbound" | "Outbound" | null;
  status?: string | null;
}

export interface TimelineInput {
  activities: Activity[];
  emails: EmailRef[];
  notes?: Activity[];
}

// Emails sort ahead of their activity twins on an equal timestamp so the
// richer row wins the top slot; the id keeps the order fully deterministic.
const KIND_ORDER: Record<TimelineKind, number> = {
  email: 0,
  activity: 1,
  note: 2,
};

function normalizeSubject(subject: string | null | undefined): string {
  return (subject ?? "").trim().toLowerCase();
}

function isTimestamp(value: string | null | undefined): value is string {
  return typeof value === "string" && value.length > 0 && !Number.isNaN(Date.parse(value));
}

function activityTimestamp(activity: Activity): string | null {
  return isTimestamp(activity.createdAt) ? activity.createdAt : null;
}

function emailTimestamp(email: EmailRef): string | null {
  const candidate = email.receivedAt ?? email.sentAt ?? email.createdAt;
  return isTimestamp(candidate) ? candidate : null;
}

function directionOf(email: EmailRef): "Inbound" | "Outbound" | null {
  return email.direction === "Inbound" || email.direction === "Outbound"
    ? email.direction
    : null;
}

function compareItems(a: TimelineItem, b: TimelineItem): number {
  const byTime = Date.parse(b.at) - Date.parse(a.at);
  if (byTime !== 0) return byTime;

  const byKind = KIND_ORDER[a.kind] - KIND_ORDER[b.kind];
  if (byKind !== 0) return byKind;

  return a.id.localeCompare(b.id);
}

/**
 * Merges activities, notes and email messages into one newest-first stream.
 *
 * - A note is an `Activity` with `type === "Note"`; it may be passed in both
 *   `activities` and `notes` and is emitted once.
 * - An `Email` activity with a non-null `emailStatus` is the activity twin of an
 *   email row; it is dropped when a matching email subject exists (queued or
 *   failed mail with no row yet is kept).
 * - Emails are never dropped, and items without a resolvable timestamp are
 *   skipped.
 */
export function buildTimeline(input: TimelineInput): TimelineItem[] {
  const { activities, emails, notes = [] } = input;
  const emailSubjects = new Set(emails.map((email) => normalizeSubject(email.subject)));

  const seenActivities = new Set<string>();
  const items: TimelineItem[] = [];

  for (const activity of [...activities, ...notes]) {
    if (seenActivities.has(activity.id)) continue;
    seenActivities.add(activity.id);

    const isNote = activity.type === "Note";
    const isEmailTwin =
      activity.type === "Email" &&
      Boolean(activity.emailStatus) &&
      emailSubjects.has(normalizeSubject(activity.subject));

    if (isEmailTwin) continue;

    const at = activityTimestamp(activity);
    if (!at) continue;

    items.push({
      id: activity.id,
      kind: isNote ? "note" : "activity",
      at,
      title: activity.subject,
      body: activity.body ?? null,
      actor: activity.ownerName ?? null,
      email: null,
      activity,
      direction: null,
      status: activity.status,
    });
  }

  const seenEmails = new Set<string>();

  for (const email of emails) {
    if (seenEmails.has(email.id)) continue;
    seenEmails.add(email.id);

    const at = emailTimestamp(email);
    if (!at) continue;

    items.push({
      id: email.id,
      kind: "email",
      at,
      title: email.subject,
      body: null,
      actor: email.contactName ?? null,
      email,
      activity: null,
      direction: directionOf(email),
      status: email.status,
    });
  }

  return items.sort(compareItems);
}

export function filterTimeline(
  items: TimelineItem[],
  filter: TimelineFilter,
): TimelineItem[] {
  if (filter === "all") return items.slice();
  return items.filter((item) => item.kind === filter);
}
