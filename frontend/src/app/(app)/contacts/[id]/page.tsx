"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { RefreshCw, Users } from "lucide-react";
import { ApiError, useContact } from "@/lib/api";
import { ContactWorkspace } from "@/components/contacts/contact-workspace";
import { Button } from "@/components/ui/button";
import { EmptyState, Skeleton } from "@/components/ui/primitives";

export default function ContactDetailPage() {
  const params = useParams<{ id: string }>();
  const { data: contact, isLoading, error, mutate } = useContact(params.id);

  if (isLoading && !contact) return <DetailSkeleton />;

  if (error && !contact) {
    const notFound = error instanceof ApiError && error.status === 404;
    return (
      <div className="grid place-items-center py-24">
        {notFound ? (
          <EmptyState
            icon={<Users />}
            title="Contact not found"
            description="It may have been deleted, or you may not have access."
            action={
              <Button variant="primary" size="sm" asChild>
                <Link href="/contacts">Back to contacts</Link>
              </Button>
            }
          />
        ) : (
          <EmptyState
            icon={<RefreshCw />}
            title="We couldn’t load this contact"
            description={error instanceof Error ? error.message : "Please try again."}
            action={
              <Button variant="primary" size="sm" onClick={() => void mutate()}>
                <RefreshCw className="size-3.5" /> Try again
              </Button>
            }
          />
        )}
      </div>
    );
  }

  if (!contact) {
    return (
      <div className="grid place-items-center py-24">
        <EmptyState
          icon={<Users />}
          title="Contact not found"
          description="It may have been deleted, or you may not have access."
          action={
            <Button variant="primary" size="sm" asChild>
              <Link href="/contacts">Back to contacts</Link>
            </Button>
          }
        />
      </div>
    );
  }

  return <ContactWorkspace contact={contact} onRefresh={() => void mutate()} />;
}

function DetailSkeleton() {
  return (
    <div>
      <Skeleton className="h-4 w-40" />
      <div className="mt-4 flex items-center gap-3">
        <Skeleton className="size-14 rounded-full" />
        <div className="space-y-2">
          <Skeleton className="h-6 w-56" />
          <Skeleton className="h-4 w-72" />
        </div>
      </div>
      <div className="mt-4 grid grid-cols-2 gap-2.5 lg:grid-cols-4">
        {Array.from({ length: 4 }).map((_, index) => (
          <Skeleton key={index} className="h-[84px] rounded-xl" />
        ))}
      </div>
      <div className="mt-3 grid grid-cols-1 items-start gap-3 xl:grid-cols-[minmax(0,1fr)_320px]">
        <div className="rounded-xl border border-border bg-surface p-3 shadow-soft">
          <Skeleton className="h-7 w-full max-w-md rounded-lg" />
          <div className="mt-4 space-y-3">
            {Array.from({ length: 6 }).map((_, index) => (
              <Skeleton key={index} className="h-10 w-full rounded-lg" />
            ))}
          </div>
        </div>
        <div className="space-y-3">
          <Skeleton className="h-[260px] rounded-xl" />
          <Skeleton className="h-[200px] rounded-xl" />
        </div>
      </div>
    </div>
  );
}
