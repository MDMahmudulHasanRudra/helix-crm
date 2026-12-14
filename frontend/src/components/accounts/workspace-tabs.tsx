"use client";

import Link from "next/link";
import {
  Building2,
  CircleDollarSign,
  FileText,
  LifeBuoy,
  Plus,
  Receipt,
  Users,
} from "lucide-react";
import type { AccountDetail } from "@/lib/types";
import { useMoney } from "@/lib/money";
import { formatDate, formatDateTime, pluralize } from "@/lib/utils";
import { buildTimeline } from "@/lib/timeline";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/primitives";
import { StatusBadge } from "@/components/shared/badges";
import { AuditTrail } from "@/components/shared/record-sections";
import { DetailField } from "@/components/ui/layout";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/overlays";
import { Timeline } from "@/components/shared/timeline";
import { FilesPanel } from "@/components/shared/files-panel";
import { NotesPanel } from "@/components/shared/notes-panel";

export interface WorkspaceTabsActions {
  enabled: Record<string, boolean>;
  refresh: () => void;
  logActivity: () => void;
  addContact: () => void;
  createDeal: () => void;
  createQuote: () => void;
  createInvoice: () => void;
  createTicket: () => void;
}

export function WorkspaceTabs({
  account,
  actions,
}: {
  account: AccountDetail;
  actions: WorkspaceTabsActions;
}) {
  const { format } = useMoney();
  const can = (key: string) => actions.enabled[key] !== false;

  // A module that is off hides its tab as well as its quick action. Overview and
  // Files stay because they describe the record itself, not an optional module.
  const showDeals = can("deals");
  const showBilling = can("quotes") || can("invoices");
  const showTickets = can("tickets");
  const showActivity = can("activities");
  const showNotes = can("activities");
  const showPeople = can("contacts");

  const timeline = buildTimeline({
    activities: account.activities,
    emails: account.emails,
  });
  const billingCount = account.quotes.length + account.invoices.length;
  const noteCount = account.activities.filter((activity) => activity.type === "Note").length;
  const location = [account.city, account.state, account.country].filter(Boolean).join(", ");

  return (
    <Tabs defaultValue="overview">
      <div className="overflow-x-auto border-b border-border px-3 py-2.5">
        <TabsList className="min-w-max">
          <TabsTrigger value="overview">Overview</TabsTrigger>
          {showDeals ? (
            <TabsTrigger value="deals" count={account.deals.length}>
              Deals
            </TabsTrigger>
          ) : null}
          {showBilling ? (
            <TabsTrigger value="billing" count={billingCount}>
              Quotes &amp; Invoices
            </TabsTrigger>
          ) : null}
          {showTickets ? (
            <TabsTrigger value="tickets" count={account.tickets.length}>
              Tickets
            </TabsTrigger>
          ) : null}
          {showActivity ? (
            <TabsTrigger value="activity" count={timeline.length}>
              Activity &amp; Comms
            </TabsTrigger>
          ) : null}
          <TabsTrigger value="files" count={account.attachments.length}>
            Files
          </TabsTrigger>
          {showNotes ? (
            <TabsTrigger value="notes" count={noteCount}>
              Notes
            </TabsTrigger>
          ) : null}
          {showPeople ? (
            <TabsTrigger value="people" count={account.contacts.length}>
              People
            </TabsTrigger>
          ) : null}
        </TabsList>
      </div>

      <TabsContent value="overview" className="p-4">
        <div className="grid gap-5">
          {account.description ? (
            <div>
              <h3 className="text-[11px] font-semibold uppercase tracking-[0.06em] text-faint">About</h3>
              <p className="mt-1.5 max-w-3xl whitespace-pre-line text-[12.5px] leading-relaxed text-muted">
                {account.description}
              </p>
            </div>
          ) : null}
          <div>
            <h3 className="mb-3 text-[11px] font-semibold uppercase tracking-[0.06em] text-faint">Company details</h3>
            <dl className="grid grid-cols-2 gap-x-6 gap-y-4 md:grid-cols-3">
              <DetailField label="Industry">{account.industry}</DetailField>
              <DetailField label="Employees">{account.employees?.toLocaleString()}</DetailField>
              <DetailField label="Annual revenue">
                {account.annualRevenue ? format(account.annualRevenue) : null}
              </DetailField>
              <DetailField label="Phone">{account.phone}</DetailField>
              <DetailField label="Email">{account.email}</DetailField>
              <DetailField label="Website">
                {account.website ? (
                  <a
                    href={account.website}
                    target="_blank"
                    rel="noreferrer"
                    className="text-brand hover:underline"
                  >
                    {account.website.replace(/^https?:\/\//, "")}
                  </a>
                ) : null}
              </DetailField>
              <DetailField label="Address" className="md:col-span-2">
                {[account.street, account.city, account.state, account.postalCode, account.country]
                  .filter(Boolean)
                  .join(", ")}
              </DetailField>
              <DetailField label="Owner">{account.ownerName}</DetailField>
              <DetailField label="Created">{formatDate(account.createdAt, "long")}</DetailField>
              <DetailField label="Last updated">{formatDateTime(account.updatedAt)}</DetailField>
            </dl>
          </div>
        </div>
        <div className="mt-6 border-t border-border pt-4">
          <AuditTrail entries={account.audit} />
        </div>
      </TabsContent>

      {showDeals ? (
        <TabsContent value="deals">
          {account.deals.length ? (
            <div className="divide-y divide-border">
              {account.deals.map((deal) => (
                <Link
                  key={deal.id}
                  href={`/deals/${deal.id}`}
                  className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/50"
                >
                  <span className="size-1.5 shrink-0 rounded-full" style={{ backgroundColor: deal.stageColor }} />
                  <div className="min-w-0 flex-1">
                    <div className="truncate text-[12.5px] font-medium text-foreground">{deal.name}</div>
                    <div className="text-[10.5px] text-muted">
                      {deal.stageName} ·{" "}
                      {deal.expectedCloseDate ? `closes ${formatDate(deal.expectedCloseDate)}` : "no close date"}
                    </div>
                  </div>
                  <div className="text-right">
                    <div className="text-[12.5px] font-semibold tabular-nums">
                      {format(deal.amount, { compact: true })}
                    </div>
                    <StatusBadge status={deal.status} dot={false} className="mt-0.5" />
                  </div>
                </Link>
              ))}
            </div>
          ) : (
            <EmptyTab
              icon={<CircleDollarSign />}
              title="No deals yet"
              description="Create an opportunity to start tracking pipeline for this account."
              action={
                can("deals") ? (
                  <Button size="xs" variant="primary" onClick={actions.createDeal}>
                    <Plus className="size-3" /> Create deal
                  </Button>
                ) : undefined
              }
            />
          )}
        </TabsContent>
      ) : null}

      {showBilling ? (
        <TabsContent value="billing">
          {billingCount ? (
            <div className="divide-y divide-border">
              <BillingSection
                title="Quotes"
                count={account.quotes.length}
                action={
                  can("quotes") ? (
                    <Button size="xs" variant="secondary" onClick={actions.createQuote}>
                      <Plus className="size-3" /> New quote
                    </Button>
                  ) : null
                }
              >
                {account.quotes.length ? (
                  account.quotes.map((quote) => (
                    <Link
                      key={quote.id}
                      href={`/quotes/${quote.id}`}
                      className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/50"
                    >
                      <span className="font-mono text-[10.5px] text-faint">{quote.number}</span>
                      <span className="min-w-0 flex-1 text-[12.5px] text-foreground">
                        {formatDate(quote.issueDate)}
                      </span>
                      <span className="text-[12px] font-medium tabular-nums">{format(quote.total)}</span>
                      <StatusBadge status={quote.status} />
                    </Link>
                  ))
                ) : (
                  <p className="px-4 py-3 text-[11.5px] text-muted">No quotes yet.</p>
                )}
              </BillingSection>

              <BillingSection
                title="Invoices"
                count={account.invoices.length}
                action={
                  can("invoices") ? (
                    <Button size="xs" variant="secondary" onClick={actions.createInvoice}>
                      <Plus className="size-3" /> New invoice
                    </Button>
                  ) : null
                }
              >
                {account.invoices.length ? (
                  account.invoices.map((invoice) => (
                    <Link
                      key={invoice.id}
                      href={`/invoices/${invoice.id}`}
                      className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/50"
                    >
                      <span className="font-mono text-[10.5px] text-faint">{invoice.number}</span>
                      <span className="min-w-0 flex-1 text-[12.5px] text-foreground">
                        {formatDate(invoice.issueDate)}
                        {invoice.dueDate ? (
                          <span className="text-[10.5px] text-muted"> · due {formatDate(invoice.dueDate)}</span>
                        ) : null}
                      </span>
                      <span className="text-right">
                        <span className="block text-[12px] font-medium tabular-nums">{format(invoice.total)}</span>
                        {invoice.balanceDue > 0 ? (
                          <span className="block text-[10.5px] text-warning">
                            {format(invoice.balanceDue, { decimals: true })} due
                          </span>
                        ) : null}
                      </span>
                      <StatusBadge status={invoice.status} />
                    </Link>
                  ))
                ) : (
                  <p className="px-4 py-3 text-[11.5px] text-muted">No invoices yet.</p>
                )}
              </BillingSection>
            </div>
          ) : (
            <EmptyTab
              icon={<Receipt />}
              title="No quotes or invoices yet"
              description="Turn this relationship into revenue: send a quote, then bill it with an invoice."
              action={
                <div className="flex flex-wrap items-center justify-center gap-2">
                  {can("quotes") ? (
                    <Button size="xs" variant="primary" onClick={actions.createQuote}>
                      <Plus className="size-3" /> New quote
                    </Button>
                  ) : null}
                  {can("invoices") ? (
                    <Button size="xs" variant="outline" onClick={actions.createInvoice}>
                      <Receipt className="size-3" /> New invoice
                    </Button>
                  ) : null}
                </div>
              }
            />
          )}
        </TabsContent>
      ) : null}

      {showTickets ? (
        <TabsContent value="tickets">
          {account.tickets.length ? (
            <div className="divide-y divide-border">
              {account.tickets.map((ticket) => (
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
              title="No support tickets"
              description="When this client emails support, the thread lands here with its full history."
              action={
                can("tickets") ? (
                  <Button size="xs" variant="primary" onClick={actions.createTicket}>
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
              <Button size="xs" variant="secondary" onClick={actions.logActivity}>
                <Plus className="size-3" /> Log activity
              </Button>
            ) : null}
          </div>
          <div className="border-t border-border">
            <Timeline
              items={timeline}
              emptyAction={
                can("activities") ? (
                  <Button size="xs" variant="primary" onClick={actions.logActivity}>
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
          relatedType="Account"
          relatedId={account.id}
          attachments={account.attachments}
          onChanged={actions.refresh}
        />
      </TabsContent>

      {showNotes ? (
        <TabsContent value="notes">
          <NotesPanel relatedType="Account" relatedId={account.id} relatedName={account.name} />
        </TabsContent>
      ) : null}

      {showPeople ? (
        <TabsContent value="people">
          {account.contacts.length ? (
            <div className="divide-y divide-border">
              {account.contacts.map((contact) => (
                <Link
                  key={contact.id}
                  href={`/contacts/${contact.id}`}
                  className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/50"
                >
                  <span className="flex size-7 items-center justify-center rounded-full bg-surface-3 text-[10px] font-semibold text-muted">
                    {contact.fullName.split(" ").map((part) => part[0]).slice(0, 2).join("")}
                  </span>
                  <div className="min-w-0 flex-1">
                    <div className="truncate text-[12.5px] font-medium text-foreground">{contact.fullName}</div>
                    <div className="truncate text-[11px] text-muted">
                      {contact.title ?? "—"} · {contact.email ?? "No email"}
                    </div>
                  </div>
                  <span className="text-[10.5px] text-faint">Open 360°</span>
                </Link>
              ))}
            </div>
          ) : (
            <EmptyTab
              icon={<Users />}
              title="No contacts yet"
              description="Add the people you work with so every deal, ticket and email has a face."
              action={
                can("contacts") ? (
                  <Button size="xs" variant="primary" onClick={actions.addContact}>
                    <Plus className="size-3" /> Add contact
                  </Button>
                ) : undefined
              }
            />
          )}
        </TabsContent>
      ) : null}

      <div className="border-t border-border bg-surface-2/30 px-4 py-3">
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2 text-[10.5px] text-faint">
          {location ? <span>{location}</span> : null}
          <span className="inline-flex items-center gap-1">
            <Building2 className="size-3" /> {pluralize(account.contacts.length, "contact")}
          </span>
          <span className="inline-flex items-center gap-1">
            <FileText className="size-3" /> {pluralize(account.quotes.length, "quote")}
          </span>
          {account.tags.length ? (
            <span className="ml-auto flex flex-wrap gap-1">
              {account.tags.map((tag) => (
                <Badge key={tag} tone="outline">
                  {tag}
                </Badge>
              ))}
            </span>
          ) : null}
        </div>
      </div>
    </Tabs>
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

function BillingSection({
  title,
  count,
  action,
  children,
}: {
  title: string;
  count: number;
  action?: React.ReactNode;
  children: React.ReactNode;
}) {
  return (
    <section>
      <div className="flex items-center justify-between gap-3 bg-surface-2/40 px-4 py-2">
        <h3 className="text-[11px] font-semibold uppercase tracking-[0.06em] text-faint">
          {title} <span className="tabular-nums text-muted">{count}</span>
        </h3>
        {action}
      </div>
      <div className="divide-y divide-border">{children}</div>
    </section>
  );
}
