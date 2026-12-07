"use client";
import { createContext, useContext, useMemo } from "react";
import { useMe } from "@/lib/api";
import { money } from "@/lib/utils";
import { DEFAULT_CURRENCY } from "@/lib/currency";

interface MoneyContextValue {
  currency: string;
  format: (value?: number | null, opts?: { compact?: boolean; decimals?: boolean }) => string;
}

const MoneyContext = createContext<MoneyContextValue>({
  currency: DEFAULT_CURRENCY,
  format: (value, opts) => money(value, DEFAULT_CURRENCY, opts),
});

export function useMoney() {
  return useContext(MoneyContext);
}

export function MoneyProvider({ children }: { children: React.ReactNode }) {
  const { data: me } = useMe();
  const currency = me?.organization.currency ?? DEFAULT_CURRENCY;
  const value = useMemo<MoneyContextValue>(
    () => ({ currency, format: (v, opts) => money(v, currency, opts) }),
    [currency],
  );
  return <MoneyContext.Provider value={value}>{children}</MoneyContext.Provider>;
}
