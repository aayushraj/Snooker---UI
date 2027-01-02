"use client"

import * as React from "react"
import { ArrowDown, ArrowUp, Plus, Smartphone } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { FindCustomer } from "@/components/staff/find-customer"
import { PageHeader } from "@/components/staff/page-header"
import { selectClass } from "@/components/table-management"
import { useAction } from "@/hooks/use-action"
import { api, type BoardWaiting, post, type Reservation } from "@/lib/api"
import { freeTables } from "@/lib/board"
import { clockTime, clubDay, clubLocal, countdown, rateText } from "@/lib/format"

export function BookingsSection() {
  const { can } = useStaff()
  return (
    <>
      <PageHeader title="Waiting list & reservations" />
      <div className="grid items-start gap-8 lg:grid-cols-2">
        {can("QUEUE.MANAGE") && can("SESSION.VIEW") && <WaitingList />}
        {can("RESERVATION.MANAGE") && <Reservations />}
      </div>
    </>
  )
}

function WaitingList() {
  const { board, now, can, reloadBoard, version } = useStaff()
  const { busy, run } = useAction()
  const [adding, setAdding] = React.useState(false)
  const [inviting, setInviting] = React.useState<BoardWaiting | null>(null)
  const [removing, setRemoving] = React.useState<BoardWaiting | null>(null)
  if (!board) return <p className="text-muted-foreground">Loading the waiting list…</p>
  const send = (path: string, body?: unknown) => () =>
    void run(async () => {
      try {
        await post(path, body)
      } finally {
        await reloadBoard()
      }
    })
  return (
    <section aria-label="Waiting list" className="space-y-4">
      <div className="flex items-center justify-between gap-3">
        <h2 className="font-display text-2xl font-semibold">Waiting list</h2>
        <Button className="h-11" onClick={() => setAdding(true)}>
          <Plus className="size-4" /> Add a person
        </Button>
      </div>
      {board.waiting.length === 0 && <p className="rounded-2xl border border-dashed p-6 text-muted-foreground">Nobody is waiting. Customers join from their phone when a table is in use, or you add them here.</p>}
      <ol className="space-y-3">
        {board.waiting.map((w, i) => (
          <li key={w.waitingId} aria-label={w.guestName} className={`glass flex flex-wrap items-center gap-x-4 gap-y-3 rounded-2xl p-4 ${w.invitedTableId ? "border-wait/60" : ""}`}>
            <span aria-hidden="true" className="font-display text-3xl font-semibold tabular-nums">{i + 1}</span>
            <div className="min-w-0 flex-1 basis-44">
              <p className="break-words text-lg font-semibold">
                {w.guestName} {w.hasPhone && <Smartphone role="img" aria-label="with phone" className="inline size-4 text-muted-foreground" />}
              </p>
              <p className="text-[15px] text-muted-foreground">
                {w.tableLabel ? `Only ${w.tableLabel}` : "Any table"}, since {clockTime(w.createdDate)}
              </p>
              {w.invitedTableId && (
                <p className="font-semibold text-wait">
                  {w.accepted ? `Accepted ${w.invitedTableLabel}. Start the game.` : `Invited to ${w.invitedTableLabel}, ${countdown(w.expiresAt!, now)} left`}
                </p>
              )}
            </div>
            <div className="flex flex-wrap gap-2">
              {w.invitedTableId ? (
                <>
                  {can("SESSION.START") && (
                    <Button className="h-11" disabled={busy} onClick={send(`/waiting/${w.waitingId}/start`, { tableId: w.invitedTableId })}>
                      Start game
                    </Button>
                  )}
                  {!w.accepted && (
                    <Button variant="outline" className="h-11" disabled={busy} onClick={send(`/waiting/${w.waitingId}/take-back`)}>
                      Take back
                    </Button>
                  )}
                </>
              ) : (
                <>
                  <Button className="h-11" onClick={() => setInviting(w)}>
                    Give a table
                  </Button>
                  <Button variant="outline" className="size-11" aria-label={`Move ${w.guestName} up`} disabled={busy || i === 0} onClick={send(`/waiting/${w.waitingId}/move`, { up: true })}>
                    <ArrowUp className="size-4" />
                  </Button>
                  <Button variant="outline" className="size-11" aria-label={`Move ${w.guestName} down`} disabled={busy || i === board.waiting.length - 1} onClick={send(`/waiting/${w.waitingId}/move`, { up: false })}>
                    <ArrowDown className="size-4" />
                  </Button>
                </>
              )}
              <Button variant="ghost" className="h-11 px-3" disabled={busy} onClick={() => setRemoving(w)}>
                Remove
              </Button>
            </div>
          </li>
        ))}
      </ol>
      <History version={version} />
      {adding && <AddWaiting onClose={() => setAdding(false)} />}
      {inviting && <GiveTable person={inviting} onClose={() => setInviting(null)} />}
      {removing && (
        <Confirm title={`Take ${removing.guestName} off the list?`} description="They lose their place. Their phone shows it." action="Remove" destructive success="Removed from the list" onClose={() => setRemoving(null)}
          onConfirm={async () => { await post(`/waiting/${removing.waitingId}/remove`); await reloadBoard() }} />
      )}
    </section>
  )
}

