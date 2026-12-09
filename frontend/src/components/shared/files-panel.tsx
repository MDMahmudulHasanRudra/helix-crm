"use client";

import { useRef, useState } from "react";
import {
  Download,
  FileArchive,
  FileSpreadsheet,
  FileText,
  Image as ImageIcon,
  Loader2,
  Paperclip,
  Trash2,
  UploadCloud,
} from "lucide-react";
import { toast } from "sonner";
import { deleteAttachment, uploadAttachment } from "@/lib/api";
import { cn, formatBytes, formatDate } from "@/lib/utils";
import type { AttachmentRef } from "@/lib/types";
import { Button, IconButton } from "@/components/ui/button";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";

const ACCEPT =
  ".pdf,.png,.jpg,.jpeg,.gif,.webp,.svg,.doc,.docx,.xls,.xlsx,.csv,.txt,.md,.zip";

function FileIcon({ name, type }: { name: string; type: string }) {
  const extension = name.slice(name.lastIndexOf(".")).toLowerCase();
  if (type.startsWith("image/") || [".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg"].includes(extension)) {
    return <ImageIcon className="size-4" />;
  }
  if ([".xls", ".xlsx", ".csv"].includes(extension)) return <FileSpreadsheet className="size-4" />;
  if ([".zip"].includes(extension)) return <FileArchive className="size-4" />;
  return <FileText className="size-4" />;
}

export function FilesPanel({
  relatedType,
  relatedId,
  attachments,
  onChanged,
}: {
  relatedType: "Account" | "Contact";
  relatedId: string;
  attachments: AttachmentRef[];
  onChanged?: () => void;
}) {
  const inputRef = useRef<HTMLInputElement>(null);
  const [dragActive, setDragActive] = useState(false);
  const [uploading, setUploading] = useState<string[]>([]);
  const [pendingDelete, setPendingDelete] = useState<AttachmentRef | null>(null);
  const [deleting, setDeleting] = useState(false);

  async function addFiles(files: FileList | File[] | null) {
    const list = Array.from(files ?? []);
    if (!list.length) return;

    let uploaded = false;
    for (const file of list) {
      const key = `${file.name}:${file.size}:${file.lastModified}`;
      setUploading((current) => [...current, key]);
      try {
        await uploadAttachment(file, relatedType, relatedId);
        uploaded = true;
        toast.success(`${file.name} uploaded`);
      } catch (error) {
        toast.error(error instanceof Error ? error.message : `Unable to upload ${file.name}`);
      } finally {
        setUploading((current) => current.filter((item) => item !== key));
      }
    }

    if (uploaded) onChanged?.();
  }

  async function remove() {
    if (!pendingDelete) return;
    setDeleting(true);
    try {
      await deleteAttachment(pendingDelete.id);
      toast.success(`${pendingDelete.fileName} deleted`);
      setPendingDelete(null);
      onChanged?.();
    } catch (error) {
      toast.error(error instanceof Error ? error.message : "Unable to delete file");
    } finally {
      setDeleting(false);
    }
  }

  return (
    <div>
      <div
        onDragOver={(event) => {
          event.preventDefault();
          setDragActive(true);
        }}
        onDragLeave={() => setDragActive(false)}
        onDrop={(event) => {
          event.preventDefault();
          setDragActive(false);
          void addFiles(event.dataTransfer.files);
        }}
        className={cn(
          "m-3 rounded-xl border border-dashed p-4 transition-colors",
          dragActive ? "border-brand bg-brand-soft" : "border-border-strong bg-surface-2/40",
        )}
      >
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex min-w-0 items-start gap-2.5">
            <span className="flex size-8 shrink-0 items-center justify-center rounded-lg border border-border bg-surface text-muted">
              <UploadCloud className="size-4" />
            </span>
            <div className="min-w-0">
              <p className="text-[12.5px] font-medium text-foreground">
                Drop proposals, contracts or screenshots here
              </p>
              <p className="text-[11px] text-muted">
                PDF, images, Office files, CSV, text or zip. Up to 20 MB each.
              </p>
            </div>
          </div>
          <div className="flex items-center gap-2">
            <input
              ref={inputRef}
              type="file"
              multiple
              accept={ACCEPT}
              className="hidden"
              onChange={(event) => {
                void addFiles(event.target.files);
                event.target.value = "";
              }}
            />
            <Button
              type="button"
              size="sm"
              variant="secondary"
              onClick={() => inputRef.current?.click()}
              loading={uploading.length > 0}
            >
              <Paperclip className="size-3.5" /> Choose file
            </Button>
          </div>
        </div>

        {uploading.length ? (
          <ul className="mt-3 space-y-1.5 border-t border-border pt-3">
            {uploading.map((key) => (
              <li key={key} className="flex items-center gap-2 text-[11.5px] text-muted">
                <Loader2 className="size-3.5 animate-spin" />
                Uploading {key.split(":")[0]}…
              </li>
            ))}
          </ul>
        ) : null}
      </div>

      {attachments.length ? (
        <ul className="divide-y divide-border border-t border-border">
          {attachments.map((attachment) => (
            <li
              key={attachment.id}
              className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/40"
            >
              <span className="flex size-8 shrink-0 items-center justify-center rounded-lg border border-border bg-surface-2 text-muted">
                <FileIcon name={attachment.fileName} type={attachment.contentType} />
              </span>
              <div className="min-w-0 flex-1">
                <div className="truncate text-[12.5px] font-medium text-foreground">
                  {attachment.fileName}
                </div>
                <div className="truncate text-[10.5px] text-muted">
                  {formatBytes(attachment.sizeBytes)} · {formatDate(attachment.createdAt)}
                  {attachment.uploadedByName ? ` · ${attachment.uploadedByName}` : ""}
                </div>
              </div>
              <a
                href={`/api/v1/attachments/${attachment.id}/download`}
                aria-label={`Download ${attachment.fileName}`}
                className="inline-flex size-7 items-center justify-center rounded-md text-muted transition-colors hover:bg-surface-2 hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/45"
              >
                <Download className="size-3.5" />
              </a>
              <IconButton
                type="button"
                size="icon-sm"
                aria-label={`Delete ${attachment.fileName}`}
                className="hover:text-danger"
                onClick={() => setPendingDelete(attachment)}
              >
                <Trash2 className="size-3.5" />
              </IconButton>
            </li>
          ))}
        </ul>
      ) : (
        <div className="flex flex-col items-center justify-center px-6 py-10 text-center">
          <div className="mb-3 flex size-10 items-center justify-center rounded-xl border border-border bg-surface-2 text-muted">
            <Paperclip className="size-4" />
          </div>
          <h3 className="text-[13px] font-semibold text-foreground">No files yet</h3>
          <p className="mt-1 max-w-sm text-[12px] leading-relaxed text-muted">
            Keep the paperwork with the relationship: proposals, signed contracts and screenshots all live here.
          </p>
        </div>
      )}

      <ConfirmDialog
        open={pendingDelete !== null}
        onOpenChange={(open) => {
          if (!open) setPendingDelete(null);
        }}
        title={`Delete ${pendingDelete?.fileName ?? "file"}?`}
        description="The file will be removed from this record."
        loading={deleting}
        onConfirm={remove}
      />
    </div>
  );
}
