"use client";

import useSWR, { mutate as globalMutate, type SWRConfiguration } from "swr";
import type {
  AccountDetail,
  AccountListItem,
  Activity,
  Attachment,
  AutomationRule,
  AutonomousInsights,
  AutonomousSettings,
  Board,
  CalendarEvent,
  CannedResponse,
  ContactDetail,
  ContactListItem,
  CustomField,
  DashboardData,
  DealDetail,
  DealListItem,
  DuplicateCandidate,
  EmailAccount,
  EmailMessage,
  EmailStatusSummary,
  EmailSuppression,
  HostSignIn,
  InvoiceDetail,
  InvoiceListItem,
  InvoiceSummary,
  LeadDetail,
  LeadListItem,
  Me,
  ModulesResponse,
  NotificationFeed,
  Organization,
  Paged,
  Pipeline,
  Product,
  QuoteDetail,
  QuoteListItem,
  ReportData,
  SearchResult,
  TicketDetail,
  TicketListItem,
  User,
} from "./types";

export class ApiError extends Error {
  status: number;
  details?: unknown;

  constructor(message: string, status: number, details?: unknown) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.details = details;
  }
}

type Method = "GET" | "POST" | "PUT" | "PATCH" | "DELETE";

interface RequestOptions {
  method?: Method;
  body?: unknown;
  signal?: AbortSignal;
  redirectOnUnauthorized?: boolean;
}

let redirectingToLogin = false;

export async function api<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = "GET", body, signal, redirectOnUnauthorized = true } = options;
  const formData = typeof FormData !== "undefined" && body instanceof FormData;
  const response = await fetch(`/api/v1${path}`, {
    method,
    credentials: "include",
    signal,
    headers: body !== undefined && !formData ? { "Content-Type": "application/json" } : undefined,
    body: body !== undefined ? (formData ? (body as FormData) : JSON.stringify(body)) : undefined,
  });

  if (response.status === 401 && redirectOnUnauthorized && typeof window !== "undefined") {
    if (!redirectingToLogin) {
      redirectingToLogin = true;
      // Clear the rejected cookie first; otherwise the proxy sees it and bounces /login back here forever.
      await fetch("/api/v1/auth/logout", { method: "POST", credentials: "include" }).catch(() => undefined);
      const next = `${window.location.pathname}${window.location.search}`;
      // A full reload is intended: it drops every cached SWR entry from the expired session.
      // eslint-disable-next-line @next/next/no-location-assign-relative-destination
      window.location.href = `/login?next=${encodeURIComponent(next)}`;
    }
    throw new ApiError("Session expired", 401);
  }

  if (response.status === 204) return undefined as T;

  const contentType = response.headers.get("content-type") ?? "";
  const payload = contentType.includes("application/json")
    ? await response.json().catch(() => null)
    : await response.text();

  if (!response.ok) {
    const message =
      (payload && typeof payload === "object" && "message" in payload && String(payload.message)) ||
      (typeof payload === "string" && payload) ||
      `Request failed (${response.status})`;
    throw new ApiError(message, response.status, payload);
  }

  return payload as T;
}

/** Presents the host platform's one-time code. A sign-in code starts the session; a link code asks to link first. */
export function redeemHostCode(code: string) {
  return api<HostSignIn>("/integrations/sso/exchange", {
    method: "POST",
    body: { code },
    redirectOnUnauthorized: false,
  });
}

/** Completes a link once the person has signed in to the CRM themselves. */
export function linkHostCode(code: string) {
  return api<HostSignIn>("/integrations/sso/link", {
    method: "POST",
    body: { code },
    redirectOnUnauthorized: false,
  });
}

export const fetcher = <T,>(path: string) => api<T>(path);

function useResource<T>(path: string | null, config?: SWRConfiguration<T>) {
  return useSWR<T>(path, fetcher, config);
}

export function useMe() {
  return useResource<Me>("/auth/me");
}

export function useModules() {
  return useResource<ModulesResponse>("/modules");
}

export function useDashboard() {
  return useResource<DashboardData>("/dashboard");
}

export function useAccounts(
  params: Record<string, string | number | undefined | null> = {},
  options: { enabled?: boolean; config?: SWRConfiguration<Paged<AccountListItem>> } = {},
) {
  return useResource<Paged<AccountListItem>>(
    options.enabled === false ? null : `/accounts${query(params)}`,
    options.config,
  );
}

export function useAccount(id?: string | null) {
  return useResource<AccountDetail>(id ? `/accounts/${id}` : null);
}

export function useContacts(
  params: Record<string, string | number | undefined | null> = {},
  options: { enabled?: boolean; config?: SWRConfiguration<Paged<ContactListItem>> } = {},
) {
  return useResource<Paged<ContactListItem>>(
    options.enabled === false ? null : `/contacts${query(params)}`,
    options.config,
  );
}

export function useContact(id?: string | null) {
  return useResource<ContactDetail>(id ? `/contacts/${id}` : null);
}

export function useLeads(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Paged<LeadListItem>>(`/leads${query(params)}`);
}

export function useLead(id?: string | null) {
  return useResource<LeadDetail>(id ? `/leads/${id}` : null);
}

export function useBoard(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Board>(`/deals/board${query(params)}`);
}

