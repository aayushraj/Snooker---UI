"use client"

import * as React from "react"
import { ArrowRightLeft, Ban, CalendarClock, Check, CircleHelp, Clock3, Contact, Hourglass, Minus, MoreVertical, Play, Plus, Smartphone, Square, StopCircle } from "lucide-react"
import { toast } from "sonner"
import { FlatTable } from "@/components/flat-table"
import { Button } from "@/components/ui/button"
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Sheet, SheetContent, SheetDescription, SheetTitle } from "@/components/ui/sheet"
import { AddOrder } from "@/components/staff/add-order"
import { GiveTable } from "@/components/staff/bookings-section"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { FindCustomer } from "@/components/staff/find-customer"
import { PageHeader } from "@/components/staff/page-header"
import { useAction } from "@/hooks/use-action"
import { type Board, type BoardSession, type BoardTable, byFrame, post } from "@/lib/api"
import { atTables, freeTables, heldFor, nextInLine, waiting } from "@/lib/board"
import { clockTime, countdown, discountText, duration, framesText, minimumText, money, partText, rateText } from "@/lib/format"

type Action = "start" | "approve" | "reject" | "stop" | "cancel" | "transfer" | "phone" | "order" | "give" | "member"
interface Open {
  action: Action
  table: BoardTable
  requestId?: number
}

const states = {
  free: { text: "Available", color: "text-free", icon: Check },
  playing: { text: "Playing", color: "text-foreground", icon: Play },
  asked: { text: "Wants to play", color: "text-wait", icon: Clock3 },
  stopping: { text: "Wants to stop", color: "text-stop", icon: Square },
  held: { text: "Kept", color: "text-wait", icon: Hourglass },
  reserved: { text: "Reserved", color: "text-[#c3adff]", icon: CalendarClock },
  closed: { text: "Out of service", color: "text-muted-foreground", icon: Minus },
}
type State = keyof typeof states

function stateOf(board: Board, t: BoardTable): State {
  if (t.session) return t.session.stopRequestedAt ? "stopping" : "playing"
  if (t.status !== 1) return "closed"
  if (t.requests.length) return "asked"
  if (t.reservation?.isDue) return "reserved"
  return heldFor(board, t) ? "held" : "free"
}
const closedText = (t: BoardTable) => (t.status === 2 ? "Maintenance" : "Out of order")

const name = (s: BoardSession) => s.guestName || "Walk-in customer"

/** A table with the same rate, or the same price, changes nothing for the customer. */
function changesPrice(s: BoardSession, t: BoardTable) {
  if (s.tableRateId === t.tableRateId) return false
  if (s.chargeBy !== t.chargeBy) return true
  if (t.chargeBy === byFrame) return s.ratePerFrame !== t.ratePerFrame
  return s.ratePerMinute !== t.ratePerMinute || s.minimumType !== t.minimumType || s.minimumMinutes !== t.minimumMinutes || s.minimumAmount !== t.minimumAmount
}

