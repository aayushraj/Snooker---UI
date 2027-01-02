import { byFrame, type DiscountTerms, type RateTerms } from "@/lib/api"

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

const price = (n: number) => `${currency === "NPR" ? "Rs" : currency} ${plainNumber(n)}`

export const rateText = (r: RateTerms) => (r.chargeBy === byFrame ? `${price(r.ratePerFrame)} per frame` : `${price(r.ratePerMinute)} per minute`)

export function minimumText(r: RateTerms) {
  const minimum = r.minimumType === 1 ? r.minimumMinutes * r.ratePerMinute : r.minimumAmount
  if (r.chargeBy === byFrame || minimum <= 0) return "No minimum charge"
  return r.minimumType === 1 ? `Minimum ${r.minimumMinutes} minutes (${money(minimum)})` : `Minimum ${money(minimum)}`
}

export const framesText = (n: number) => `${n} ${n === 1 ? "frame" : "frames"}`

/** "20 min, Rs 100.00" */
export const partText = (p: { chargeBy: number; frames: number; playedMinutes: number; amount: number }) =>
  `${p.chargeBy === byFrame ? framesText(p.frames) : `${p.playedMinutes} min`}, ${money(p.amount)}`

/** "04:59" until then */
export const countdown = (untilIso: string, now: number) => duration(new Date(now).toISOString(), Math.max(now, Date.parse(untilIso))).replace(/^00:/, "")

/** "Sunday 3 January" in the club */
export const clubDay = (iso: string) => new Date(iso).toLocaleDateString("en-GB", { weekday: "long", day: "numeric", month: "long", timeZone })

/** The club's local time as a date and time field needs it: 2027-01-31T18:30 */
export const clubLocal = (iso: string) =>
  new Date(iso).toLocaleString("sv-SE", { year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", timeZone }).replace(" ", "T")

/** "10% off table time" */
export function discountText(d: DiscountTerms) {
  if (d.discountValue === 0) return "No discount"
  const on = { 1: "table time", 2: "table time, food and drinks", 3: "everything" }[d.discountScope]
  return `${d.discountType === 1 ? `${plainNumber(d.discountValue)}%` : price(d.discountValue)} off ${on}`
}

/** "3 Jan 2027" in the club */
export const shortDay = (iso: string) => new Date(iso).toLocaleDateString("en-GB", { day: "numeric", month: "short", year: "numeric", timeZone })
