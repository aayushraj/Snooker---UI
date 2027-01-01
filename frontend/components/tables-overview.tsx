"use client"

import * as React from "react"
import { ArrowRightLeft, Ban, Check, CircleHelp, Clock3, Minus, MoreVertical, Play, Smartphone, Square, StopCircle } from "lucide-react"
import { FlatTable } from "@/components/flat-table"
import { Button } from "@/components/ui/button"
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Sheet, SheetContent, SheetDescription, SheetTitle } from "@/components/ui/sheet"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { useAction } from "@/hooks/use-action"
import { type BoardSession, type BoardTable, post } from "@/lib/api"
import { waiting } from "@/lib/board"
import { clockTime, duration, minimumText, money, rateText } from "@/lib/format"

type Action = "start" | "approve" | "reject" | "stop" | "cancel" | "transfer" | "phone"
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
  closed: { text: "Out of service", color: "text-muted-foreground", icon: Minus },
}
type State = keyof typeof states

function stateOf(t: BoardTable): State {
  if (t.session) return t.session.stopRequestedAt ? "stopping" : "playing"
  if (t.status !== 1) return "closed"
  return t.requests.length ? "asked" : "free"
}
const closedText = (t: BoardTable) => (t.status === 2 ? "Maintenance" : "Out of order")

const name = (s: BoardSession) => s.guestName || "Walk-in customer"

export function TablesOverview() {
  const { board, can } = useStaff()
  const [open, setOpen] = React.useState<Open | null>(null)
  const [filter, setFilter] = React.useState<State | null>(null)
  // Chosen once and then only by the person, so the buttons never change under their finger.
  const [selectedId, setSelectedId] = React.useState<number | null>(null)
  const [sheet, setSheet] = React.useState(false)
  const first = board && (waiting(board)[0]?.tableId ?? board.tables[0]?.tableId)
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
              <b className="mr-1.5 text-lg tabular-nums">{board.tables.filter((t) => stateOf(t) === s).length}</b>
              {states[s].text}
            </button>
          ))}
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
              <Tile key={t.tableId} table={t} selected={t === selected} faded={filter !== null && stateOf(t) !== filter} onSelect={() => select(t.tableId)} />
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
  const { board } = useStaff()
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
            <Button variant="outline" className="h-11 border-ring bg-ring/12 px-3" onClick={() => onReview(item.tableId)}>
              Review
            </Button>
          </li>
        ))}
      </ul>
    </section>
  )
}

