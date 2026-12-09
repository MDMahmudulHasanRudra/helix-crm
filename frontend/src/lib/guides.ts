import { navItemForPath } from "./navigation";

export interface GuideAction {
  label: string;
  description?: string;
}

export interface GuideShortcut {
  keys: string;
  label: string;
}

export interface GuideEntry {
  key: string;
  title: string;
  what: string;
  how: string;
  actions: GuideAction[];
  shortcuts?: GuideShortcut[];
  related?: string[];
}

export const GUIDES: Record<string, GuideEntry> = {
  dashboard: {
    key: "dashboard",
    title: "Dashboard",
    what: "Your daily command centre: a live snapshot of pipeline, revenue, activity and support across the workspace.",
    how: "Start here each morning to see what needs attention, then open a module to act on it.",
    actions: [
      { label: "Scan the KPI row", description: "Check won revenue, open pipeline and ticket load at a glance." },
      { label: "Review today's agenda", description: "See the calls, tasks and meetings that are due next." },
      { label: "Follow up on at-risk deals", description: "Open a quiet deal and log the next step." },
    ],
    shortcuts: [
      { keys: "⌘K", label: "Search records and quick actions" },
      { keys: "⌘,", label: "Open settings" },
    ],
    related: ["Deals", "Activities", "Tickets"],
  },
  accounts: {
    key: "accounts",
    title: "Accounts",
    what: "Accounts are the companies you sell to and support, with their people, deals, billing and history collected in one workspace.",
    how: "Open an account to see the whole relationship: health and KPIs at the top, then work the tabs — Overview, Deals, Quotes & Invoices, Tickets, Activity & Comms, Files, Notes and People — without leaving the page.",
    actions: [
      { label: "Read the KPI row", description: "Open pipeline, won revenue, outstanding AR and open tickets are one glance away." },
      { label: "Work the tabs", description: "Jump between deals, billing, tickets, activity, files, notes and people on the same record." },
      { label: "Use quick actions", description: "Log an activity, schedule a meeting, or start a deal, quote, invoice or ticket." },
      { label: "Capture notes", description: "Keep decisions and renewal context in the Notes tab so the team stays in sync." },
    ],
    related: ["Contacts", "Deals", "Activities"],
  },
  contacts: {
    key: "contacts",
    title: "Contacts",
    what: "Contacts are the individual people at your accounts: buyers, champions and day-to-day counterparts, each with their own 360° record.",
    how: "Open a contact to see the whole relationship on one page: identity, KPIs, then the tabs — Overview, Deals, Tickets, Activity & Comms, Files and Notes. Quick actions start an email, call, deal or ticket from the same record.",
    actions: [
      { label: "Create a contact", description: "Link the person to an account and set their role." },
      { label: "Confirm contact details", description: "Keep the email and phone current for follow-ups." },
      { label: "Read the KPI row", description: "Open deals, open pipeline, open tickets and last touch show relationship health at a glance." },
      { label: "Work the tabs", description: "Review deals, tickets, activity and comms, files and notes without leaving the contact." },
      { label: "Use quick actions", description: "Email, call, log an activity, schedule, create a deal or ticket, or jump to the account." },
    ],
    related: ["Accounts", "Deals", "Activities"],
  },
  leads: {
    key: "leads",
    title: "Leads",
    what: "Leads are unqualified opportunities captured from forms, events or outbound work before they become deals.",
    how: "Work the lead list, qualify each lead, then convert the good ones into an account, contact and deal in one step.",
    actions: [
      { label: "Capture a lead", description: "Use New lead to record the source and contact details." },
      { label: "Qualify or disqualify", description: "Update the status so the team knows what is worth pursuing." },
      { label: "Convert a qualified lead", description: "Turn it into an account, contact and deal together." },
    ],
    related: ["Deals", "Accounts", "Activities"],
  },
  deals: {
    key: "deals",
    title: "Deals",
    what: "Deals track revenue opportunities through your pipeline from the first conversation to closed won.",
    how: "Move each deal through its stages, keep the amount and close date current, and log the next step so nothing stalls.",
    actions: [
      { label: "Create a deal", description: "Start from a lead or account and set the amount and close date." },
      { label: "Advance the stage", description: "Move the deal forward as the buyer commits." },
      { label: "Log the next step", description: "Add the next activity before you leave the record." },
    ],
    shortcuts: [
      { keys: "⌘K", label: "Find a deal from anywhere" },
      { keys: "/", label: "Open the command palette" },
    ],
    related: ["Accounts", "Quotes", "Activities"],
  },
  activities: {
    key: "activities",
    title: "Activities",
    what: "Activities are the tasks, calls, emails and notes that move work forward across every module.",
    how: "Log what happened and what is next, then work the list by due date so follow-ups never slip.",
    actions: [
      { label: "Log a call or note", description: "Capture the outcome from any record in the workspace." },
      { label: "Create a task", description: "Give it a due date and an owner so it is not missed." },
      { label: "Work the list", description: "Complete items by due date and reschedule the rest." },
    ],
    related: ["Calendar", "Deals", "Contacts"],
  },
  calendar: {
    key: "calendar",
    title: "Calendar",
    what: "Calendar shows your scheduled calls, meetings and follow-ups alongside your task due dates.",
    how: "Use the month and agenda views to plan the week, then open an event to see the record it belongs to.",
    actions: [
      { label: "Plan the week", description: "Switch between month and agenda views." },
      { label: "Open an event", description: "Review the linked account, contact or deal." },
      { label: "Schedule the next touchpoint", description: "Book the follow-up while you are on the record." },
    ],
    related: ["Activities", "Deals"],
  },
  tickets: {
    key: "tickets",
    title: "Tickets",
    what: "Tickets are your support inbox: customer issues tracked from the first report through to resolution.",
    how: "Triage new tickets, assign an owner and priority, then reply and move them through status until resolved.",
    actions: [
      { label: "Triage the queue", description: "Sort open tickets by priority and age." },
      { label: "Assign an owner", description: "Give each ticket a clear person responsible." },
      { label: "Reply and resolve", description: "Answer the customer, then set the final status." },
    ],
    related: ["Contacts", "Accounts", "Reports"],
  },
  quotes: {
    key: "quotes",
    title: "Quotes",
    what: "Quotes are priced proposals you send to customers, built from products and linked to a deal.",
    how: "Create a quote from a deal, add line items and discounts, then send it and track acceptance.",
    actions: [
      { label: "Create a quote", description: "Start from a deal so the customer and amount carry over." },
      { label: "Add products", description: "Adjust quantities and discounts on each line." },
      { label: "Send and record the outcome", description: "Track whether the customer accepts or asks for changes." },
    ],
    related: ["Deals", "Products", "Invoices"],
  },
  invoices: {
    key: "invoices",
    title: "Invoices",
    what: "Invoices turn accepted work into billing, with payment status tracked against each customer.",
    how: "Raise an invoice from a quote or deal, send it, then record payments as they arrive.",
    actions: [
      { label: "Create an invoice", description: "Bill a closed deal or an accepted quote." },
      { label: "Send it to billing", description: "Use the billing contact on the account." },
      { label: "Record a payment", description: "Log payments against the outstanding balance." },
    ],
    related: ["Quotes", "Accounts", "Reports"],
  },
  products: {
    key: "products",
    title: "Products",
    what: "Products are the catalog of what you sell, with pricing and descriptions reused across quotes and invoices.",
    how: "Keep the catalog current, then add products as line items when you build a quote or invoice.",
    actions: [
      { label: "Add a product", description: "Set its name, price and description." },
      { label: "Organise the catalog", description: "Group products so quoting stays quick." },
      { label: "Use it on a quote", description: "Pick the product as a line item when building a proposal." },
    ],
    related: ["Quotes", "Invoices"],
  },
  reports: {
    key: "reports",
    title: "Reports",
    what: "Reports turn workspace activity into revenue, pipeline, team and support performance analytics.",
    how: "Choose a date range, read the KPI row, then drill into the charts to see where the business is winning or losing.",
    actions: [
      { label: "Set the range", description: "Pick the period you want to review." },
      { label: "Compare pipeline and revenue", description: "Check open pipeline against what has been won." },
      { label: "Export for review", description: "Download deals or quotes for an offline conversation." },
    ],
    related: ["Deals", "Tickets", "Dashboard"],
  },
  settings: {
    key: "settings",
    title: "Settings",
    what: "Settings is where you manage your profile, team access and workspace configuration.",
    how: "Work through the tabs to update your details, invite teammates, configure modules and set workspace defaults.",
    actions: [
      { label: "Update your profile", description: "Keep your name, email and password current." },
      { label: "Invite teammates", description: "Add people and give them the right role." },
      { label: "Configure the workspace", description: "Enable modules and set defaults for everyone." },
    ],
    related: ["Dashboard"],
  },
};

export function guideForPath(pathname: string): GuideEntry | undefined {
  const item = navItemForPath(pathname);
  return item ? GUIDES[item.guideKey] : undefined;
}