export function TablesOverview() {
  const { board, can, go } = useStaff()
  const [open, setOpen] = React.useState<Open | null>(null)
  const [filter, setFilter] = React.useState<State | null>(null)
  // Chosen once and then only by the person, so the buttons never change under their finger.
  const [selectedId, setSelectedId] = React.useState<number | null>(null)
  const [sheet, setSheet] = React.useState(false)
  const first = board && (atTables(board).sort((a, b) => Date.parse(a.at) - Date.parse(b.at))[0]?.tableId ?? board.tables[0]?.tableId)
  React.useEffect(() => {
    if (first) setSelectedId((id) => id ?? first)
  }, [first])

  if (!board) return <p className="text-muted-foreground">Loading tables…</p>
  const selected = board.tables.find((t) => t.tableId === selectedId) ?? board.tables[0]
  const select = (tableId: number) => {
    setSelectedId(tableId)
    // Beside the tables there is a panel; on a narrow screen it slides up instead.
    if (!window.matchMedia("(min-width: 64rem)").matches) setSheet(true)
  }
  const details = selected && (
    <Details
      key={selected.tableId}
      table={selected}
      onOpen={(action, requestId) => {
        setSheet(false)
        setOpen({ action, table: selected, requestId })
      }}
    />
  )
  return (
    <>
      <PageHeader title="The club floor">
        <div role="group" aria-label="Show only tables that are" className="flex flex-wrap gap-2">
          {(Object.keys(states) as State[]).map((s) => (
            <button
              key={s}
              type="button"
              aria-pressed={filter === s}
              onClick={() => setFilter(filter === s ? null : s)}
              className={`h-11 rounded-full border px-4 text-[15px] shadow-[inset_0_1px_0_rgb(255_255_255/0.2)] ${filter === s ? "border-ring bg-ring/25" : "border-white/20 bg-white/8 hover:bg-white/15"}`}
            >
              <b className="mr-1.5 text-lg tabular-nums">{board.tables.filter((t) => stateOf(board, t) === s).length}</b>
              {states[s].text}
            </button>
          ))}
          {can("QUEUE.MANAGE") && board.waiting.length > 0 && (
            <Button className="h-11 rounded-full px-4 text-[15px]" onClick={() => go("bookings")}>
              <b className="text-lg tabular-nums">{board.waiting.length}</b> on the waiting list
            </Button>
          )}
        </div>
      </PageHeader>
      {board.tables.length === 0 ? (
        <p className="rounded-2xl border border-dashed p-8 text-center text-muted-foreground">
          No tables yet. {can("TABLE.MANAGE") ? "Add a rate and your tables under Tables & rates." : "Ask the owner to add them."}
        </p>
      ) : (
        <div className="flex flex-col-reverse gap-8 lg:flex-row lg:items-start">
          <div className="grid min-w-0 flex-1 grid-cols-[repeat(auto-fill,minmax(min(100%,260px),1fr))] gap-7">
            {board.tables.map((t) => (
              <Tile key={t.tableId} table={t} selected={t === selected} faded={filter !== null && stateOf(board, t) !== filter} onSelect={() => select(t.tableId)} />
            ))}
          </div>
          <aside className="flex flex-col gap-6 lg:w-88 lg:shrink-0">
            <section aria-label={`Selected: ${selected.label}`} data-testid="details" className="glass hidden rounded-2xl p-5 lg:block">
              {details}
            </section>
            <HappeningNow onReview={select} />
          </aside>
        </div>
      )}
      <Sheet open={sheet} onOpenChange={setSheet}>
        <SheetContent side="bottom" className="max-h-[85svh] overflow-y-auto rounded-t-3xl border-white/20 bg-popover p-5 pb-8 lg:hidden" data-testid="details-sheet">
          <SheetTitle className="sr-only">{selected?.label}</SheetTitle>
          <SheetDescription className="sr-only">What you can do at this table</SheetDescription>
          {details}
        </SheetContent>
      </Sheet>
      {open && <ActionDialog open={open} onClose={() => setOpen(null)} />}
    </>
  )
}

function HappeningNow({ onReview }: { onReview: (tableId: number) => void }) {
  const { board, go } = useStaff()
  const items = waiting(board)
  return (
    <section className="glass rounded-2xl px-5 py-4">
      <h2 className="font-display text-xl font-semibold">Happening now</h2>
      {items.length === 0 && <p className="mt-1 text-muted-foreground">Nobody is waiting for you.</p>}
      <ul className="divide-y">
        {items.map((item) => (
          <li key={item.key} className="flex min-h-16 items-center gap-3 text-[15px]">
            <span className="tabular-nums text-muted-foreground">{clockTime(item.at)}</span>
            <span className="min-w-0 flex-1 break-words">{item.text}</span>
            <Button variant="outline" className="h-11 border-ring bg-ring/12 px-3" onClick={() => (item.tableId === null ? go("orders") : onReview(item.tableId))}>
              Review
            </Button>
          </li>
        ))}
      </ul>
    </section>
  )
}

