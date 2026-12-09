"use client";

import { useMemo, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  ArrowLeft,
  CalendarDays,
  ChevronRight,
  CircleDollarSign,
  ExternalLink,
  FileText,
  Globe,
  LifeBuoy,
  Mail,
  MapPin,
  MoreHorizontal,
  Pencil,
  Phone,
  Plus,
  Receipt,
  Trash2,
  UserPlus,
} from "lucide-react";
import { toast } from "sonner";
import { mutate as globalMutate } from "swr";
import { mutate, useModules } from "@/lib/api";
import { useMoney } from "@/lib/money";
import { formatDate, pluralize } from "@/lib/utils";
import type { AccountDetail } from "@/lib/types";
import { Button, IconButton } from "@/components/ui/button";
import { Badge, Card, CardHeader, Progress } from "@/components/ui/primitives";
import { InfoTip } from "@/components/ui/info-tip";
import {
  Dropdown,
  DropdownContent,
  DropdownItem,
  DropdownSeparator,
  DropdownTrigger,
} from "@/components/ui/overlays";
import { DetailField } from "@/components/ui/layout";
import { CustomFieldsCard } from "@/components/shared/record-sections";
import { EntityMark, OwnerCell, StatusBadge } from "@/components/shared/badges";
import { AccountDialog } from "@/components/accounts/account-dialog";
import { WorkspaceTabs } from "@/components/accounts/workspace-tabs";
import { ContactDialog } from "@/components/contacts/contact-dialog";
import { ActivityDialog } from "@/components/shared/activity-dialog";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";
import { TicketDialog } from "@/components/tickets/ticket-dialog";

const HEALTH_TONE: Record<string, "success" | "warning" | "danger" | "neutral"> = {
  Healthy: "success",
  Watch: "warning",
  "At risk": "danger",
};

const HEALTH_HELP =
  "Health blends data freshness, urgent open tickets and canonically overdue invoices. It is computed once on the server so the account list and this workspace always agree.";

