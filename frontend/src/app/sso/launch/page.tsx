"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Cable, LockKeyhole, Mail, TriangleAlert } from "lucide-react";
import { api, ApiError, linkHostCode, redeemHostCode } from "@/lib/api";
import { Button } from "@/components/ui/button";
import { Field, Input } from "@/components/ui/fields";
import { rememberHostSignIn } from "@/lib/hostSignIn";
import type { HostSignIn, Me } from "@/lib/types";

type State =
  | { kind: "working" }
  | { kind: "link"; code: string; info: HostSignIn }
  | { kind: "error"; message: string };

class MissingCodeError extends Error {}

function describe(cause: unknown, fallback: string): string {
  if (cause instanceof ApiError) return cause.message;
  if (cause instanceof TypeError) return "The CRM could not be reached. Check your connection and open it again.";
  return fallback;
}

/**
 * Where the host platform sends the browser with a one-time code in the address fragment. The code is read
 * once and removed from the address before anything else happens. A sign-in code becomes the normal session;
 * a link code asks the person to sign in to the CRM once, which links their host account to this CRM account
 * for this workspace only. Nobody is created here.
 */
export default function HostLaunchPage() {
  const router = useRouter();
  const started = useRef(false);
  const [state, setState] = useState<State>({ kind: "working" });
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  useEffect(() => {
    document.title = "Signing in · Helix CRM";
    if (started.current) return;
    started.current = true;

    const code = new URLSearchParams(window.location.hash.slice(1)).get("code");
    window.history.replaceState(null, "", "/sso/launch");
    // A missing code is handled in the promise chain below, so no state is set synchronously in the effect.
    const attempt = code ? redeemHostCode(code) : Promise.reject(new MissingCodeError());
    attempt
      .then((info) => {
        rememberHostSignIn(info.hostSignInUrl, info.hostName);
        if (info.signedIn) {
          router.replace(info.returnPath || "/dashboard");
          router.refresh();
        } else if (info.linkRequired && code) {
          setState({ kind: "link", code, info });
        } else {
          setState({ kind: "error", message: "The CRM could not sign you in. Open it again from your platform." });
        }
      })
      .catch((cause: unknown) =>
        setState({
          kind: "error",
          message:
            cause instanceof MissingCodeError
              ? "This sign-in link is incomplete. Open the CRM again from your platform."
              : describe(cause, "The CRM could not sign you in."),
        }),
      );
  }, [router]);

  async function onLink(event: React.FormEvent) {
    event.preventDefault();
    if (state.kind !== "link") return;
    setBusy(true);
    setFormError(null);
    try {
      // The password sign-in is only the proof of who the person is; the link is then made for that account.
      await api<Me>("/auth/login", { method: "POST", body: { email, password }, redirectOnUnauthorized: false });
      const linked = await linkHostCode(state.code);
      rememberHostSignIn(linked.hostSignInUrl, linked.hostName);
      router.replace(linked.returnPath || "/dashboard");
      router.refresh();
    } catch (cause) {
      setFormError(describe(cause, "The CRM could not link your account."));
      setBusy(false);
    }
  }

  const host = state.kind === "link" ? state.info.hostName || "your platform" : "your platform";

  return (
    <div className="flex min-h-dvh items-center justify-center bg-background px-5 py-10">
      <div className="w-full max-w-[366px]">
        <div className="mb-7 flex items-center gap-2.5">
          <span className="flex size-8 items-center justify-center rounded-[9px] bg-brand text-brand-foreground">
            <Cable className="size-[17px]" strokeWidth={2.2} />
          </span>
          <span className="text-[14px] font-semibold">Helix CRM</span>
        </div>

        {state.kind === "working" ? (
          <p className="text-[13px] text-muted" role="status">
            Signing you in…
          </p>
        ) : null}

        {state.kind === "error" ? (
          <div className="space-y-4">
            <div className="flex items-start gap-2 rounded-lg border border-danger/25 bg-danger-soft px-3 py-2.5 text-[12px] text-danger">
              <TriangleAlert className="mt-0.5 size-3.5 shrink-0" />
              <span>{state.message}</span>
            </div>
            <Link href="/login" className="text-[12.5px] font-medium text-foreground underline underline-offset-2">
              Sign in with your CRM account instead
            </Link>
          </div>
        ) : null}

        {state.kind === "link" ? (
          <div>
            <h1 className="text-[22px] font-semibold tracking-[-0.02em] text-foreground">Link your {host} account</h1>
            <p className="mt-1.5 text-[12.5px] leading-relaxed text-muted">
              {state.info.displayName ? <>You are signed in to {host} as {state.info.displayName}. </> : null}
              Sign in to the CRM once to link the two. After this, {state.info.workspaceName ?? "your workspace"} opens
              from {host} without a password. Your CRM role still decides what you can do.
            </p>

            <form onSubmit={onLink} className="mt-6 space-y-4">
              {formError ? (
                <div className="rounded-lg border border-danger/25 bg-danger-soft px-3 py-2.5 text-[12px] text-danger">
                  {formError}
                </div>
              ) : null}
              <Field label="CRM email">
                <div className="relative">
                  <Mail className="pointer-events-none absolute left-3 top-1/2 size-3.5 -translate-y-1/2 text-faint" />
                  <Input
                    type="email"
                    required
                    autoComplete="email"
                    value={email}
                    onChange={(event) => setEmail(event.target.value)}
                    className="h-10 pl-9"
                  />
                </div>
              </Field>
              <Field label="Password">
                <div className="relative">
                  <LockKeyhole className="pointer-events-none absolute left-3 top-1/2 size-3.5 -translate-y-1/2 text-faint" />
                  <Input
                    type="password"
                    required
                    autoComplete="current-password"
                    value={password}
                    onChange={(event) => setPassword(event.target.value)}
                    className="h-10 pl-9"
                  />
                </div>
              </Field>
              <Button type="submit" variant="primary" size="lg" className="w-full" loading={busy}>
                Sign in and link
              </Button>
            </form>
          </div>
        ) : null}
      </div>
    </div>
  );
}
