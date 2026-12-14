"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  ArrowLeft,
  Briefcase,
  CalendarDays,
  ChevronRight,
  CircleDollarSign,
  ExternalLink,
  LifeBuoy,
  Mail,
  MoreHorizontal,
  Pencil,
  Phone,
  Plus,
  Trash2,
  UserRound,
} from "lucide-react";
import { toast } from "sonner";
import { mutate as globalMutate } from "swr";
import { mutate } from "@/lib/api";
import { useEnabledModules } from "@/lib/hooks/use-enabled-modules";
import { useMoney } from "@/lib/money";
import { formatDate, formatDateTime, pluralize, relativeTime } from "@/lib/utils";
import type { ContactDetail } from "@/lib/types";
import { buildTimeline } from "@/lib/timeline";
import { Button, IconButton } from "@/components/ui/button";
import { Avatar, Badge, Card, CardHeader } from "@/components/ui/primitives";
import {
  Dropdown,
  DropdownContent,
  DropdownItem,
  DropdownSeparator,
  DropdownTrigger,
  Tabs,
  TabsContent,
  TabsList,
  TabsTrigger,
} from "@/components/ui/overlays";
import { DetailField } from "@/components/ui/layout";
import { StatusBadge } from "@/components/shared/badges";
import { KpiCard } from "@/components/shared/kpi-card";
import { AuditTrail, CustomFieldsCard } from "@/components/shared/record-sections";
import { Timeline } from "@/components/shared/timeline";
import { FilesPanel } from "@/components/shared/files-panel";
import { NotesPanel } from "@/components/shared/notes-panel";
import { ContactDialog } from "@/components/contacts/contact-dialog";
import { ActivityDialog } from "@/components/shared/activity-dialog";
import { TicketDialog } from "@/components/tickets/ticket-dialog";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";