export function AccountWorkspace({
  account,
  onRefresh,
}: {
  account: AccountDetail;
  onRefresh: () => void;
}) {
  const router = useRouter();
  const { format } = useMoney();
  const { data: modulesData } = useModules();
  const [editOpen, setEditOpen] = useState(false);
  const [contactOpen, setContactOpen] = useState(false);
  const [ticketOpen, setTicketOpen] = useState(false);
  const [activityOpen, setActivityOpen] = useState(false);
  const [activityType, setActivityType] = useState("Task");
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [deleting, setDeleting] = useState(false);

  const enabled = useMemo<Record<string, boolean>>(
    () =>
      Object.fromEntries(
        (modulesData?.modules ?? []).map((module) => [module.key, module.isEnabled] as const),
      ),
    [modulesData],
  );
  const can = (key: string) => enabled[key] !== false;

  const kpis = account.kpis;
  const health = account.health;
  const healthTone = HEALTH_TONE[health.label] ?? "neutral";
  const healthReasons = health.reasons.length ? health.reasons : ["No risk signals right now"];

  function openActivity(type: string) {
    setActivityType(type);
    setActivityOpen(true);
  }

  const quickActions = [
    {
      key: "activity",
      label: "Log activity",
      icon: <Plus />,
      enabled: can("activities"),
      run: () => openActivity("Task"),
    },
    {
      key: "email",
      label: "Email",
      icon: <Mail />,
      enabled: true,
      run: () => openActivity("Email"),
    },
    {
      key: "call",
      label: "Call",
      icon: <Phone />,
      enabled: true,
      run: () => openActivity("Call"),
    },
    {
      key: "schedule",
      label: "Schedule",
      icon: <CalendarDays />,
      enabled: can("calendar") || can("activities"),
      run: () => openActivity("Meeting"),
    },
    {
      key: "deal",
      label: "New deal",
      icon: <CircleDollarSign />,
      enabled: can("deals"),
      run: () => router.push(`/deals?accountId=${account.id}`),
    },
    {
      key: "quote",
      label: "New quote",
      icon: <FileText />,
      enabled: can("quotes"),
      run: () => router.push(`/quotes?accountId=${account.id}`),
    },
    {
      key: "invoice",
      label: "New invoice",
      icon: <Receipt />,
      enabled: can("invoices"),
      run: () => router.push(`/invoices?accountId=${account.id}`),
    },
    {
      key: "ticket",
      label: "New ticket",
      icon: <LifeBuoy />,
      enabled: can("tickets"),
      run: () => setTicketOpen(true),
    },
  ].filter((action) => action.enabled);

  const tabActions = {
    enabled,
    refresh: onRefresh,
    logActivity: () => openActivity("Task"),
    addContact: () => setContactOpen(true),
    createDeal: () => router.push(`/deals?accountId=${account.id}`),
    createQuote: () => router.push(`/quotes?accountId=${account.id}`),
    createInvoice: () => router.push(`/invoices?accountId=${account.id}`),
    createTicket: () => setTicketOpen(true),
  };

  async function remove() {
    setDeleting(true);
    try {
      await mutate(`/accounts/${account.id}`, "DELETE");
      await globalMutate(
        (key) =>
          typeof key === "string" && (key.startsWith("/accounts") || key.startsWith("/dashboard")),
      );
      toast.success("Account deleted");
      router.push("/accounts");
    } catch (error) {
      toast.error(error instanceof Error ? error.message : "Unable to delete account");
      setDeleting(false);
    }
  }

  return (
    <div className="animate-in-fade">
      <div className="mb-3 flex items-center gap-1.5 text-[11px] text-muted">
        <Link href="/accounts" className="inline-flex items-center gap-1 hover:text-foreground">
          <ArrowLeft className="size-3" /> Accounts
        </Link>
        <ChevronRight className="size-3 text-faint" />
        <span className="truncate text-foreground">{account.name}</span>
      </div>

      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex min-w-0 items-start gap-3">
          <EntityMark name={account.name} size="lg" />
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="truncate text-[22px] font-semibold leading-tight tracking-[-0.025em] text-foreground">
                {account.name}
              </h1>
              <StatusBadge status={account.status} />
              <Badge tone={healthTone} dot>
                {health.label}
              </Badge>
              <InfoTip label="How relationship health is scored">
                <span className="block font-medium text-foreground">
                  {health.label} · {health.score}/100
                </span>
                <span className="mt-1 block">{healthReasons.join(" · ")}</span>
                <span className="mt-1 block text-muted">{HEALTH_HELP}</span>
              </InfoTip>
            </div>
            <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-[12px] text-muted">
              {account.domain ? (
                <a
                  href={account.website ?? `https://${account.domain}`}
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1 hover:text-foreground"
                >
                  <Globe className="size-3" /> {account.domain}
                  <ExternalLink className="size-2.5" />
                </a>
              ) : null}
              {account.industry ? <span>{account.industry}</span> : null}
              {[account.city, account.country].filter(Boolean).length ? (
                <span className="inline-flex items-center gap-1">
                  <MapPin className="size-3" /> {[account.city, account.country].filter(Boolean).join(", ")}
                </span>
              ) : null}
              <span className="inline-flex items-center gap-1">
                <OwnerCell name={account.ownerName} avatarUrl={account.ownerAvatarUrl} size="xs" />
              </span>
            </div>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {can("activities") ? (
            <Button variant="outline" size="sm" onClick={() => openActivity("Task")}>
              <Plus className="size-3.5" /> Log activity
            </Button>
          ) : null}
          <Button variant="primary" size="sm" onClick={() => setEditOpen(true)}>
            <Pencil className="size-3.5" /> Edit
          </Button>
          <Dropdown>
            <DropdownTrigger asChild>
              <IconButton variant="outline" aria-label="More actions">
                <MoreHorizontal className="size-4" />
              </IconButton>
            </DropdownTrigger>
            <DropdownContent>
              {can("contacts") ? (
                <DropdownItem icon={<UserPlus />} onSelect={() => setContactOpen(true)}>
                  Add contact
                </DropdownItem>
              ) : null}
              {can("deals") ? (
                <DropdownItem
                  icon={<CircleDollarSign />}
                  onSelect={() => router.push(`/deals?accountId=${account.id}`)}
                >
                  Create deal
                </DropdownItem>
              ) : null}
              {can("quotes") ? (
                <DropdownItem
                  icon={<FileText />}
                  onSelect={() => router.push(`/quotes?accountId=${account.id}`)}
                >
                  Create quote
                </DropdownItem>
              ) : null}
              {can("invoices") ? (
                <DropdownItem
                  icon={<Receipt />}
                  onSelect={() => router.push(`/invoices?accountId=${account.id}`)}
                >
                  Create invoice
                </DropdownItem>
              ) : null}
              {can("tickets") ? (
                <DropdownItem icon={<LifeBuoy />} onSelect={() => setTicketOpen(true)}>
                  Create ticket
                </DropdownItem>
              ) : null}
              <DropdownSeparator />
              <DropdownItem icon={<Trash2 />} danger onSelect={() => setDeleteOpen(true)}>
                Delete account
              </DropdownItem>
            </DropdownContent>
          </Dropdown>
        </div>
      </div>

      <div className="mt-4 grid grid-cols-2 gap-2.5 lg:grid-cols-4">
        <KpiCard
          label="Open pipeline"
          value={format(kpis.openPipeline, { compact: true })}
          detail={pluralize(kpis.openDealCount, "open deal")}
          hint="The total amount of deals still in play, across every open stage."
          icon={<CircleDollarSign className="size-3.5" />}
        />
        <KpiCard
          label="Won revenue"
          value={format(kpis.wonRevenue, { compact: true })}
          detail="Cash received"
          hint="Payments recorded against this account's invoices, not just deals marked won."
          icon={<Receipt className="size-3.5" />}
          tone="success"
        />
        <KpiCard
          label="Outstanding AR"
          value={format(kpis.outstandingAr, { compact: true })}
          detail="Unpaid invoice balance"
          hint="Balances still due on sent, partially paid and overdue invoices."
          icon={<FileText className="size-3.5" />}
          tone={kpis.outstandingAr > 0 ? "warning" : "default"}
        />
        <KpiCard
          label="Open tickets"
          value={kpis.openTicketCount}
          detail={
            kpis.urgentTicketCount
              ? `${pluralize(kpis.urgentTicketCount, "urgent ticket")}`
              : "None urgent"
          }
          hint="Support tickets in Open or Pending status. Urgent tickets also lower the health score."
          icon={<LifeBuoy className="size-3.5" />}
          tone={kpis.urgentTicketCount ? "danger" : "default"}
        />
      </div>

      <div className="mt-3 grid grid-cols-1 items-start gap-3 xl:grid-cols-[minmax(0,1fr)_320px]">
        <Card className="min-w-0">
          <WorkspaceTabs account={account} actions={tabActions} />
        </Card>

        <div className="space-y-3">
          <Card>
            <CardHeader title="Relationship" />
            <div className="space-y-3.5 px-4 pb-4">
              <div className="flex items-center gap-2.5">
                <EntityMark name={account.ownerName ?? "Unassigned"} size="md" />
                <div className="min-w-0">
                  <div className="text-[10px] uppercase tracking-[0.05em] text-faint">Account owner</div>
                  <div className="truncate text-[12.5px] font-medium text-foreground">
                    {account.ownerName ?? "Unassigned"}
                  </div>
                </div>
              </div>
              <div className="grid grid-cols-2 gap-3 border-t border-border pt-3">
                <DetailField label="Status">{account.status}</DetailField>
                <DetailField label="Created">{formatDate(account.createdAt)}</DetailField>
                <DetailField label="Updated">{formatDate(account.updatedAt)}</DetailField>
                <DetailField label="Domain">{account.domain}</DetailField>
              </div>
              <div className="border-t border-border pt-3 text-[11.5px] text-muted">
                {kpis.lastActivityAt
                  ? `Last touch ${formatDate(kpis.lastActivityAt, "long")}`
                  : "No activity recorded yet."}
              </div>
              <div className="border-t border-border pt-3">
                <div className="flex items-center justify-between gap-2">
                  <div className="text-[10px] uppercase tracking-[0.05em] text-faint">Health</div>
                  <InfoTip label="How relationship health is scored">{HEALTH_HELP}</InfoTip>
                </div>
                <div className="mt-1.5 flex items-center justify-between text-[12px]">
                  <Badge tone={healthTone} dot>
                    {health.label}
                  </Badge>
                  <span className="tabular-nums text-muted">{health.score}/100</span>
                </div>
                <Progress value={health.score} className="mt-2" />
                <ul className="mt-2 space-y-1">
                  {healthReasons.map((reason) => (
                    <li key={reason} className="text-[11px] text-muted">
                      · {reason}
                    </li>
                  ))}
                </ul>
              </div>
              <div className="border-t border-border pt-3">
                <div className="text-[10px] uppercase tracking-[0.05em] text-faint">Tags</div>
                <div className="mt-1.5 flex flex-wrap gap-1">
                  {account.tags.length ? (
                    account.tags.map((tag) => (
                      <Badge key={tag} tone="outline">
                        {tag}
                      </Badge>
                    ))
                  ) : (
                    <span className="text-[11.5px] text-faint">None</span>
                  )}
                </div>
              </div>
            </div>
          </Card>

          {account.customFields.length ? <CustomFieldsCard fields={account.customFields} /> : null}

          <Card>
            <CardHeader title="Quick actions" subtitle="Everything tied to this account" />
            <div className="grid grid-cols-2 gap-1.5 px-3 pb-3">
              {quickActions.map((action) => (
                <button
                  key={action.key}
                  type="button"
                  onClick={action.run}
                  className="flex flex-col items-start gap-1.5 rounded-lg border border-border bg-surface p-2.5 text-left text-[11px] font-medium text-muted transition-colors hover:border-border-strong hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/45"
                >
                  <span className="text-faint [&_svg]:size-3.5">{action.icon}</span>
                  {action.label}
                </button>
              ))}
            </div>
          </Card>
        </div>
      </div>

      <AccountDialog open={editOpen} onOpenChange={setEditOpen} account={account} onSaved={onRefresh} />
      <ContactDialog
        open={contactOpen}
        onOpenChange={setContactOpen}
        presetAccountId={account.id}
        onSaved={onRefresh}
      />
      <ActivityDialog
        open={activityOpen}
        onOpenChange={setActivityOpen}
        relatedType="Account"
        relatedId={account.id}
        relatedName={account.name}
        defaultType={activityType}
        onSaved={onRefresh}
      />
      <TicketDialog
        open={ticketOpen}
        onOpenChange={setTicketOpen}
        presetAccountId={account.id}
        onSaved={() => {
          onRefresh();
          void globalMutate((key) => typeof key === "string" && key.startsWith("/tickets"));
        }}
      />
      <ConfirmDialog
        open={deleteOpen}
        onOpenChange={setDeleteOpen}
        title={`Delete ${account.name}?`}
        description="The account and its links will be archived."
        loading={deleting}
        onConfirm={remove}
      />
    </div>
  );
}

function KpiCard({
  label,
  value,
  detail,
  hint,
  icon,
  tone = "default",
}: {
  label: string;
  value: React.ReactNode;
  detail: React.ReactNode;
  hint: string;
  icon: React.ReactNode;
  tone?: "default" | "success" | "warning" | "danger";
}) {
  const toneClass = {
    default: "text-foreground",
    success: "text-success",
    warning: "text-warning",
    danger: "text-danger",
  }[tone];

  return (
    <div className="rounded-xl border border-border bg-surface p-3 shadow-soft">
      <div className="flex items-center justify-between gap-2">
        <span className="inline-flex min-w-0 items-center gap-0.5 text-[10.5px] font-medium uppercase tracking-[0.05em] text-muted">
          <span className="truncate">{label}</span>
          <InfoTip label={`What ${label.toLowerCase()} means`}>{hint}</InfoTip>
        </span>
        <span className="text-faint">{icon}</span>
      </div>
      <div className={`mt-1.5 truncate text-[19px] font-semibold leading-none tracking-tight ${toneClass}`}>
        {value}
      </div>
      <div className="mt-1.5 truncate text-[11px] text-muted">{detail}</div>
    </div>
  );
}
