"use client";

import { InfoTip } from "@/components/ui/info-tip";

export function KpiCard({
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
  tone?: "default" | "brand" | "success" | "warning" | "danger";
}) {
  const toneClass = {
    default: "text-foreground",
    brand: "text-brand",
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
