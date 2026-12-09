"use client";

import { useState } from "react";
import { Pencil, Plus, StickyNote, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { useSWRConfig } from "swr";
import { mutate as apiMutate, useActivities } from "@/lib/api";
import { relativeTime } from "@/lib/utils";
import type { Activity } from "@/lib/types";
import { Button, IconButton } from "@/components/ui/button";
import { EmptyState, Skeleton } from "@/components/ui/primitives";
import { ActivityDialog } from "@/components/shared/activity-dialog";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";

function noteBody(note: Activity) {
  const body = (note.body ?? "").trim();
  if (!body) return null;
  const [firstLine, ...rest] = body.split(/\r?\n/);
  if (firstLine.trim() === note.subject.trim()) {
    return rest.join("\n").trim() || null;
  }
  return body;
}

export function NotesPanel({
  relatedType,
  relatedId,
  relatedName,
}: {
  relatedType: "Account" | "Contact";
  relatedId: string;
  relatedName: string;
}) {
  const { mutate: revalidate } = useSWRConfig();
  const { data, isLoading, mutate: refresh } = useActivities({
    type: "Note",
    relatedType,
    relatedId,
    pageSize: 200,
  });
  const [addOpen, setAddOpen] = useState(false);
  const [editing, setEditing] = useState<Activity | null>(null);
  const [pendingDelete, setPendingDelete] = useState<Activity | null>(null);
  const [deleting, setDeleting] = useState(false);

  const notes = data?.items ?? [];

  async function revalidateRelated() {
    await revalidate(
      (key) =>
        typeof key === "string" &&
        (key.startsWith("/activities") ||
          key.startsWith("/dashboard") ||
          key.includes(relatedId)),
    );
  }

  async function remove() {
    if (!pendingDelete) return;
    setDeleting(true);
    try {
      await apiMutate(`/activities/${pendingDelete.id}`, "DELETE");
      await revalidateRelated();
      toast.success("Note deleted");
      setPendingDelete(null);
    } catch (error) {
      toast.error(error instanceof Error ? error.message : "Unable to delete note");
    } finally {
      setDeleting(false);
    }
  }

  function saved() {
    setEditing(null);
    void refresh();
    void revalidateRelated();
  }

  return (
    <div>
      <div className="flex items-center justify-between gap-3 px-4 py-2.5">
        <span className="text-[11.5px] text-muted">
          {notes.length ? `${notes.length} note${notes.length === 1 ? "" : "s"}` : "Shared context for the team"}
        </span>
        <Button size="xs" variant="secondary" onClick={() => setAddOpen(true)}>
          <Plus className="size-3" /> Add note
        </Button>
      </div>

      {isLoading && !data ? (
        <div className="space-y-2 border-t border-border p-4">
          {Array.from({ length: 3 }).map((_, index) => (
            <Skeleton key={index} className="h-16 w-full rounded-lg" />
          ))}
        </div>
      ) : notes.length ? (
        <ul className="divide-y divide-border border-t border-border">
          {notes.map((note) => {
            const body = noteBody(note);
            return (
              <li key={note.id} className="group px-4 py-3 transition-colors hover:bg-surface-2/40">
                <div className="flex items-start justify-between gap-3">
                  <div className="min-w-0">
                    <div className="flex items-center gap-1.5">
                      <StickyNote className="size-3.5 shrink-0 text-muted" />
                      <h3 className="truncate text-[12.5px] font-medium text-foreground">{note.subject}</h3>
                    </div>
                    {body ? (
                      <p className="mt-1 whitespace-pre-line break-words text-[11.5px] leading-relaxed text-muted">
                        {body}
                      </p>
                    ) : null}
                    <div className="mt-1 flex flex-wrap items-center gap-x-2 text-[10.5px] text-faint">
                      <span>{note.ownerName ?? "Unassigned"}</span>
                      <span>·</span>
                      <time dateTime={note.createdAt}>{relativeTime(note.createdAt)}</time>
                    </div>
                  </div>
                  <div className="flex shrink-0 items-center gap-0.5 opacity-0 transition-opacity focus-within:opacity-100 group-hover:opacity-100">
                    <IconButton
                      type="button"
                      size="icon-sm"
                      aria-label={`Edit note ${note.subject}`}
                      onClick={() => setEditing(note)}
                    >
                      <Pencil className="size-3.5" />
                    </IconButton>
                    <IconButton
                      type="button"
                      size="icon-sm"
                      aria-label={`Delete note ${note.subject}`}
                      className="hover:text-danger"
                      onClick={() => setPendingDelete(note)}
                    >
                      <Trash2 className="size-3.5" />
                    </IconButton>
                  </div>
                </div>
              </li>
            );
          })}
        </ul>
      ) : (
        <EmptyState
          icon={<StickyNote />}
          title="No notes yet"
          description="Capture decisions, context or renewal details that should stay with this relationship."
          action={
            <Button size="xs" variant="primary" onClick={() => setAddOpen(true)}>
              <Plus className="size-3" /> Add the first note
            </Button>
          }
        />
      )}

      <ActivityDialog
        open={addOpen}
        onOpenChange={setAddOpen}
        relatedType={relatedType}
        relatedId={relatedId}
        relatedName={relatedName}
        defaultType="Note"
        onSaved={saved}
      />
      <ActivityDialog
        open={editing !== null}
        onOpenChange={(open) => {
          if (!open) setEditing(null);
        }}
        activity={editing}
        relatedType={relatedType}
        relatedId={relatedId}
        relatedName={relatedName}
        defaultType="Note"
        onSaved={saved}
      />
      <ConfirmDialog
        open={pendingDelete !== null}
        onOpenChange={(open) => {
          if (!open) setPendingDelete(null);
        }}
        title="Delete this note?"
        description="The note will be removed from the timeline for everyone."
        loading={deleting}
        onConfirm={remove}
      />
    </div>
  );
}
