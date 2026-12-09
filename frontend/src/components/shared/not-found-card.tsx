import Link from "next/link";
import { cn } from "@/lib/utils";

/**
 * One 404 card shared by the root and in-app not-found routes.
 *
 * `fullScreen` is only for the root route, which renders outside the app shell
 * and has no surrounding layout to size against.
 */
export function NotFoundCard({
  fullScreen = false,
  showSignIn = false,
}: {
  fullScreen?: boolean;
  showSignIn?: boolean;
}) {
  return (
    <div
      className={cn(
        "grid place-items-center px-6 py-10",
        fullScreen ? "min-h-dvh bg-background" : "min-h-[60vh]",
      )}
    >
      <div className="w-full max-w-sm rounded-xl border border-border bg-surface p-6 text-center shadow-soft">
        <p className="text-[11px] font-medium uppercase tracking-[0.04em] text-muted">404</p>
        <h1 className="mt-1 text-lg font-semibold text-foreground">Page not found</h1>
        <p className="mt-2 text-[13px] leading-relaxed text-muted">
          The page you’re looking for doesn’t exist or may have been moved.
        </p>
        <div
          className={cn(
            "mt-4 flex items-center gap-2",
            showSignIn ? "flex-col" : "justify-center",
          )}
        >
          <Link
            href="/dashboard"
            className="inline-flex h-9 w-full items-center justify-center rounded-lg bg-brand px-4 text-[13px] font-medium text-brand-foreground transition-colors hover:bg-brand-hover focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
          >
            Back to dashboard
          </Link>
          {showSignIn ? (
            <Link
              href="/login"
              className="inline-flex h-9 w-full items-center justify-center rounded-lg border border-border bg-surface px-4 text-[13px] font-medium text-foreground transition-colors hover:bg-surface-2 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
            >
              Sign in
            </Link>
          ) : null}
        </div>
      </div>
    </div>
  );
}
