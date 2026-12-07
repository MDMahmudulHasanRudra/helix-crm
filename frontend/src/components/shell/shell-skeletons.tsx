import { Skeleton } from "@/components/ui/primitives";

/**
 * Full-workspace loading placeholder. Shared by the workspace provider (while
 * the current user resolves) and the authenticated route group's loading UI.
 */
export function ShellSkeleton() {
  return (
    <div className="flex h-dvh w-full">
      <div className="hidden w-[236px] flex-col gap-3 border-r border-border bg-sidebar p-4 lg:flex">
        <Skeleton className="h-8 w-40" />
        <div className="mt-4 space-y-2">
          {Array.from({ length: 8 }).map((_, index) => (
            <Skeleton key={index} className="h-7 w-full" />
          ))}
        </div>
      </div>
      <div className="flex flex-1 flex-col">
        <div className="flex h-14 items-center justify-between border-b border-border px-5">
          <Skeleton className="h-8 w-64" />
          <Skeleton className="h-8 w-24" />
        </div>
        <div className="space-y-4 p-6">
          <Skeleton className="h-8 w-52" />
          <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
            {Array.from({ length: 4 }).map((_, index) => (
              <Skeleton key={index} className="h-24 w-full" />
            ))}
          </div>
          <Skeleton className="h-72 w-full" />
        </div>
      </div>
    </div>
  );
}
