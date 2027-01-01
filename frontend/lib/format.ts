import type { RateTerms } from "@/lib/api"

let currency = "NPR"
let timeZone: string | undefined

/** Set once the club's settings are loaded. Times are always shown in the club's time zone. */
export function setFormats(club: { currency?: string | null; timeZone?: string | null }) {
  currency = club.currency || "NPR"
  timeZone = club.timeZone || undefined
}

export function money(amount: number) {
  const text = amount.toLocaleString("en-IN", { minimumFractionDigits: 2, maximumFractionDigits: 2 })
  return `${currency === "NPR" ? "Rs" : currency} ${text}`
}

export const clockTime = (iso: string) => new Date(iso).toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit", timeZone })

export const dateTime = (iso: string) =>
  new Date(iso).toLocaleString("en-GB", { day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit", timeZone })

export function duration(fromIso: string, toMs: number) {
  const total = Math.max(0, Math.floor((toMs - new Date(fromIso).getTime()) / 1000))
  const two = (n: number) => String(n).padStart(2, "0")
  return `${two(Math.floor(total / 3600))}:${two(Math.floor((total % 3600) / 60))}:${two(total % 60)}`
}

const plainNumber = (n: number) => n.toLocaleString("en-IN", { maximumFractionDigits: 4 })

export const rateText = (r: RateTerms) => `${currency === "NPR" ? "Rs" : currency} ${plainNumber(r.ratePerMinute)} per minute`

export function minimumText(r: RateTerms) {
  if (r.minimumType === 1) return r.minimumMinutes > 0 ? `Minimum ${r.minimumMinutes} minutes (${money(r.minimumMinutes * r.ratePerMinute)})` : "No minimum charge"
  return r.minimumAmount > 0 ? `Minimum ${money(r.minimumAmount)}` : "No minimum charge"
}
