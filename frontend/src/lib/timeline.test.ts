import { describe, expect, it } from "vitest";
import { buildTimeline, filterTimeline } from "./timeline";
import type { Activity, EmailRef } from "./types";

function activity(overrides: Partial<Activity> = {}): Activity {
  return {
    id: "activity-1",
    type: "Call",
    subject: "Called the client",
    status: "Completed",
    priority: "Normal",
    relatedType: "Account",
    relatedId: "account-1",
    createdAt: "2026-01-01T10:00:00.000Z",
    ...overrides,
  };
}

function email(overrides: Partial<EmailRef> = {}): EmailRef {
  return {
    id: "email-1",
    direction: "Outbound",
    status: "Sent",
    subject: "Kickoff notes",
    fromAddress: "team@helix.test",
    toAddress: "client@example.test",
    createdAt: "2026-01-01T10:00:00.000Z",
    ...overrides,
  };
}

describe("buildTimeline", () => {
  it("orders mixed kinds newest-first", () => {
    const items = buildTimeline({
      activities: [
        activity({ id: "a-old", createdAt: "2026-01-01T08:00:00.000Z" }),
        activity({ id: "a-new", createdAt: "2026-01-03T08:00:00.000Z" }),
      ],
      emails: [email({ id: "e-mid", createdAt: "2026-01-02T08:00:00.000Z" })],
      notes: [activity({ id: "n-newest", type: "Note", createdAt: "2026-01-04T08:00:00.000Z" })],
    });

    expect(items.map((item) => item.id)).toEqual(["n-newest", "a-new", "e-mid", "a-old"]);
  });

  it("emits a note once when it is passed in both activities and notes", () => {
    const note = activity({ id: "note-1", type: "Note", subject: "Renewal context" });

    const items = buildTimeline({ activities: [note], emails: [], notes: [note] });

    expect(items).toHaveLength(1);
    expect(items[0]).toMatchObject({ id: "note-1", kind: "note", title: "Renewal context" });
  });

  it("drops the activity twin of an email when subjects match", () => {
    const twin = activity({
      id: "activity-twin",
      type: "Email",
      subject: "  Kickoff Notes ",
      emailStatus: "Sent",
    });
    const message = email({ id: "email-1", subject: "kickoff notes" });

    const items = buildTimeline({ activities: [twin], emails: [message] });

    expect(items.map((item) => item.id)).toEqual(["email-1"]);
    expect(items[0].kind).toBe("email");
  });

  it("keeps an email activity that has no matching email row", () => {
    const queued = activity({
      id: "activity-queued",
      type: "Email",
      subject: "Still queued",
      emailStatus: "Queued",
    });

    const items = buildTimeline({ activities: [queued], emails: [] });

    expect(items.map((item) => item.id)).toEqual(["activity-queued"]);
    expect(items[0].kind).toBe("activity");
  });

  it("skips items whose timestamp cannot be resolved", () => {
    const items = buildTimeline({
      activities: [
        activity({ id: "valid", createdAt: "2026-01-01T10:00:00.000Z" }),
        activity({ id: "invalid", createdAt: "not-a-date" }),
      ],
      emails: [
        email({ id: "fallback", createdAt: "2026-01-02T10:00:00.000Z", sentAt: null }),
        email({ id: "missing", createdAt: "", sentAt: null, receivedAt: null }),
      ],
    });

    expect(items.map((item) => item.id)).toEqual(["fallback", "valid"]);
    for (const item of items) expect(Number.isNaN(Date.parse(item.at))).toBe(false);
  });

  it("falls back to sentAt when receivedAt is missing", () => {
    const items = buildTimeline({
      activities: [],
      emails: [
        email({
          id: "email-1",
          createdAt: "2026-01-01T10:00:00.000Z",
          sentAt: "2026-01-05T10:00:00.000Z",
          receivedAt: null,
        }),
      ],
    });

    expect(items[0].at).toBe("2026-01-05T10:00:00.000Z");
  });

  it("does not mutate its inputs", () => {
    const activities = [
      activity({ id: "a-old", createdAt: "2026-01-01T08:00:00.000Z" }),
      activity({ id: "note-1", type: "Note", createdAt: "2026-01-02T08:00:00.000Z" }),
    ];
    const emails = [email({ id: "e-1", createdAt: "2026-01-03T08:00:00.000Z" })];
    const notes = [activities[1]];
    const before = structuredClone({ activities, emails, notes });
    Object.freeze(activities);
    Object.freeze(emails);
    Object.freeze(notes);

    buildTimeline({ activities, emails, notes });

    expect({ activities, emails, notes }).toEqual(before);
    expect(activities.map((item) => item.id)).toEqual(["a-old", "note-1"]);
  });
});

describe("filterTimeline", () => {
  const items = buildTimeline({
    activities: [
      activity({ id: "activity-1", createdAt: "2026-01-01T10:00:00.000Z" }),
      activity({ id: "note-1", type: "Note", createdAt: "2026-01-02T10:00:00.000Z" }),
    ],
    emails: [email({ id: "email-1", createdAt: "2026-01-03T10:00:00.000Z" })],
  });

  it("returns everything for the all filter", () => {
    expect(filterTimeline(items, "all")).toHaveLength(3);
  });

  it.each([
    ["activity", ["activity-1"]],
    ["email", ["email-1"]],
    ["note", ["note-1"]],
  ] as const)("returns only %s items", (filter, expectedIds) => {
    expect(filterTimeline(items, filter).map((item) => item.id)).toEqual(expectedIds);
  });
});