const ended: Record<number, string> = { 3: "Played", 4: "Left the list", 5: "Removed by staff", 6: "Did not come in time" }

function History({ version }: { version: number }) {
  const { run } = useAction()
  const [open, setOpen] = React.useState(false)
  const [list, setList] = React.useState<{ waitingId: number; guestName: string; status: number; createdDate: string; endedAt: string; tableLabel: string | null }[] | null>(null)
  React.useEffect(() => {
    if (open) void run(async () => setList(await api("/waiting/history")))
  }, [open, run, version])
  return (
    <details onToggle={(e) => setOpen(e.currentTarget.open)}>
      <summary className="flex h-11 cursor-pointer items-center text-muted-foreground hover:text-foreground">The last 24 hours</summary>
      {list?.length === 0 && <p className="text-muted-foreground">Nothing yet.</p>}
      <ul className="divide-y">
        {list?.map((h) => (
          <li key={h.waitingId} className="flex justify-between gap-3 py-2 text-[15px]">
            <span className="min-w-0 break-words">{h.guestName}</span>
            <span className="shrink-0 text-right text-muted-foreground">
              {ended[h.status]}{h.status === 3 && h.tableLabel ? ` at ${h.tableLabel}` : ""}, {clockTime(h.createdDate)} to {clockTime(h.endedAt)}
            </span>
          </li>
        ))}
      </ul>
    </details>
  )
}

function AddWaiting({ onClose }: { onClose: () => void }) {
  const { board, reloadBoard } = useStaff()
  const [guestName, setName] = React.useState("")
  const [tableId, setTable] = React.useState(0)
  return (
    <Confirm title="Add a person to the waiting list" description="For somebody who does not use their phone. Call them by name when it is their turn." action="Add" success="Added to the list" onClose={onClose}
      onConfirm={async () => { await post("/waiting", { guestName, tableId: tableId || null }); await reloadBoard() }}>
      <div className="space-y-2">
        <Label htmlFor="waiting-name">Name</Label>
        <Input id="waiting-name" required autoFocus maxLength={100} value={guestName} onChange={(e) => setName(e.target.value)} />
      </div>
      <div className="space-y-2">
        <Label htmlFor="waiting-table">Waits for</Label>
        <select id="waiting-table" className={selectClass} value={tableId} onChange={(e) => setTable(Number(e.target.value))}>
          <option value={0}>Any table</option>
          {board!.tables.map((t) => (
            <option key={t.tableId} value={t.tableId}>Only {t.label}</option>
          ))}
        </select>
      </div>
    </Confirm>
  )
}

/** Invite somebody to a free table, or start at once when they are already there. */
export function GiveTable({ person, tableId, onClose }: { person: BoardWaiting; tableId?: number; onClose: () => void }) {
  const { board, can, reloadBoard } = useStaff()
  const free = freeTables(board!)
  const [target, setTarget] = React.useState(tableId ?? free.find((t) => person.tableId === null || t.tableId === person.tableId)?.tableId ?? null)
  const table = free.find((t) => t.tableId === target)
  const send = (action: string) => async () => {
    try {
      await post(`/waiting/${person.waitingId}/${action}`, { tableId: target })
    } finally {
      await reloadBoard()
    }
  }
  return (
    <Confirm title={`Give ${person.guestName} a table`} action={person.hasPhone ? "Invite" : "Keep the table"} disabled={!table} onClose={onClose} onConfirm={send("invite")}
      description={`${person.hasPhone ? "Their phone tells them." : "They have no phone connected, so please call them."} The table is kept for them for a few minutes. If they are already at the table, start now.`}
      extra={table && can("SESSION.START") ? { label: "Start now", onClick: send("start") } : undefined}>
      {person.tableLabel && <p className="rounded-xl bg-wait/15 p-3 text-wait">They wait only for {person.tableLabel}.</p>}
      {free.length === 0 ? (
        <p>No table is free right now.</p>
      ) : (
        <div role="radiogroup" aria-label="Table" className="grid grid-cols-2 gap-2">
          {free.map((t) => (
            <Button key={t.tableId} type="button" role="radio" aria-checked={target === t.tableId} variant={target === t.tableId ? "default" : "outline"} className="h-auto flex-col gap-0 whitespace-normal py-2" onClick={() => setTarget(t.tableId)}>
              {t.label} <span className="text-sm font-normal">{rateText(t)}</span>
            </Button>
          ))}
        </div>
      )}
    </Confirm>
  )
}

