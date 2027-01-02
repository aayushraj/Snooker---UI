import { byFrame, byMinute, type RateTerms } from "@/lib/api"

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

export const rateText = (r: RateTerms) =>
  [r.chargeBy !== byFrame && `${price(r.ratePerMinute)} per minute`, r.chargeBy !== byMinute && `${price(r.ratePerFrame)} per frame`].filter(Boolean).join(" or ")

export function minimumText(r: RateTerms) {
  const minimum = r.minimumType === 1 ? r.minimumMinutes * r.ratePerMinute : r.minimumAmount
  if (r.chargeBy === byFrame || minimum <= 0) return "No minimum charge"
  const text = r.minimumType === 1 ? `Minimum ${r.minimumMinutes} minutes (${money(minimum)})` : `Minimum ${money(minimum)}`
  return r.chargeBy === byMinute ? text : `${text} by the minute`
}

export const framesText = (n: number) => `${n} ${n === 1 ? "frame" : "frames"}`

/** "20 min, Rs 100.00" */
export const partText = (p: { chargeBy: number; frames: number; playedMinutes: number; amount: number }) =>
  `${p.chargeBy === byFrame ? framesText(p.frames) : `${p.playedMinutes} min`}, ${money(p.amount)}`
