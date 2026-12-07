import {
  Activity, BarChart3, Building2, CalendarDays, CircleDollarSign, Contact,
  FileText, LayoutDashboard, LifeBuoy, Package, Receipt, Sparkles, Settings,
  type LucideIcon,
} from "lucide-react";
import type { Role } from "./types";

export type ModuleKey = "accounts" | "contacts" | "leads" | "deals" | "activities" | "calendar" | "tickets" | "quotes" | "invoices" | "products" | "reports";

export interface NavItem {
  href: string;
  label: string;
  icon: LucideIcon;
  moduleKey?: ModuleKey;
  roles?: Role[];
  guideKey: string;
  description: string;
}

export interface NavSection {
  label: string;
  items: NavItem[];
  defaultOpen?: boolean;
}

export const NAV_SECTIONS: NavSection[] = [
  { label: "Workspace", defaultOpen: true, items: [
    { href: "/dashboard", label: "Dashboard", icon: LayoutDashboard, guideKey: "dashboard", description: "Your daily command centre" },
    { href: "/accounts", label: "Accounts", icon: Building2, moduleKey: "accounts", guideKey: "accounts", description: "Companies and clients" },
    { href: "/contacts", label: "Contacts", icon: Contact, moduleKey: "contacts", guideKey: "contacts", description: "People you work with" },
    { href: "/leads", label: "Leads", icon: Sparkles, moduleKey: "leads", guideKey: "leads", description: "Unqualified opportunities" },
    { href: "/deals", label: "Deals", icon: CircleDollarSign, moduleKey: "deals", guideKey: "deals", description: "Pipeline and revenue" },
    { href: "/activities", label: "Activities", icon: Activity, moduleKey: "activities", guideKey: "activities", description: "Tasks, calls and notes" },
    { href: "/calendar", label: "Calendar", icon: CalendarDays, moduleKey: "calendar", guideKey: "calendar", description: "Your schedule" },
  ] },
  { label: "Customer success", defaultOpen: true, items: [
    { href: "/tickets", label: "Tickets", icon: LifeBuoy, moduleKey: "tickets", guideKey: "tickets", description: "Support inbox" },
    { href: "/quotes", label: "Quotes", icon: FileText, moduleKey: "quotes", guideKey: "quotes", description: "Proposals and pricing" },
    { href: "/invoices", label: "Invoices", icon: Receipt, moduleKey: "invoices", guideKey: "invoices", description: "Billing and payments" },
    { href: "/products", label: "Products", icon: Package, moduleKey: "products", guideKey: "products", description: "Catalog and pricing" },
  ] },
  { label: "Insights", defaultOpen: true, items: [
    { href: "/reports", label: "Reports", icon: BarChart3, moduleKey: "reports", guideKey: "reports", description: "Performance analytics" },
  ] },
];

export const SETTINGS_ITEM: NavItem = {
  href: "/settings", label: "Settings", icon: Settings, guideKey: "settings",
  description: "Profile, team and workspace",
};

export const QUICK_CREATE: { href: string; label: string; icon: LucideIcon; moduleKey?: ModuleKey }[] = [
  { href: "/accounts", label: "Account", icon: Building2, moduleKey: "accounts" },
  { href: "/contacts", label: "Contact", icon: Contact, moduleKey: "contacts" },
  { href: "/leads", label: "Lead", icon: Sparkles, moduleKey: "leads" },
  { href: "/deals", label: "Deal", icon: CircleDollarSign, moduleKey: "deals" },
  { href: "/tickets", label: "Ticket", icon: LifeBuoy, moduleKey: "tickets" },
  { href: "/quotes", label: "Quote", icon: FileText, moduleKey: "quotes" },
];

export function navItemForPath(pathname: string): NavItem | undefined {
  const all = [...NAV_SECTIONS.flatMap((s) => s.items), SETTINGS_ITEM];
  return all.find((item) => pathname === item.href || pathname.startsWith(`${item.href}/`));
}

export function filterNav(
  sections: NavSection[],
  opts: { role: Role; enabled: Record<string, boolean> },
): NavSection[] {
  return sections
    .map((section) => ({
      ...section,
      items: section.items.filter((item) => {
        if (item.roles && !item.roles.includes(opts.role)) return false;
        if (item.moduleKey && opts.enabled[item.moduleKey] === false) return false;
        return true;
      }),
    }))
    .filter((section) => section.items.length > 0);
}