const closed: Record<number, string> = { 2: "Arrived", 3: "Cancelled", 4: "Did not come" }

function Reservations() {
  const { now, can, version, reloadBoard } = useStaff()
  const { busy, run } = useAction()
  const [list, setList] = React.useState<Reservation[] | null>(null)
  const [editing, setEditing] = React.useState<Partial<Reservation> | null>(null)
  const [cancelling, setCancelling] = React.useState<Reservation | null>(null)
  const load = React.useCallback(async () => setList(await api("/reservations")), [])
  const { run: runLoad } = useAction()
  React.useEffect(() => {
    void runLoad(load)
  }, [load, runLoad, version])
  const send = (path: string) => () =>
    void run(async () => {
      try {
        await post(path)
      } finally {
        await Promise.all([load(), reloadBoard()])
      }
    })
  const active = list?.filter((r) => r.status === 1) ?? []
  const done = list?.filter((r) => r.status > 1) ?? []
  const days = [...new Set(active.map((r) => clubDay(r.startTime)))]
  return (
    <section aria-label="Reservations" className="space-y-4">
      <div className="flex items-center justify-between gap-3">
        <h2 className="font-display text-2xl font-semibold">Reservations</h2>
        <Button className="h-11" onClick={() => setEditing({})}>
          <Plus className="size-4" /> New reservation
        </Button>
      </div>
      {!list && <p className="text-muted-foreground">Loading reservations…</p>}
      {list && active.length === 0 && <p className="rounded-2xl border border-dashed p-6 text-muted-foreground">No reservations. When a customer calls, add one here.</p>}
      {days.map((day) => (
        <div key={day} className="space-y-3">
          <h3 className="text-lg font-semibold text-muted-foreground">{day === clubDay(new Date(now).toISOString()) ? `Today, ${day}` : day}</h3>
          <ul className="space-y-3">
            {active.filter((r) => clubDay(r.startTime) === day).map((r) => {
              const started = Date.parse(r.startTime) <= now
              return (
                <li key={r.reservationId} aria-label={r.guestName ?? ""} className="glass flex flex-wrap items-center gap-x-4 gap-y-3 rounded-2xl p-4">
                  <div className="min-w-0 flex-1 basis-52">
                    <p className="text-lg font-semibold tabular-nums">
                      {clockTime(r.startTime)} to {clockTime(r.endTime)}, {r.tableLabel}
                    </p>
                    <p className="break-words">
                      {r.guestName}, <a className="underline" href={`tel:${r.mobile?.replace(/[^\d+]/g, "")}`}>{r.mobile}</a>
                    </p>
                    {r.member && <p className="text-[15px] text-free">{r.member.planName ?? "Registered"}, {r.member.customerCode}</p>}
                    {r.notes && <p className="break-words text-[15px] text-muted-foreground">{r.notes}</p>}
                    {started && <p className="font-semibold text-wait">Not here yet</p>}
                  </div>
                  <div className="flex flex-wrap gap-2">
                    {can("SESSION.START") && Date.parse(r.startTime) < now + 12 * 3_600_000 && (
                      <Button className="h-11" disabled={busy} onClick={send(`/reservations/${r.reservationId}/start`)}>
                        Arrived, start game
                      </Button>
                    )}
                    {started && (
                      <Button variant="outline" className="h-11" disabled={busy} onClick={send(`/reservations/${r.reservationId}/no-show`)}>
                        Did not come
                      </Button>
                    )}
                    <Button variant="outline" className="h-11" aria-label={`Edit the reservation of ${r.guestName}`} onClick={() => setEditing(r)}>
                      Edit
                    </Button>
                    <Button variant="ghost" className="h-11 px-3" onClick={() => setCancelling(r)}>
                      Cancel
                    </Button>
                  </div>
                </li>
              )
            })}
          </ul>
        </div>
      ))}
      {done.length > 0 && (
        <details>
          <summary className="flex h-11 cursor-pointer items-center text-muted-foreground hover:text-foreground">The last 24 hours</summary>
          <ul className="divide-y">
            {done.map((r) => (
              <li key={r.reservationId} className="flex justify-between gap-3 py-2 text-[15px]">
                <span className="min-w-0 break-words">{r.guestName}, {r.tableLabel}</span>
                <span className="text-right text-muted-foreground">
                  {clockTime(r.startTime)}, {closed[r.status]}{r.cancelReason && `: ${r.cancelReason}`}
                </span>
              </li>
            ))}
          </ul>
        </details>
      )}
      {editing && <ReservationDialog reservation={editing} onClose={() => setEditing(null)} onSaved={async () => { await Promise.all([load(), reloadBoard()]) }} />}
      {cancelling && <CancelReservation reservation={cancelling} onClose={() => setCancelling(null)} onSaved={async () => { await Promise.all([load(), reloadBoard()]) }} />}
    </section>
  )
}