export function useDeals(
  params: Record<string, string | number | undefined | null> = {},
  options: { enabled?: boolean; config?: SWRConfiguration<Paged<DealListItem>> } = {},
) {
  return useResource<Paged<DealListItem>>(
    options.enabled === false ? null : `/deals${query(params)}`,
    options.config,
  );
}

export function useDeal(id?: string | null) {
  return useResource<DealDetail>(id ? `/deals/${id}` : null);
}

export function useActivities(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Paged<Activity>>(`/activities${query(params)}`);
}

export function useTickets(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Paged<TicketListItem>>(`/tickets${query(params)}`);
}

export function useTicket(id?: string | null) {
  return useResource<TicketDetail>(id ? `/tickets/${id}` : null);
}

export function usePipelines() {
  return useResource<Pipeline[]>("/pipelines");
}

export function useProducts() {
  return useResource<Product[]>("/products");
}

export function useQuotes(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Paged<QuoteListItem>>(`/quotes${query(params)}`);
}

export function useQuote(id?: string | null) {
  return useResource<QuoteDetail>(id ? `/quotes/${id}` : null);
}

export function useInvoices(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Paged<InvoiceListItem>>(`/invoices${query(params)}`);
}

export function useInvoice(id?: string | null) {
  return useResource<InvoiceDetail>(id ? `/invoices/${id}` : null);
}

export function useInvoiceSummary() {
  return useResource<InvoiceSummary>("/invoices/summary");
}

export function useCalendarEvents(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<CalendarEvent[]>(`/activities/calendar${query(params)}`);
}

export function useCannedResponses(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<CannedResponse[]>(`/canned-responses${query(params)}`);
}

export function useAutomations() {
  return useResource<AutomationRule[]>("/automations");
}

export function useEmailAccounts(
  options: { enabled?: boolean; config?: SWRConfiguration<EmailAccount[]> } = {},
) {
  return useResource<EmailAccount[]>(
    options.enabled === false ? null : "/email/accounts",
    options.config,
  );
}

export function useEmailStatus() {
  return useResource<EmailStatusSummary>("/email/status", { refreshInterval: 60_000 });
}

export function useEmailOutbox(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Paged<EmailMessage>>(`/email/outbox${query(params)}`);
}

export function useInboundEmail(params: Record<string, string | number | boolean | undefined | null> = {}) {
  return useResource<Paged<EmailMessage>>(`/email/inbound${query(params as Record<string, string | number | undefined | null>)}`);
}

export function useEmailSuppressions(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Paged<EmailSuppression>>(`/email/suppressions${query(params)}`);
}

export function useAttachments(
  relatedType?: string | null,
  relatedId?: string | null,
  options: { enabled?: boolean; config?: SWRConfiguration<Attachment[]> } = {},
) {
  return useResource<Attachment[]>(
    options.enabled === false || !relatedType || !relatedId
      ? null
      : `/attachments${query({ relatedType, relatedId })}`,
    options.config,
  );
}

export function useCustomFields(entityType?: string) {
  return useResource<CustomField[]>(entityType ? `/custom-fields?entityType=${entityType}` : "/custom-fields");
}

export function useUsers() {
  return useResource<User[]>("/users");
}

export function useAllUsers() {
  return useResource<User[]>("/users?includeInactive=true");
}

export function useOrganization() {
  return useResource<Organization>("/organization");
}

export function useNotifications() {
  return useResource<NotificationFeed>("/notifications", { refreshInterval: 60_000 });
}

export function useSearch(query: string) {
  return useResource<SearchResult>(query.trim().length > 1 ? `/search?q=${encodeURIComponent(query.trim())}` : null);
}

export function useReports() {
  return useResource<ReportData>("/reports/summary");
}

export function useAutonomousInsights() {
  return useResource<AutonomousInsights>("/autonomous/insights", { refreshInterval: 60_000 });
}

export function useAutonomousSettings() {
  return useResource<AutonomousSettings>("/autonomous/settings");
}

export function useDuplicates(params: Record<string, string | number | undefined | null> = {}) {
  return useResource<Paged<DuplicateCandidate>>(
    `/duplicates${query({ status: "Pending", pageSize: 50, ...params })}`,
  );
}

export function query(params: Record<string, string | number | undefined | null>) {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== null && value !== "") search.set(key, String(value));
  }
  const result = search.toString();
  return result ? `?${result}` : "";
}

export async function mutate<T>(path: string, method: Method, body?: unknown) {
  return api<T>(path, { method, body });
}

export async function uploadAttachment(file: File, relatedType: string, relatedId: string) {
  const form = new FormData();
  form.append("relatedType", relatedType);
  form.append("relatedId", relatedId);
  form.append("isPublicPortalVisible", "false");
  form.append("file", file);

  const uploaded = await api<Attachment>("/attachments", { method: "POST", body: form });
  await globalMutate((key) => typeof key === "string" && key.startsWith("/attachments"));
  return uploaded;
}

export async function deleteAttachment(id: string) {
  await mutate(`/attachments/${id}`, "DELETE");
  await globalMutate((key) => typeof key === "string" && key.startsWith("/attachments"));
}

export function download(path: string) {
  if (typeof window !== "undefined") window.open(`/api/v1${path}`, "_blank");
}