function Tile({ table: t, selected, faded, onSelect }: { table: BoardTable; selected: boolean; faded: boolean; onSelect: () => void }) {
  const { board, now } = useStaff()
  const s = t.session
  const key = stateOf(board!, t)
  const state = states[key]
  const extra = t.requests.length > 1 ? ` and ${t.requests.length - 1} more` : ""
  const note =
    key === "playing" ? `About ${money(s!.estimatedCharge + s!.ordersTotal - s!.estimatedDiscount)}`
    : key === "stopping" ? `Asked at ${clockTime(s!.stopRequestedAt!)}`
    : key === "asked" ? `${t.requests[0].guestName || "Walk-in customer"}${extra}, asked at ${clockTime(t.requests[0].createdDate)}`
    : key === "closed" ? closedText(t)
    : key === "reserved" ? `${t.reservation!.guestName} at ${clockTime(t.reservation!.startTime)}`
    : key === "held" ? `For ${heldFor(board!, t)!.guestName} until ${clockTime(heldFor(board!, t)!.expiresAt!)}`
    : rateText(t)
  const ownName = t.label !== `Table ${t.tableNumber}`
  return (
    <button
      type="button"
      data-testid={`table-${t.tableNumber}`}
      aria-pressed={selected}
      onClick={onSelect}
      className={`min-w-0 rounded-2xl text-left transition-opacity focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-ring ${faded ? "opacity-30" : ""}`}
    >
      <span className="sr-only">{t.label}</span>
      <span className={`relative block rounded-2xl ${selected ? "shadow-[0_0_0_4px_rgb(116_197_255/0.35),0_0_34px_rgb(116_197_255/0.45)]" : "shadow-[0_14px_22px_-8px_#000]"}`}>
        <FlatTable look={key} seed={t.tableId} className="block w-full" />
        {s && (
          <span className="absolute inset-0 flex flex-col items-center justify-center px-[12%] [text-shadow:0_2px_5px_#02060c]">
            <b className="font-display text-[44px] font-semibold leading-none tabular-nums">{duration(s.startTime, now)}</b>
            <span className="max-w-full truncate font-medium">{name(s)}</span>
          </span>
        )}
        {t.help && (
          <span className="absolute inset-x-0 top-2 mx-auto flex w-fit items-center gap-1.5 rounded-full bg-wait px-3 py-1 text-sm font-semibold text-background">
            <CircleHelp className="size-4" /> Needs help
          </span>
        )}
      </span>
      <span className="mt-3 flex items-center gap-3.5">
        <span aria-hidden="true" className="font-display text-[32px] font-semibold leading-none">{t.tableNumber}</span>
        <span className="min-w-0">
          <span className={`flex items-center gap-1.5 font-semibold ${state.color}`}>
            <state.icon className="size-4 shrink-0" /> {state.text}
            {ownName && <span aria-hidden="true" className="truncate font-normal text-muted-foreground">· {t.label}</span>}
          </span>
          <span className="block truncate text-sm text-muted-foreground">{note}</span>
        </span>
      </span>
    </button>
  )
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="min-w-0 break-words text-right font-medium tabular-nums">{value}</dd>
    </div>
  )
}