interface SavedProps {
  onClose: () => void
  onSaved: () => Promise<void>
}

const lengths = [30, 60, 90, 120, 180, 240]
const lengthText = (m: number) => (m < 60 ? `${m} minutes` : m === 60 ? "1 hour" : `${m / 60} hours`)

function ReservationDialog({ reservation: r, onClose, onSaved }: SavedProps & { reservation: Partial<Reservation> }) {
  const { board, now, can } = useStaff()
  const [finding, setFinding] = React.useState(false)
  const half = 30 * 60_000
  const [form, setForm] = React.useState({
    customerId: r.member?.customerId ?? null,
    guestName: r.guestName ?? "",
    mobile: r.mobile ?? "",
    notes: r.notes ?? "",
    tableId: r.tableId ?? board?.tables[0]?.tableId ?? 0,
    start: clubLocal(r.startTime ?? new Date(Math.ceil((now + half) / half) * half).toISOString()),
    minutes: r.startTime ? (Date.parse(r.endTime!) - Date.parse(r.startTime)) / 60_000 : 60,
  })
  const id = r.reservationId
  const options = lengths.includes(form.minutes) ? lengths : [...lengths, form.minutes].sort((a, b) => a - b)
  if (finding)
    return (
      <FindCustomer title="Who is the reservation for?" current={form.customerId ? form.guestName : undefined} onClose={() => setFinding(false)}
        onPick={(c) => setForm(c ? { ...form, customerId: c.customerId, guestName: c.fullName, mobile: c.mobile ?? form.mobile } : { ...form, customerId: null })} />
    )
  return (
    <Confirm title={id ? "Change reservation" : "New reservation"} action="Save" success="Reservation saved" disabled={!form.tableId} onClose={onClose}
      onConfirm={async () => { await api(`/reservations${id ? `/${id}` : ""}`, id ? "PUT" : "POST", form); await onSaved() }}>
      {can("CUSTOMER.MANAGE") && (
        <Button type="button" variant="outline" className="h-11" onClick={() => setFinding(true)}>
          {form.customerId ? "Registered customer. Change" : "Find a registered customer"}
        </Button>
      )}
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="space-y-2">
          <Label htmlFor="res-name">Customer name</Label>
          <Input id="res-name" required autoFocus maxLength={100} value={form.guestName} onChange={(e) => setForm({ ...form, guestName: e.target.value })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="res-mobile">Phone number</Label>
          <Input id="res-mobile" required type="tel" maxLength={20} value={form.mobile} onChange={(e) => setForm({ ...form, mobile: e.target.value })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="res-start">Day and time</Label>
          <Input id="res-start" required type="datetime-local" value={form.start} onChange={(e) => setForm({ ...form, start: e.target.value.slice(0, 16) })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="res-length">For</Label>
          <select id="res-length" className={selectClass} value={form.minutes} onChange={(e) => setForm({ ...form, minutes: Number(e.target.value) })}>
            {options.map((m) => (
              <option key={m} value={m}>{lengthText(m)}</option>
            ))}
          </select>
        </div>
        <div className="space-y-2 sm:col-span-2">
          <Label htmlFor="res-table">Table</Label>
          <select id="res-table" className={selectClass} value={form.tableId} onChange={(e) => setForm({ ...form, tableId: Number(e.target.value) })}>
            {board?.tables.map((t) => (
              <option key={t.tableId} value={t.tableId}>{t.label}, {rateText(t)}</option>
            ))}
          </select>
        </div>
        <div className="space-y-2 sm:col-span-2">
          <Label htmlFor="res-notes">Note (optional)</Label>
          <Input id="res-notes" maxLength={200} value={form.notes} onChange={(e) => setForm({ ...form, notes: e.target.value })} />
        </div>
      </div>
    </Confirm>
  )
}

function CancelReservation({ reservation: r, onClose, onSaved }: SavedProps & { reservation: Reservation }) {
  const [reason, setReason] = React.useState("")
  return (
    <Confirm title={`Cancel the reservation of ${r.guestName}?`} description={`${r.tableLabel} at ${clockTime(r.startTime)} is free for others again.`} action="Cancel reservation" destructive disabled={!reason.trim()} success="Reservation cancelled" onClose={onClose}
      onConfirm={async () => { await post(`/reservations/${r.reservationId}/cancel`, { reason }); await onSaved() }}>
      <div className="space-y-2">
        <Label htmlFor="res-reason">Reason</Label>
        <Input id="res-reason" required autoFocus maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} />
      </div>
    </Confirm>
  )
}
