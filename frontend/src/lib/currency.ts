export interface CurrencyOption {
  code: string;
  label: string;
  symbol: string;
}

/** BDT first: it is the product default. */
export const CURRENCIES: CurrencyOption[] = [
  { code: "BDT", label: "Bangladeshi Taka", symbol: "৳" },
  { code: "USD", label: "US Dollar", symbol: "$" },
  { code: "EUR", label: "Euro", symbol: "€" },
  { code: "GBP", label: "British Pound", symbol: "£" },
  { code: "INR", label: "Indian Rupee", symbol: "₹" },
  { code: "AED", label: "UAE Dirham", symbol: "د.إ" },
  { code: "SAR", label: "Saudi Riyal", symbol: "﷼" },
  { code: "MYR", label: "Malaysian Ringgit", symbol: "RM" },
  { code: "SGD", label: "Singapore Dollar", symbol: "S$" },
  { code: "PKR", label: "Pakistani Rupee", symbol: "₨" },
  { code: "LKR", label: "Sri Lankan Rupee", symbol: "Rs" },
  { code: "NPR", label: "Nepalese Rupee", symbol: "₨" },
  { code: "CAD", label: "Canadian Dollar", symbol: "CA$" },
  { code: "AUD", label: "Australian Dollar", symbol: "A$" },
  { code: "JPY", label: "Japanese Yen", symbol: "¥" },
];

export const DEFAULT_CURRENCY = "BDT";

const symbolByCode = new Map(CURRENCIES.map((c) => [c.code, c.symbol]));

export function currencySymbol(code: string): string {
  const upper = (code || DEFAULT_CURRENCY).toUpperCase();
  return symbolByCode.get(upper) ?? `${upper} `;
}