/** One table, with everything the staff member may do there. */
function Details({ table: t, onOpen }: { table: BoardTable; onOpen: (action: Action, requestId?: number) => void }) {
  const { board, now, can, reloadBoard, go } = useStaff()
  const { busy, run } = useAction()
  const s = t.session
  const key = stateOf(board!, t)
  const held = heldFor(board!, t)
  const next = nextInLine(board).find((n) => n.tableId === t.tableId)?.person
  const orders = s ? board!.orders.filter((o) => o.sessionId === s.sessionId) : []
  const save = (path: string, body?: unknown) => () =>
    void run(async () => {
      try {
        await post(path, body)
      } finally {
        await reloadBoard()
      }
    })
  return (
    <div className="space-y-4">
      <div className="flex items-baseline justify-between gap-3 pr-9 lg:pr-0">
        <h2 className="min-w-0 truncate font-display text-2xl font-semibold">{t.label}</h2>
        <span className={`shrink-0 font-semibold ${states[key].color}`}>{key === "closed" ? closedText(t) : states[key].text}</span>
      </div>
      {t.help && (
        <div className="flex items-center justify-between gap-2 rounded-xl bg-wait/15 p-3 text-sm text-wait">
          <span className="flex items-center gap-2">
            <CircleHelp className="size-4 shrink-0" /> Needs help since {clockTime(t.help.createdDate)}
          </span>
          <Button variant="outline" disabled={busy} onClick={save(`/help/${t.help.helpRequestId}/done`)}>
            Done
          </Button>
        </div>
      )}
      {s && <p className="font-display text-[54px] font-semibold leading-none tabular-nums">{duration(s.startTime, now)}</p>}
      <dl className="space-y-1.5">
        {s && (
          <>
            <Fact label="Customer" value={name(s)} />
            {s.member && <Fact label="Member" value={s.member.planName ? `${s.member.planName}, ${discountText(s.member)}` : "Registered, no plan"} />}
            <Fact label="Started" value={clockTime(s.startTime)} />
            {s.stopRequestedAt && <Fact label="Asked to stop" value={clockTime(s.stopRequestedAt)} />}
            {s.parts.map((p) => (
              <Fact key={p.sessionPartId} label={p.tableLabel} value={partText(p)} />
            ))}
            {(s.ordersTotal > 0 || s.parts.length > 0 || s.estimatedDiscount > 0) && <Fact label={s.parts.length ? "All tables" : "Table"} value={money(s.estimatedCharge)} />}
            {s.ordersTotal > 0 && <Fact label="Orders" value={money(s.ordersTotal)} />}
            {s.estimatedDiscount > 0 && <Fact label="Discount" value={`- ${money(s.estimatedDiscount)}`} />}
            <Fact label="Estimate" value={money(s.estimatedCharge + s.ordersTotal - s.estimatedDiscount)} />
          </>
        )}
        <Fact label="Rate" value={rateText(s ?? t)} />
      </dl>
      {!s && <p className="text-muted-foreground">{minimumText(t)}</p>}
      {s?.memberClaim && (
        <div className="space-y-3 rounded-xl bg-wait/12 p-3">
          <p className="break-words"><b>Says they are a member:</b> {s.memberClaim}. Ask for their name or card before you add them.</p>
          {can("CUSTOMER.MANAGE") && (
            <div className="grid grid-cols-2 gap-2">
              <Button variant="outline" className="h-11" disabled={busy} onClick={save(`/sessions/${s.sessionId}/member`, { customerId: null })}>
                Not a member
              </Button>
              <Button className="h-11" onClick={() => onOpen("member")}>
                Check
              </Button>
            </div>
          )}
        </div>
      )}
      {t.reservation && (
        <div className={`space-y-3 rounded-xl p-3 ${t.reservation.isDue || t.reservation.isLate ? "bg-[#b9a2ff]/15" : "bg-white/8"}`}>
          <p className="break-words">
            <b>Reserved for {t.reservation.guestName}</b>, {clockTime(t.reservation.startTime)} to {clockTime(t.reservation.endTime)}
            {t.reservation.isLate && <span className="font-semibold text-wait"> Late</span>}
          </p>
          {t.reservation.isDue && s && <p className="text-wait">This game is still on. Move one of them if needed.</p>}
          {can("RESERVATION.MANAGE") && (t.reservation.isDue || t.reservation.isLate) && (
            <div className="grid grid-cols-2 gap-2">
              {!s && can("SESSION.START") && (
                <Button className="h-11" disabled={busy} onClick={save(`/reservations/${t.reservation.reservationId}/start`)}>
                  Arrived, start
                </Button>
              )}
              <Button variant="outline" className="h-11" onClick={() => go("bookings")}>
                Change
              </Button>
            </div>
          )}
        </div>
      )}
      {held && !held.accepted && (
        <div className="space-y-3 rounded-xl bg-wait/12 p-3">
          <p className="break-words">
            <b>Kept for {held.guestName}</b>, {countdown(held.expiresAt!, now)} left
          </p>
          {can("QUEUE.MANAGE") && (
            <div className="grid grid-cols-2 gap-2">
              <Button variant="outline" className="h-11" disabled={busy} onClick={save(`/waiting/${held.waitingId}/take-back`)}>
                Take back
              </Button>
              {can("SESSION.START") && (
                <Button className="h-11" disabled={busy} onClick={save(`/waiting/${held.waitingId}/start`, { tableId: t.tableId })}>
                  Start game
                </Button>
              )}
            </div>
          )}
        </div>
      )}
      {next && can("QUEUE.MANAGE") && (
        <div className="space-y-3 rounded-xl bg-wait/12 p-3">
          <p className="break-words"><b>{next.guestName}</b> is next on the waiting list</p>
          <Button className="h-12 w-full text-base" onClick={() => onOpen("give")}>
            Give them this table
          </Button>
        </div>
      )}
      {s?.chargeBy === byFrame && (
        <div className="flex items-center justify-between gap-3 rounded-xl bg-white/8 p-3">
          <span aria-live="polite" className="font-semibold tabular-nums">{framesText(s.frames)} finished</span>
          {can("SESSION.STOP") && (
            <span className="flex gap-2">
              <Button variant="outline" className="size-11" aria-label="One frame less" disabled={busy || s.frames === 0} onClick={save(`/sessions/${s.sessionId}/frames`, { frames: s.frames - 1 })}>
                <Minus className="size-4" />
              </Button>
              <Button variant="outline" className="h-11" disabled={busy} onClick={save(`/sessions/${s.sessionId}/frames`, { frames: s.frames + 1 })}>
                <Plus className="size-4" /> Frame
              </Button>
            </span>
          )}
        </div>
      )}
      {s && can("ORDER.MANAGE") && (
        <section aria-label="Orders" className="space-y-2">
          {orders.map((o) => (
            <div key={o.orderId} className={`flex items-center justify-between gap-3 rounded-xl p-3 ${o.status === 1 ? "bg-wait/12" : "bg-white/8"}`}>
              <div className="min-w-0 text-[15px]">
                <p className="break-words">{o.lines.map((l) => `${l.quantity} × ${l.itemName}`).join(", ")}</p>
                <p className={o.status === 1 ? "text-wait" : "text-muted-foreground"}>{{ 1: "New", 2: "Preparing", 3: "Ready", 4: "Served" }[o.status]}, {money(o.total)}</p>
              </div>
              {o.status < 4 && (
                <Button variant="outline" className="h-11" onClick={() => go("orders")}>
                  {o.status === 1 ? "Answer" : "Open"}
                </Button>
              )}
            </div>
          ))}
          <Button variant="outline" className="h-11 w-full" onClick={() => onOpen("order")}>
            <Plus className="size-4" /> Add an order
          </Button>
        </section>
      )}
      {s && (
        <div className="flex gap-2">
          {can("SESSION.STOP") && (
            <Button className="h-12 flex-1 text-base" onClick={() => onOpen("stop")}>
              <StopCircle className="size-4" /> Stop
            </Button>
          )}
          <DropdownMenu>
            <DropdownMenuTrigger asChild>
              <Button variant="outline" className="size-12" aria-label={`More actions for ${t.label}`}>
                <MoreVertical className="size-4" />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end">
              {can("CUSTOMER.MANAGE") && (
                <DropdownMenuItem className="h-11" onSelect={() => onOpen("member")}>
                  <Contact /> {s.member ? "Change the member" : "Add a member"}
                </DropdownMenuItem>
              )}
              {can("SESSION.TRANSFER") && (
                <DropdownMenuItem className="h-11" onSelect={() => onOpen("transfer")}>
                  <ArrowRightLeft /> Move to another table
                </DropdownMenuItem>
              )}
              {can("SESSION.START") && (
                <DropdownMenuItem className="h-11" onSelect={() => onOpen("phone")}>
                  <Smartphone /> Connect {s.hasPhone ? "another" : "a"} phone
                </DropdownMenuItem>
              )}
              {can("SESSION.CANCEL") && (
                <DropdownMenuItem className="h-11" variant="destructive" onSelect={() => onOpen("cancel")}>
                  <Ban /> Started by mistake
                </DropdownMenuItem>
              )}
            </DropdownMenuContent>
          </DropdownMenu>
        </div>
      )}
      {!s &&
        t.requests.map((r) => (
          <div key={r.requestId} className="space-y-3 rounded-xl bg-wait/12 p-3">
            <div>
              <p className="break-words font-semibold">{r.guestName || "Walk-in customer"}</p>
              <p className="text-sm text-muted-foreground">
                Asked at {clockTime(r.createdDate)}
                {r.reservationId && <b className="block text-wait">Says the reservation is theirs. Please check.</b>}
                {held?.accepted && " from the waiting list"}
              </p>
            </div>
            {can("SESSION.START") && (
              <div className="grid grid-cols-2 gap-2">
                <Button variant="outline" className="h-12 text-base" onClick={() => onOpen("reject", r.requestId)}>
                  Turn down
                </Button>
                <Button className="h-12 text-base" onClick={() => onOpen("approve", r.requestId)}>
                  Approve
                </Button>
              </div>
            )}
          </div>
        ))}
      {key === "free" && can("SESSION.START") && (
        <Button variant={next ? "outline" : "default"} className="h-12 w-full text-base" onClick={() => onOpen("start")}>
          <Play className="size-4" /> Start a game
        </Button>
      )}
    </div>
  )
}

