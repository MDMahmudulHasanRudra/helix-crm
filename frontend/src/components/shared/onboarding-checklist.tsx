"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import {
  Building2,
  CheckCircle2,
  Circle,
  Contact,
  ListChecks,
  Mail,
  CircleDollarSign,
  UserPlus,
  X,
} from "lucide-react";
import { useAccounts, useContacts, useDeals, useEmailAccounts } from "@/lib/api";
import { useWorkspace } from "@/components/shell/workspace-provider";
import { Button } from "@/components/ui/button";
import { Card, CardHeader, Progress } from "@/components/ui/primitives";
import { cn } from "@/lib/utils";

const STORAGE_KEY = "helix-onboarding-dismissed";

interface Step {
  key: string;
  label: string;
  description: string;
  href: string;
  done: boolean;
  icon: React.ReactNode;
}

export function OnboardingChecklist() {
  const { users } = useWorkspace();
  const [dismissed, setDismissed] = useState(false);
  const enabled = !dismissed;

  const { data: accounts, isLoading: accountsLoading } = useAccounts({ pageSize: 1 }, { enabled });
  const { data: contacts, isLoading: contactsLoading } = useContacts({ pageSize: 1 }, { enabled });
  const { data: deals, isLoading: dealsLoading } = useDeals({ pageSize: 1 }, { enabled });
  const { data: mailboxes, isLoading: mailboxesLoading } = useEmailAccounts({ enabled });

  useEffect(() => {
    let stored = false;
    try {
      stored = window.localStorage.getItem(STORAGE_KEY) === "1";
    } catch {
      // storage unavailable (private mode / blocked cookies) — keep the checklist visible
    }
    // eslint-disable-next-line react-hooks/set-state-in-effect -- read dismissal after mount to avoid a hydration mismatch
    setDismissed(stored);
  }, []);

  function dismiss() {
    try {
      window.localStorage.setItem(STORAGE_KEY, "1");
    } catch {
      // storage unavailable — dismissal applies to this view only
    }
    setDismissed(true);
  }

  // Wait for every source so the card never flashes with the wrong progress.
  if (accountsLoading || contactsLoading || dealsLoading || mailboxesLoading) return null;

  const steps: Step[] = [
    {
      key: "account",
      label: "Add your first account",
      description: "A company you sell to.",
      href: "/accounts",
      done: (accounts?.total ?? 0) > 0,
      icon: <Building2 className="size-3.5" aria-hidden="true" />,
    },
    {
      key: "contact",
      label: "Add a contact",
      description: "A person at an account.",
      href: "/contacts",
      done: (contacts?.total ?? 0) > 0,
      icon: <Contact className="size-3.5" aria-hidden="true" />,
    },
    {
      key: "deal",
      label: "Create a deal",
      description: "An opportunity in your pipeline.",
      href: "/deals",
      done: (deals?.total ?? 0) > 0,
      icon: <CircleDollarSign className="size-3.5" aria-hidden="true" />,
    },
    {
      key: "mailbox",
      label: "Configure a mailbox",
      description: "Send and receive email from Helix.",
      href: "/settings?tab=email",
      done: (mailboxes?.length ?? 0) > 0,
      icon: <Mail className="size-3.5" aria-hidden="true" />,
    },
    {
      key: "teammate",
      label: "Invite a teammate",
      description: "Bring the rest of the team in.",
      href: "/settings?tab=team",
      done: users.length > 1,
      icon: <UserPlus className="size-3.5" aria-hidden="true" />,
    },
  ];

  const completed = steps.filter((step) => step.done).length;
  if (dismissed || completed === steps.length) return null;

  return (
    <Card className="mt-4" role="region" aria-labelledby="onboarding-checklist-title">
      <CardHeader
        title={<span id="onboarding-checklist-title">Get started with Helix</span>}
        subtitle={`${completed} of ${steps.length} steps complete`}
        icon={<ListChecks className="size-3.5" aria-hidden="true" />}
        action={
          <Button
            type="button"
            variant="ghost"
            size="icon-sm"
            aria-label="Dismiss onboarding checklist"
            onClick={dismiss}
          >
            <X className="size-3.5" aria-hidden="true" />
          </Button>
        }
      />
      <div className="px-4 pb-4">
        <Progress value={(completed / steps.length) * 100} />
        <ul className="mt-3 grid gap-1.5 sm:grid-cols-2 xl:grid-cols-5">
          {steps.map((step) => (
            <li key={step.key}>
              <Link
                href={step.href}
                aria-label={`${step.label}${step.done ? " (completed)" : ""}`}
                className={cn(
                  "flex h-full items-start gap-2 rounded-lg border px-2.5 py-2 transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/45 focus-visible:ring-offset-1 focus-visible:ring-offset-background",
                  step.done
                    ? "border-success/20 bg-success-soft/40 hover:border-success/35"
                    : "border-border bg-surface-2/40 hover:border-border-strong hover:bg-surface-2",
                )}
              >
                <span className={cn("mt-0.5", step.done ? "text-success" : "text-faint")}>
                  {step.done ? (
                    <CheckCircle2 className="size-4" aria-hidden="true" />
                  ) : (
                    <Circle className="size-4" aria-hidden="true" />
                  )}
                </span>
                <span className="min-w-0 flex-1">
                  <span
                    className={cn(
                      "block text-[12px] font-medium leading-snug",
                      step.done ? "text-muted line-through" : "text-foreground",
                    )}
                  >
                    {step.label}
                  </span>
                  <span className="mt-0.5 flex items-center gap-1 text-[10.5px] leading-snug text-faint">
                    {step.done ? (
                      <>
                        {step.icon}
                        Done
                      </>
                    ) : (
                      <>
                        {step.icon}
                        {step.description}
                      </>
                    )}
                  </span>
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </div>
    </Card>
  );
}
