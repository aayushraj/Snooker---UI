"use client"

import * as React from "react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import type { GuestView, GuestWaiting } from "@/lib/api"
import { countdown } from "@/lib/format"

const big = "h-[54px] w-full rounded-2xl text-lg font-semibold"

/** On the list, or invited to a table. */
export function Waiting({ waiting: w, table, now, busy, onAccept, onPlay, onLeave }: {
  waiting: GuestWaiting
  table: GuestView["table"]
  now: number
  busy: boolean
  onAccept: () => void
  onPlay: () => void
  onLeave: () => void
}) {
  const [leaving, setLeaving] = React.useState(false)
  const invited = w.status === 2
  useAttention(invited ? `${w.invitedTableLabel} is ready for you` : null)
  return (
    <>
      {invited ? (
        <div role="alert">
          <h2 className="font-display text-3xl font-semibold text-wait">{w.invitedTableLabel} is ready for you</h2>
          <p className="text-muted-foreground">It is kept for you for</p>
          <p className="font-display text-[56px] font-semibold leading-none tabular-nums" data-testid="countdown">{countdown(w.expiresAt!, now)}</p>
          <p className="mt-2 text-muted-foreground">After that it goes to the next person. Your playing time starts only when the staff say yes.</p>
        </div>
      ) : (
        <div>
          <h2 className="font-display text-2xl font-semibold">You are on the waiting list</h2>
          <p role="status" className="my-1 font-display text-4xl font-semibold text-wait">{w.ahead === 0 ? "You are next" : w.ahead === 1 ? "1 person before you" : `${w.ahead} people before you`}</p>
          <p className="text-muted-foreground">
            {w.guestName}, for {w.tableLabel ? `${w.tableLabel} only` : "any table"}. Keep this page open: it tells you when a table is ready. The staff may also call your name.
          </p>
        </div>
      )}
      {invited && (
        <Button className={big} disabled={busy} onClick={onAccept}>
          <span className="truncate">Play on {w.invitedTableLabel}</span>
        </Button>
      )}
      {!invited && table.state === "available" && (
        <Button className={big} disabled={busy} onClick={onPlay}>
          <span className="truncate">{table.label} is free: play here</span>
        </Button>
      )}
      {leaving ? (
        <div className="space-y-3">
          <p className="text-lg font-semibold">Leave the waiting list?</p>
          <div className="grid grid-cols-2 gap-3">
            <Button variant="outline" className={big} onClick={() => setLeaving(false)}>
              Stay
            </Button>
            <Button variant="destructive" className={big} disabled={busy} onClick={onLeave}>
              Yes, leave
            </Button>
          </div>
        </div>
      ) : (
        <Button variant="outline" className={big} onClick={() => setLeaving(true)}>
          Leave the list
        </Button>
      )}
    </>
  )
}

/** Gets the attention of somebody who looks at something else: the phone buzzes (where it can) and the tab's title changes. */
function useAttention(text: string | null) {
  React.useEffect(() => {
    if (!text) return
    const before = document.title
    document.title = text
    try {
      navigator.vibrate?.([300, 150, 300, 150, 300])
    } catch {} // not every phone allows it
    return () => {
      document.title = before
    }
  }, [text])
}

export function JoinWaiting({ table, count, name, onName, busy, onJoin }: {
  table: GuestView["table"]
  count: number
  name: string
  onName: (name: string) => void
  busy: boolean
  onJoin: (anyTable: boolean) => void
}) {
  const [only, setOnly] = React.useState(false)
  const choice = table.state !== "outOfService"
  return (
    <form
      className="space-y-3"
      onSubmit={(e) => {
        e.preventDefault()
        onJoin(!choice || !only)
      }}
    >
      <p className="text-[15px]">{count === 0 ? "Nobody is waiting yet." : count === 1 ? "1 person is waiting." : `${count} people are waiting.`}</p>
      <div className="space-y-2">
        <Label htmlFor="waiting-name">Your name, so the staff can call you</Label>
        <Input id="waiting-name" required className="h-12 bg-background/60 text-base md:text-base" maxLength={100} autoComplete="name" value={name} onChange={(e) => onName(e.target.value)} />
      </div>
      {choice && (
        <fieldset className="grid grid-cols-2 gap-2">
          <legend className="mb-2 text-sm font-medium">Wait for</legend>
          {[{ value: false, text: "Any table" }, { value: true, text: `Only ${table.label}` }].map((o) => (
            <label key={o.text} className="flex min-h-12 cursor-pointer items-center gap-2.5 rounded-xl border border-white/20 bg-white/8 px-3 py-2 has-checked:border-ring has-checked:bg-ring/20 has-focus-visible:outline-2 has-focus-visible:outline-ring">
              <input type="radio" name="wait-for" className="size-4 accent-[#74c5ff]" checked={only === o.value} onChange={() => setOnly(o.value)} />
              <span className="min-w-0 break-words font-semibold">{o.text}</span>
            </label>
          ))}
        </fieldset>
      )}
      <Button type="submit" className={big} disabled={busy}>
        Join the waiting list
      </Button>
    </form>
  )
}