function ActionDialog({ open, onClose }: { open: Open; onClose: () => void }) {
  const { board, now, can, reloadBoard, openInvoice } = useStaff()
  const { action, table: t, requestId } = open
  const s = t.session
  const [text, setText] = React.useState("")
  const [target, setTarget] = React.useState<number | null>(null)
  const [askRate, setAskRate] = React.useState(false)
  const [frames, setFrames] = React.useState(s?.frames ? String(s.frames) : "")
  const act = (path: string, body?: unknown) => async () => {
    await post(path, body)
    await reloadBoard()
  }

  const field = (label: string, required = false) => (
    <div className="space-y-2">
      <Label htmlFor="action-text">{label}</Label>
      <Input id="action-text" value={text} maxLength={action === "start" ? 100 : 300} required={required} autoFocus onChange={(e) => setText(e.target.value)} />
    </div>
  )

  const countFrames = (label: string) => s?.chargeBy === byFrame && (
    <div className="space-y-2">
      <Label htmlFor="frames">{label}</Label>
      <Input id="frames" required type="number" inputMode="numeric" min={s.parts.length || action === "transfer" ? 0 : 1} max={500} value={frames} onChange={(e) => setFrames(e.target.value)} />
      <p className="text-sm tabular-nums text-muted-foreground">{money(Number(frames) * s.ratePerFrame)}</p>
    </div>
  )

  switch (action) {
    case "start":
      return (
        <Confirm title={`Start ${t.label}?`} description={`The timer starts now. ${rateText(t)}. ${minimumText(t)}.`} action="Start game" success={`${t.label} started`} onClose={onClose} onConfirm={act(`/tables/${t.tableId}/start`, { guestName: text })}>
          {t.reservation && <p className="rounded-xl bg-wait/15 p-3 text-wait">This table is reserved from {clockTime(t.reservation.startTime)} for {t.reservation.guestName}.</p>}
          {field("Customer name (optional)")}
        </Confirm>
      )
    case "approve": {
      const request = t.requests.find((r) => r.requestId === requestId)
      return (
        <Confirm title={`Start ${t.label} for ${request?.guestName || "this customer"}?`} description={`Check that the customer is at the table. The timer starts now. ${rateText(t)}.`} action="Start game" success={`${t.label} started`} onClose={onClose} onConfirm={act(`/requests/${requestId}/approve`)} />
      )
    }
    case "reject":
      return (
        <Confirm title="Turn down this request?" description="The customer sees your reason on their phone." action="Turn down" destructive onClose={onClose} onConfirm={act(`/requests/${requestId}/reject`, { reason: text })}>
          {field("Reason (optional)")}
        </Confirm>
      )
    case "stop": {
      if (!s) return null
      const stop = (atRequestedTime: boolean) => async () => {
        const { invoiceId } = await post<{ invoiceId: number }>(`/sessions/${s.sessionId}/stop`, { atRequestedTime, frames: s.chargeBy === byFrame ? Number(frames) : null })
        await reloadBoard()
        if (can("BILLING.VIEW")) openInvoice(invoiceId)
      }
      const keepPlaying = <KeepPlaying onClick={act(`/sessions/${s.sessionId}/keep-playing`)} onClose={onClose} />
      // By the frame the time does not matter, so there is nothing to choose.
      if (s.stopRequestedAt && s.chargeBy === byFrame)
        return (
          <Confirm title={`Stop ${t.label}?`} description={`${name(s)} asked to stop at ${clockTime(s.stopRequestedAt)}. The bill is made now and cannot be undone.`} action="Stop and make bill" onClose={onClose} onConfirm={stop(true)}>
            {countFrames("Frames played")}
            {keepPlaying}
          </Confirm>
        )
      if (!s.stopRequestedAt)
        return <Confirm title={`Stop ${t.label}?`} description={`${name(s)} has played ${duration(s.startTime, now)}. The bill is made now and cannot be undone.`} action="Stop and make bill" onClose={onClose} onConfirm={stop(false)}>{countFrames("Frames played")}</Confirm>
      return (
        <Confirm
          title={`Stop ${t.label}?`}
          description={`${name(s)} asked to stop at ${clockTime(s.stopRequestedAt)}, after ${duration(s.startTime, new Date(s.stopRequestedAt).getTime())}. Charge up to then, or up to now if they kept playing.`}
          action={`Charge until ${clockTime(s.stopRequestedAt)}`}
          extra={{ label: "Charge until now", onClick: stop(false) }}
          onClose={onClose}
          onConfirm={stop(true)}
        >
          {keepPlaying}
        </Confirm>
      )
    }
    case "cancel":
      return (
        s && (
          <Confirm title={`Cancel the game at ${t.label}?`} description="Use this only when a game was started by mistake. Nothing is charged for the table, and your name and reason are recorded." action="Cancel game" destructive disabled={!text.trim()} success="Game cancelled" onClose={onClose} onConfirm={act(`/sessions/${s.sessionId}/cancel`, { reason: text })}>
            {field("Reason", true)}
          </Confirm>
        )
      )
    case "transfer": {
      const free = freeTables(board!)
      if (!s) return null
      const to = free.find((x) => x.tableId === target)
      const changes = !!to && changesPrice(s, to)
      const move = async () => {
        try {
          await post(`/sessions/${s.sessionId}/transfer`, { tableId: target, rateChangeConfirmed: changes, frames: s.chargeBy === byFrame ? Number(frames) : null })
        } finally {
          await reloadBoard()
        }
        if (changes) toast.warning(`${name(s)} now plays at ${to.label} for ${rateText(to)}. ${s.hasPhone ? "Their phone shows the new rate too." : "No phone is connected, so please tell them."}`, { duration: 10_000 })
        else toast.success(`Game moved to ${to!.label}. The rate stays the same.`)
      }
      if (askRate && changes)
        return (
          <Confirm key="rate" title="The rate is different. Change the table?" description={`From now on, ${name(s)} pays the rate of ${to.label}. What was played until now keeps the old rate.`} action="Yes, change table" onClose={() => setAskRate(false)} onConfirm={async () => { await move(); onClose() }}>
            <dl className="space-y-1.5 rounded-xl bg-wait/15 p-3 text-wait">
              <Fact label={`${t.label}, now`} value={rateText(s)} />
              <Fact label={`${to.label}, new`} value={rateText(to)} />
              {to.chargeBy !== byFrame && <Fact label="Minimum" value={minimumText(to)} />}
            </dl>
            {countFrames(`Frames finished at ${t.label}`)}
          </Confirm>
        )
      return (
          <Confirm title={`Move ${name(s)} from ${t.label}`} description={`The timer keeps running. The rate now is ${rateText(s)}.`} action="Move" disabled={!to} onClose={onClose} onConfirm={async () => (changes ? (setAskRate(true), false) : move())}>
            {free.length === 0 ? (
              <p className="text-sm">No table is free.</p>
            ) : (
              <div role="radiogroup" aria-label="Table" className="grid grid-cols-2 gap-2">
                {free.map((x) => (
                  <Button key={x.tableId} type="button" role="radio" aria-checked={target === x.tableId} variant={target === x.tableId ? "default" : "outline"} className="h-auto flex-col gap-0 whitespace-normal py-2" onClick={() => setTarget(x.tableId)}>
                    {x.label} <span className="text-sm font-normal">{rateText(x)}</span>
                    {x.reservation && <span className="text-sm font-normal">Reserved from {clockTime(x.reservation.startTime)}</span>}
                  </Button>
                ))}
              </div>
            )}
          </Confirm>
      )
    }
    case "member":
      return s && (
        <FindCustomer title={`Who is playing at ${t.label}?`} description="Only add somebody you know or have checked. Their plan's discount goes on the bill." search={s.memberClaim ?? ""} current={s.member?.fullName} onClose={onClose}
          onPick={async (c) => act(`/sessions/${s.sessionId}/member`, { customerId: c?.customerId ?? null })()} />
      )
    case "order":
      return s && <AddOrder sessionId={s.sessionId} onClose={onClose} />
    case "give": {
      const person = nextInLine(board).find((n) => n.tableId === t.tableId)?.person
      return person ? <GiveTable person={person} tableId={t.tableId} onClose={onClose} /> : null
    }
    case "phone":
      return s && <PhoneCode sessionId={s.sessionId} label={t.label} onClose={onClose} />
  }
}

function KeepPlaying({ onClick, onClose }: { onClick: () => Promise<unknown>; onClose: () => void }) {
  const { busy, run } = useAction()
  return (
    <Button type="button" variant="link" className="justify-self-start px-0" disabled={busy} onClick={async () => (await run(onClick, "Game continues")) && onClose()}>
      They want to keep playing
    </Button>
  )
}

function PhoneCode({ sessionId, label, onClose }: { sessionId: number; label: string; onClose: () => void }) {
  const [code, setCode] = React.useState("")
  if (!code)
    return (
      <Confirm title="Connect a phone" description="Makes a 6-digit code for the customer. The new phone replaces the one connected now." action="Make code" onClose={() => {}} extra={{ label: "Close", onClick: async () => onClose() }} onConfirm={async () => setCode((await post<{ code: string }>(`/sessions/${sessionId}/link-code`)).code)} />
    )
  return (
    <Confirm title="Give this code to the customer" description={`They scan the QR code at ${label}, tap "I have a code" and type it. It works once, for 5 minutes.`} action="Done" onClose={onClose} onConfirm={async () => {}}>
      <p className="text-center font-mono text-4xl font-bold tracking-widest" data-testid="link-code">{code}</p>
    </Confirm>
  )
}
