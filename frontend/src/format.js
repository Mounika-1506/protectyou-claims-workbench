export const OPEN = ["New", "UnderReview", "AwaitingDocuments"];
export const STATUSES = [...OPEN, "Approved", "Rejected", "Settled", "Closed"];
export const PRIORITIES = ["Critical", "High", "Medium", "Low"];

export const humanize = (s) => s.replace(/([a-z])([A-Z])/g, "$1 $2");

export const money = (amount, currency) =>
  new Intl.NumberFormat(undefined, { style: "currency", currency, maximumFractionDigits: 0 }).format(amount);

// The API sends UTC times without "Z", which JavaScript would read as local time.
export const utc = (value) => new Date(/Z$|[+-]\d\d:\d\d$/.test(value) ? value : value + "Z");

export function slaLabel(sla, isOverdue, status, now = Date.now()) {
  if (!OPEN.includes(status)) return "–";
  const ms = utc(sla).getTime() - now;
  const hours = Math.max(Math.floor(Math.abs(ms) / 3600000), 1);
  const span = hours >= 24 ? `${Math.floor(hours / 24)}d` : `${hours}h`;
  return isOverdue || ms < 0 ? `Overdue ${span}` : `Due in ${span}`;
}
