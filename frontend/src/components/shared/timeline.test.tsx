// @vitest-environment jsdom

import { afterEach, describe, expect, it } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Timeline } from "./timeline";
import type { TimelineItem } from "@/lib/timeline";

afterEach(cleanup);

const items: TimelineItem[] = [
  {
    id: "email-1",
    kind: "email",
    at: "2026-01-03T10:00:00.000Z",
    title: "Kickoff notes",
    email: {
      id: "email-1",
      direction: "Outbound",
      status: "Sent",
      subject: "Kickoff notes",
      fromAddress: "team@helix.test",
      toAddress: "client@example.test",
      createdAt: "2026-01-03T10:00:00.000Z",
    },
    direction: "Outbound",
    status: "Sent",
  },
  {
    id: "activity-1",
    kind: "activity",
    at: "2026-01-02T10:00:00.000Z",
    title: "Discovery call",
    activity: {
      id: "activity-1",
      type: "Call",
      subject: "Discovery call",
      status: "Completed",
      priority: "Normal",
      relatedType: "Account",
      relatedId: "account-1",
      createdAt: "2026-01-02T10:00:00.000Z",
    },
  },
  {
    id: "note-1",
    kind: "note",
    at: "2026-01-01T10:00:00.000Z",
    title: "Renewal context",
  },
];

describe("Timeline", () => {
  it("renders every kind and narrows to a filter", async () => {
    const user = userEvent.setup();
    render(<Timeline items={items} />);

    expect(screen.getByText("Kickoff notes")).toBeTruthy();
    expect(screen.getByText("Discovery call")).toBeTruthy();
    expect(screen.getByText("Renewal context")).toBeTruthy();

    await user.click(screen.getByRole("button", { name: /^Email/ }));

    expect(screen.getByText("Kickoff notes")).toBeTruthy();
    expect(screen.queryByText("Discovery call")).toBeNull();
    expect(screen.queryByText("Renewal context")).toBeNull();
  });

  it("shows the teaching empty state with its action", () => {
    render(
      <Timeline
        items={[]}
        emptyAction={<button type="button">Log the first activity</button>}
      />,
    );

    expect(screen.getByText("No conversations yet")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Log the first activity" })).toBeTruthy();
  });
});