export function ContactWorkspace({
  contact,
  onRefresh,
}: {
  contact: ContactDetail;
  onRefresh: () => void;
}) {
  const router = useRouter();
  const { format } = useMoney();
  const { can } = useEnabledModules();
  const [editOpen, setEditOpen] = useState(false);
  const [ticketOpen, setTicketOpen] = useState(false);
  const [activityOpen, setActivityOpen] = useState(false);
  const [activityType, setActivityType] = useState("Task");
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [deleting, setDeleting] = useState(false);

  const kpis = contact.kpis;
  const timeline = buildTimeline({ activities: contact.activities, emails: contact.emails });
  const noteCount = contact.activities.filter((activity) => activity.type === "Note").length;

  // A module that is off hides its tab as well as its quick action. Overview and
  // Files stay because they describe the record itself, not an optional module.
  const showDeals = can("deals");
  const showTickets = can("tickets");
  const showActivity = can("activities");
  const showNotes = can("activities");

  function openActivity(type: string) {
    setActivityType(type);
    setActivityOpen(true);
  }

  const dealHref = contact.accountId
    ? `/deals?accountId=${contact.accountId}`
    : "/deals?new=1";

  const quickActions = [
    {
      key: "email",
      label: "Email",
      icon: <Mail />,
      enabled: true,
      run: () => {
        if (contact.email) window.location.href = `mailto:${contact.email}`;
        else openActivity("Email");
      },
    },
    {
      key: "call",
      label: "Call",
      icon: <Phone />,
      enabled: true,
      run: () => {
        if (contact.phone) window.location.href = `tel:${contact.phone}`;
        else openActivity("Call");
      },
    },
    {
      key: "activity",
      label: "Log activity",
      icon: <Plus />,
      enabled: can("activities"),
      run: () => openActivity("Task"),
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
      label: "Create deal",
      icon: <CircleDollarSign />,
      enabled: can("deals"),
      run: () => router.push(dealHref),
    },
    {
      key: "ticket",
      label: "New ticket",
      icon: <LifeBuoy />,
      enabled: can("tickets"),
      run: () => setTicketOpen(true),
    },
    {
      key: "account",
      label: "Open account",
      icon: <Briefcase />,
      enabled: Boolean(contact.accountId),
      run: () => contact.accountId && router.push(`/accounts/${contact.accountId}`),
    },
  ].filter((action) => action.enabled);

  async function remove() {
    setDeleting(true);
    try {
      await mutate(`/contacts/${contact.id}`, "DELETE");
      await globalMutate(
        (key) =>
          typeof key === "string" &&
          (key.startsWith("/contacts") || key.startsWith("/accounts") || key.startsWith("/dashboard")),
      );
      toast.success("Contact deleted");
      router.push("/contacts");
    } catch (error) {
      toast.error(error instanceof Error ? error.message : "Unable to delete contact");
      setDeleting(false);
    }
  }

  return (
    <div className="animate-in-fade">
      <div className="mb-3 flex items-center gap-1.5 text-[11px] text-muted">
        <Link href="/contacts" className="inline-flex items-center gap-1 hover:text-foreground">
          <ArrowLeft className="size-3" /> Contacts
        </Link>
        <ChevronRight className="size-3 text-faint" />
        <span className="truncate text-foreground">{contact.fullName}</span>
      </div>

      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex min-w-0 items-start gap-3">
          <Avatar name={contact.fullName} size="xl" />
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="truncate text-[22px] font-semibold leading-tight tracking-[-0.025em] text-foreground">
                {contact.fullName}
              </h1>
              {contact.isPrimary ? <Badge tone="brand">Primary contact</Badge> : null}
              {contact.tags.slice(0, 3).map((tag) => (
                <Badge key={tag} tone="outline">
                  {tag}
                </Badge>
              ))}
            </div>
            <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-[12px] text-muted">
              {contact.title ? (
                <span className="inline-flex items-center gap-1">
                  <Briefcase className="size-3" /> {contact.title}
                  {contact.department ? ` · ${contact.department}` : ""}
                </span>
              ) : null}
              {contact.accountId ? (
                <Link
                  href={`/accounts/${contact.accountId}`}
                  className="inline-flex items-center gap-1 hover:text-foreground"
                >
                  <UserRound className="size-3" /> {contact.accountName}
                </Link>
              ) : null}
              {contact.email ? (
                <a href={`mailto:${contact.email}`} className="inline-flex items-center gap-1 hover:text-foreground">
                  <Mail className="size-3" /> {contact.email}
                </a>
              ) : null}
              {contact.phone ? (
                <a href={`tel:${contact.phone}`} className="inline-flex items-center gap-1 hover:text-foreground">
                  <Phone className="size-3" /> {contact.phone}
                </a>
              ) : null}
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
              {contact.email ? (
                <DropdownItem icon={<Mail />} onSelect={() => (window.location.href = `mailto:${contact.email}`)}>
                  Send email
                </DropdownItem>
              ) : null}
              {can("deals") ? (
                <DropdownItem icon={<CircleDollarSign />} onSelect={() => router.push(dealHref)}>
                  Create deal
                </DropdownItem>
              ) : null}
              {can("tickets") ? (
                <DropdownItem icon={<LifeBuoy />} onSelect={() => setTicketOpen(true)}>
                  Create ticket
                </DropdownItem>
              ) : null}
              {contact.accountId ? (
                <DropdownItem
                  icon={<Briefcase />}
                  onSelect={() => router.push(`/accounts/${contact.accountId}`)}
                >
                  Open account
                </DropdownItem>
              ) : null}
              <DropdownSeparator />
              <DropdownItem icon={<Trash2 />} danger onSelect={() => setDeleteOpen(true)}>
                Delete contact
              </DropdownItem>
            </DropdownContent>
          </Dropdown>
        </div>
      </div>

      <div className="mt-4 grid grid-cols-2 gap-2.5 lg:grid-cols-4">
        <KpiCard
          label="Open deals"
          value={kpis.openDeals}
          detail={kpis.openDeals ? "In play" : "None open"}
          hint="Deals where this contact is the primary contact and the deal is still open."
          icon={<CircleDollarSign className="size-3.5" />}
        />
        <KpiCard
          label="Open pipeline"
          value={format(kpis.openPipeline, { compact: true })}
          detail="Across open deals"
          hint="The combined amount of this contact's open deals."
          icon={<Briefcase className="size-3.5" />}
          tone="brand"
        />
        <KpiCard
          label="Open tickets"
          value={kpis.openTickets}
          detail="Open or pending"
          hint="Support tickets assigned to this contact that are not yet resolved."
          icon={<LifeBuoy className="size-3.5" />}
          tone={kpis.openTickets ? "warning" : "default"}
        />
        <KpiCard
          label="Last touch"
          value={kpis.lastActivityAt ? formatDate(kpis.lastActivityAt) : "—"}
          detail={kpis.lastActivityAt ? relativeTime(kpis.lastActivityAt) : "No activity yet"}
          hint="The most recent activity or email linked to this contact."
          icon={<CalendarDays className="size-3.5" />}
        />
      </div>

      <div className="mt-3 grid grid-cols-1 items-start gap-3 xl:grid-cols-[minmax(0,1fr)_320px]">
        <Card className="min-w-0">
          <Tabs defaultValue="overview">
            <div className="overflow-x-auto border-b border-border px-3 py-2.5">
              <TabsList className="min-w-max">
                <TabsTrigger value="overview">Overview</TabsTrigger>
                {showDeals ? (
                  <TabsTrigger value="deals" count={contact.deals.length}>
                    Deals
                  </TabsTrigger>
                ) : null}
                {showTickets ? (
                  <TabsTrigger value="tickets" count={contact.tickets.length}>
                    Tickets
                  </TabsTrigger>
                ) : null}
                {showActivity ? (
                  <TabsTrigger value="activity" count={timeline.length}>
                    Activity &amp; Comms
                  </TabsTrigger>
                ) : null}
                <TabsTrigger value="files" count={contact.attachments.length}>
                  Files
                </TabsTrigger>
                {showNotes ? (
                  <TabsTrigger value="notes" count={noteCount}>
                    Notes
                  </TabsTrigger>
                ) : null}
              </TabsList>
            </div>

            <TabsContent value="overview" className="p-4">
              {contact.notes ? (
                <div className="mb-5">
                  <h3 className="text-[11px] font-semibold uppercase tracking-[0.06em] text-faint">About</h3>
                  <p className="mt-1.5 whitespace-pre-line text-[12.5px] leading-relaxed text-muted">
                    {contact.notes}
                  </p>
                </div>
              ) : null}
              <h3 className="mb-3 text-[11px] font-semibold uppercase tracking-[0.06em] text-faint">Contact details</h3>
              <dl className="grid grid-cols-2 gap-x-6 gap-y-4 md:grid-cols-3">
                <DetailField label="Email">{contact.email}</DetailField>
                <DetailField label="Phone">{contact.phone}</DetailField>
                <DetailField label="Mobile">{contact.mobile}</DetailField>
                <DetailField label="Title">{contact.title}</DetailField>
                <DetailField label="Department">{contact.department}</DetailField>
                <DetailField label="Account">
                  {contact.accountId ? (
                    <Link href={`/accounts/${contact.accountId}`} className="text-brand hover:underline">
                      {contact.accountName}
                    </Link>
                  ) : null}
                </DetailField>
                <DetailField label="City">{contact.city}</DetailField>
                <DetailField label="Country">{contact.country}</DetailField>
                <DetailField label="LinkedIn">
                  {contact.linkedInUrl ? (
                    <a
                      href={
                        contact.linkedInUrl.startsWith("http")
                          ? contact.linkedInUrl
                          : `https://${contact.linkedInUrl}`
                      }
                      target="_blank"
                      rel="noreferrer"
                      className="inline-flex items-center gap-1 text-brand hover:underline"
                    >
                      Profile <ExternalLink className="size-2.5" />
                    </a>
                  ) : null}
                </DetailField>
                <DetailField label="Owner">{contact.ownerName}</DetailField>
                <DetailField label="Created">{formatDate(contact.createdAt, "long")}</DetailField>
                <DetailField label="Last updated">{formatDateTime(contact.updatedAt)}</DetailField>
              </dl>
              <div className="mt-6 border-t border-border pt-4">
                <AuditTrail entries={contact.audit} />
              </div>
            </TabsContent>

            {showDeals ? (
              <TabsContent value="deals">
                {contact.deals.length ? (
                  <div className="divide-y divide-border">
                    {contact.deals.map((deal) => (
                      <Link
                        key={deal.id}
                        href={`/deals/${deal.id}`}
                        className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/50"
                      >
                        <span className="size-1.5 rounded-full" style={{ backgroundColor: deal.stageColor }} />
                        <div className="min-w-0 flex-1">
                          <div className="truncate text-[12.5px] font-medium text-foreground">{deal.name}</div>
                          <div className="text-[10.5px] text-muted">{deal.stageName}</div>
                        </div>
                        <span className="text-[12px] font-semibold tabular-nums">
                          {format(deal.amount, { compact: true })}
                        </span>
                        <StatusBadge status={deal.status} />
                      </Link>
                    ))}
                  </div>
                ) : (
                  <EmptyTab
                    icon={<CircleDollarSign />}
                    title="No deals yet"
                    description="Deals where this contact is primary will appear here."
                    action={
                      can("deals") ? (
                        <Button size="xs" variant="primary" onClick={() => router.push(dealHref)}>
                          <Plus className="size-3" /> Create deal
                        </Button>
                      ) : undefined
                    }
                  />
                )}
              </TabsContent>
            ) : null}

            {showTickets ? (
              <TabsContent value="tickets">
                {contact.tickets.length ? (
                  <div className="divide-y divide-border">
                    {contact.tickets.map((ticket) => (
                      <Link
                        key={ticket.id}
                        href={`/tickets/${ticket.id}`}
                        className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/50"
                      >
                        <span className="font-mono text-[10.5px] text-faint">{ticket.number}</span>
                        <span className="min-w-0 flex-1 truncate text-[12.5px] text-foreground">{ticket.subject}</span>
                        <StatusBadge status={ticket.status} />
                      </Link>
                    ))}
                  </div>
                ) : (
                  <EmptyTab
                    icon={<LifeBuoy />}
                    title="No tickets"
                    description="Support conversations with this contact will show up here."
                    action={
                      can("tickets") ? (
                        <Button size="xs" variant="primary" onClick={() => setTicketOpen(true)}>
                          <Plus className="size-3" /> New ticket
                        </Button>
                      ) : undefined
                    }
                  />
                )}
              </TabsContent>
            ) : null}

            {showActivity ? (
              <TabsContent value="activity">
                <div className="flex items-center justify-between px-4 py-2.5">
                  <span className="text-[11.5px] text-muted">
                    {pluralize(timeline.length, "item")} across activity, email and notes
                  </span>
                  {can("activities") ? (
                    <Button size="xs" variant="secondary" onClick={() => openActivity("Task")}>
                      <Plus className="size-3" /> Log activity
                    </Button>
                  ) : null}
                </div>
                <div className="border-t border-border">
                  <Timeline
                    items={timeline}
                    emptyAction={
                      can("activities") ? (
                        <Button size="xs" variant="primary" onClick={() => openActivity("Task")}>
                          <Plus className="size-3" /> Log the first activity
                        </Button>
                      ) : undefined
                    }
                  />
                </div>
              </TabsContent>
            ) : null}

            <TabsContent value="files">
              <FilesPanel
                relatedType="Contact"
                relatedId={contact.id}
                attachments={contact.attachments}
                onChanged={onRefresh}
              />
            </TabsContent>

            {showNotes ? (
              <TabsContent value="notes">
                <NotesPanel relatedType="Contact" relatedId={contact.id} relatedName={contact.fullName} />
              </TabsContent>
            ) : null}
          </Tabs>
        </Card>

        <div className="space-y-3">
          <Card>
            <CardHeader title="Identity" />
            <div className="space-y-3.5 px-4 pb-4">
              <div className="flex items-center gap-2.5">
                <Avatar name={contact.fullName} size="md" />
                <div className="min-w-0">
                  <div className="truncate text-[12.5px] font-medium text-foreground">{contact.fullName}</div>
                  <div className="truncate text-[11px] text-muted">{contact.title ?? "Contact"}</div>
                </div>
              </div>
              <div className="grid grid-cols-2 gap-3 border-t border-border pt-3">
                <DetailField label="Owner">{contact.ownerName}</DetailField>
                <DetailField label="Primary">{contact.isPrimary ? "Yes" : "No"}</DetailField>
                <DetailField label="City">{contact.city}</DetailField>
                <DetailField label="Country">{contact.country}</DetailField>
              </div>
              <div className="border-t border-border pt-3">
                <div className="text-[10px] uppercase tracking-[0.05em] text-faint">Account context</div>
                {contact.accountId ? (
                  <Link
                    href={`/accounts/${contact.accountId}`}
                    className="mt-1 inline-flex items-center gap-1 text-[12.5px] font-medium text-brand hover:underline"
                  >
                    {contact.accountName} <ChevronRight className="size-3" />
                  </Link>
                ) : (
                  <p className="mt-1 text-[11.5px] text-faint">Not linked to an account yet.</p>
                )}
                <p className="mt-1 text-[11px] text-muted">
                  {kpis.lastActivityAt
                    ? `Last touch ${formatDate(kpis.lastActivityAt, "long")}`
                    : "No activity recorded yet."}
                </p>
              </div>
              <div className="border-t border-border pt-3">
                <div className="text-[10px] uppercase tracking-[0.05em] text-faint">Tags</div>
                <div className="mt-1.5 flex flex-wrap gap-1">
                  {contact.tags.length ? (
                    contact.tags.map((tag) => (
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

          {contact.customFields.length ? <CustomFieldsCard fields={contact.customFields} /> : null}

          <Card>
            <CardHeader title="Quick actions" subtitle="Keep the relationship moving" />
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

      <ContactDialog open={editOpen} onOpenChange={setEditOpen} contact={contact} onSaved={onRefresh} />
      <ActivityDialog
        open={activityOpen}
        onOpenChange={setActivityOpen}
        relatedType="Contact"
        relatedId={contact.id}
        relatedName={contact.fullName}
        defaultType={activityType}
        onSaved={onRefresh}
      />
      <TicketDialog
        open={ticketOpen}
        onOpenChange={setTicketOpen}
        presetAccountId={contact.accountId ?? undefined}
        onSaved={() => {
          onRefresh();
          void globalMutate((key) => typeof key === "string" && key.startsWith("/tickets"));
        }}
      />
      <ConfirmDialog
        open={deleteOpen}
        onOpenChange={setDeleteOpen}
        title={`Delete ${contact.fullName}?`}
        description="The contact and its links will be archived."
        loading={deleting}
        onConfirm={remove}
      />
    </div>
  );
}

function EmptyTab({
  icon,
  title,
  description,
  action,
}: {
  icon: React.ReactNode;
  title: string;
  description: string;
  action?: React.ReactNode;
}) {
  return (
    <div className="flex flex-col items-center justify-center px-6 py-12 text-center">
      <div className="mb-3 flex size-10 items-center justify-center rounded-xl border border-border bg-surface-2 text-muted [&_svg]:size-4">
        {icon}
      </div>
      <h3 className="text-[13px] font-semibold text-foreground">{title}</h3>
      <p className="mt-1 max-w-sm text-[12px] leading-relaxed text-muted">{description}</p>
      {action ? <div className="mt-4">{action}</div> : null}
    </div>
  );
}
