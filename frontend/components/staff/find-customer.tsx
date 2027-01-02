"use client"

import * as React from "react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Confirm } from "@/components/staff/confirm"
import { api, type CustomerRow, post } from "@/lib/api"

/** The customers that match what is typed, a moment after the last key. */
export function useCustomers(text: string, toCheck: boolean, version: unknown) {
  const [found, setFound] = React.useState<CustomerRow[] | null>(null)
  const { text: query, toCheck: only } = useLater(text, toCheck)
  React.useEffect(() => {
    let current = true // a slow earlier answer must not replace a newer one
    api<CustomerRow[]>(`/customers?q=${encodeURIComponent(query)}&toCheck=${only}`).then((rows) => current && setFound(rows)).catch(() => {})
    return () => {
      current = false
    }
  }, [query, only, version])
  return found
}

function useLater(text: string, toCheck: boolean) {
  const [value, setValue] = React.useState({ text, toCheck })
  React.useEffect(() => {
    const timer = window.setTimeout(() => setValue({ text, toCheck }), 250)
    return () => window.clearTimeout(timer)
  }, [text, toCheck])
  return value
}

/** Find a registered customer, or register one with a name and a phone number. */
export function FindCustomer({ title, description, search = "", current, onPick, onClose }: {
  title: string
  description?: string
  /** What to look for first. */
  search?: string
  /** The customer chosen now, who can be taken away again. */
  current?: string
  onPick: (customer: { customerId: number; fullName: string; mobile: string | null } | null) => Promise<unknown> | void
  onClose: () => void
}) {
  const [text, setText] = React.useState(search)
  const [chosen, setChosen] = React.useState<CustomerRow | null>(null)
  const [adding, setAdding] = React.useState(false)
  const [form, setForm] = React.useState({ fullName: "", mobile: "" })
  const found = useCustomers(text, false, 0)
  const shown = text.trim() ? found : []
  const pick = async () => {
    if (!adding) return onPick(chosen)
    const customerId = await post<number>("/customers", form)
    // Registered now: if the next step is refused, this person is found by the search.
    setAdding(false)
    setText(form.mobile)
    return onPick({ customerId, ...form })
  }
  return (
    <Confirm title={title} description={description} action={adding ? "Register and choose" : "Choose"} disabled={!adding && !chosen} onClose={onClose} onConfirm={async () => pick()}
      extra={current ? { label: `Remove ${current}`, onClick: async () => onPick(null) } : undefined}>
      {adding ? (
        <>
          <div className="space-y-2">
            <Label htmlFor="new-name">Full name</Label>
            <Input id="new-name" required autoFocus maxLength={100} value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} />
          </div>
          <div className="space-y-2">
            <Label htmlFor="new-mobile">Phone number</Label>
            <Input id="new-mobile" required type="tel" maxLength={20} value={form.mobile} onChange={(e) => setForm({ ...form, mobile: e.target.value })} />
          </div>
          <Button type="button" variant="link" className="h-11 justify-self-start px-0" onClick={() => setAdding(false)}>
            Search instead
          </Button>
        </>
      ) : (
        <>
          <div className="space-y-2">
            <Label htmlFor="find-customer">Name, phone or member number</Label>
            <Input id="find-customer" type="search" autoFocus autoComplete="off" maxLength={100} value={text}
              onChange={(e) => { setText(e.target.value); setChosen(null) }}
              onKeyDown={(e) => {
                if (e.key !== "Enter" || chosen) return
                e.preventDefault()
                if (shown?.length === 1) setChosen(shown[0])
              }} />
          </div>
          {shown && shown.length > 0 && (
            <div role="radiogroup" aria-label="Customers" className="max-h-[35svh] space-y-2 overflow-y-auto">
              {shown.map((c) => (
                <button key={c.customerId} type="button" role="radio" aria-checked={chosen?.customerId === c.customerId} onClick={() => setChosen(c)}
                  className={`block w-full rounded-xl border p-3 text-left ${chosen?.customerId === c.customerId ? "border-ring bg-ring/25" : "border-white/20 bg-white/8 hover:bg-white/15"}`}>
                  <span className="block break-words font-semibold">{c.fullName}</span>
                  <span className="block text-sm text-muted-foreground">
                    {c.mobile}, {c.customerCode}{c.planName && `, ${c.planName}`}{c.feeUnpaid && " (fee not paid)"}
                  </span>
                </button>
              ))}
            </div>
          )}
          {text.trim() && shown?.length === 0 && <p>Nobody found.</p>}
          <Button type="button" variant="outline" className="h-11" onClick={() => {
            const phone = /^[\d\s+()-]+$/.test(text)
            setForm({ fullName: phone ? "" : text, mobile: phone ? text : "" })
            setAdding(true)
          }}>
            Register a new customer
          </Button>
        </>
      )}
    </Confirm>
  )
}