function Tile({ table: t, selected, faded, onSelect }: { table: BoardTable; selected: boolean; faded: boolean; onSelect: () => void }) {
  const { now } = useStaff()
  const s = t.session
  const key = stateOf(t)
  const state = states[key]
  const extra = t.requests.length > 1 ? ` and ${t.requests.length - 1} more` : ""
  const note =
    key === "playing" ? `About ${money(s!.estimatedCharge)}`
    : key === "stopping" ? `Asked at ${clockTime(s!.stopRequestedAt!)}`
    : key === "asked" ? `${t.requests[0].guestName || "Walk-in customer"}${extra}, asked at ${clockTime(t.requests[0].createdDate)}`
    : key === "closed" ? closedText(t)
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
  const { now, can, reloadBoard } = useStaff()
  const { busy, run } = useAction()
  const s = t.session
  const key = stateOf(t)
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
          <Button variant="outline" disabled={busy} onClick={() => void run(async () => { await post(`/help/${t.help!.helpRequestId}/done`); await reloadBoard() })}>
            Done
          </Button>
        </div>
      )}
      {s && <p className="font-display text-[54px] font-semibold leading-none tabular-nums">{duration(s.startTime, now)}</p>}
      <dl className="space-y-1.5">
        {s && (
          <>
            <Fact label="Customer" value={name(s)} />
            <Fact label="Started" value={clockTime(s.startTime)} />
            {s.stopRequestedAt && <Fact label="Asked to stop" value={clockTime(s.stopRequestedAt)} />}
            <Fact label="Estimate" value={money(s.estimatedCharge)} />
          </>
        )}
        <Fact label="Rate" value={rateText(s ? { ...t, ratePerMinute: s.ratePerMinute } : t)} />
      </dl>
      {!s && <p className="text-muted-foreground">{minimumText(t)}</p>}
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
              <p className="text-sm text-muted-foreground">Asked at {clockTime(r.createdDate)}</p>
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
        <Button className="h-12 w-full text-base" onClick={() => onOpen("start")}>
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

  switch (action) {
    case "start":
      return (
        <Confirm title={`Start ${t.label}?`} description={`The timer starts now. ${rateText(t)}. ${minimumText(t)}.`} action="Start game" success={`${t.label} started`} onClose={onClose} onConfirm={act(`/tables/${t.tableId}/start`, { guestName: text })}>
          {field("Customer name (optional)")}
        </Confirm>
      )
    case "approve": {
      const request = t.requests.find((r) => r.requestId === requestId)
      return (
        <Confirm title={`Start ${t.label} for ${request?.guestName || "this customer"}?`} description="Check that the customer is at the table. The timer starts now." action="Start game" success={`${t.label} started`} onClose={onClose} onConfirm={act(`/requests/${requestId}/approve`)} />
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
        const { invoiceId } = await post<{ invoiceId: number }>(`/sessions/${s.sessionId}/stop`, { atRequestedTime })
        await reloadBoard()
        if (can("BILLING.VIEW")) openInvoice(invoiceId)
      }
      if (!s.stopRequestedAt)
        return <Confirm title={`Stop ${t.label}?`} description={`${name(s)} has played ${duration(s.startTime, now)}. The bill is made now and cannot be undone.`} action="Stop and make bill" onClose={onClose} onConfirm={stop(false)} />
      return (
        <Confirm
          title={`Stop ${t.label}?`}
          description={`${name(s)} asked to stop at ${clockTime(s.stopRequestedAt)}, after ${duration(s.startTime, new Date(s.stopRequestedAt).getTime())}. Charge up to then, or up to now if they kept playing.`}
          action={`Charge until ${clockTime(s.stopRequestedAt)}`}
          extra={{ label: "Charge until now", onClick: stop(false) }}
          onClose={onClose}
          onConfirm={stop(true)}
        >
          <KeepPlaying onClick={act(`/sessions/${s.sessionId}/keep-playing`)} onClose={onClose} />
        </Confirm>
      )
    }
    case "cancel":
      return (
        s && (
          <Confirm title={`Cancel the game at ${t.label}?`} description="Use this only when a game was started by mistake. Nothing is charged, and your name and reason are recorded." action="Cancel game" destructive disabled={!text.trim()} success="Game cancelled" onClose={onClose} onConfirm={act(`/sessions/${s.sessionId}/cancel`, { reason: text })}>
            {field("Reason", true)}
          </Confirm>
        )
      )
    case "transfer": {
      const free = board!.tables.filter((x) => x.status === 1 && !x.session)
      return (
        s && (
          <Confirm title={`Move ${name(s)} from ${t.label}`} description={`The timer keeps running and the rate stays ${rateText({ ...t, ratePerMinute: s.ratePerMinute })}.`} action="Move" disabled={target === null} success="Game moved" onClose={onClose} onConfirm={act(`/sessions/${s.sessionId}/transfer`, { tableId: target })}>
            {free.length === 0 ? (
              <p className="text-sm">No table is free.</p>
            ) : (
              <div role="radiogroup" aria-label="Table" className="grid grid-cols-2 gap-2">
                {free.map((x) => (
                  <Button key={x.tableId} type="button" role="radio" aria-checked={target === x.tableId} variant={target === x.tableId ? "default" : "outline"} onClick={() => setTarget(x.tableId)}>
                    {x.label}
                  </Button>
                ))}
              </div>
            )}
          </Confirm>
        )
      )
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
