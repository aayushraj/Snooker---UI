"use client"

import * as React from "react"
import { CircleHelp, UtensilsCrossed, WifiOff } from "lucide-react"
import { Arena } from "@/components/arena"
import { FlatTable } from "@/components/flat-table"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { GuestMenu, GuestOrders } from "@/components/guest-food"
import { JoinWaiting, Waiting } from "@/components/guest-waiting"
import { InvoiceView } from "@/components/invoice-view"
import { useAction } from "@/hooks/use-action"
import { useLive, useServerClock } from "@/hooks/use-live"
import { api, ApiError, byFrame, byMinute, type GuestSession, type GuestView, post } from "@/lib/api"
import { discountText, clockTime, duration, framesText, minimumText, money, partText, rateText, setFormats } from "@/lib/format"

export function GuestTable() {
  const [code, setCode] = React.useState<string | null>()
  React.useEffect(() => setCode(new URLSearchParams(window.location.search).get("c")), [])
  if (code === undefined) return null
  if (!code) return <Message title="Scan the QR code on your table" text="This page needs the code printed at the table." />
  return <Visit code={code} />
}

function Message({ title, text, children }: { title: string; text?: string; children?: React.ReactNode }) {
  return (
    <main className="mx-auto flex min-h-svh max-w-md flex-col items-center justify-center gap-3 p-6 text-center">
      <h1 className="font-display text-3xl font-semibold">{title}</h1>
      {text && <p className="text-muted-foreground">{text}</p>}
      {children}
    </main>
  )
}

function Visit({ code }: { code: string }) {
  const [view, setView] = React.useState<GuestView | null>(null)
  const [error, setError] = React.useState<ApiError | null>(null)
  const [dismissed, setDismissed] = React.useState("")
  const [menuOpen, setMenuOpen] = React.useState(false)
  const [name, setName] = React.useState("")
  const { busy, run } = useAction()
  const path = `/guest/${encodeURIComponent(code)}`

  const load = React.useCallback(async () => {
    try {
      const next = await api<GuestView>(path)
      setFormats(next.club)
      setView(next)
      setError(null)
    } catch (e) {
      setError(e as ApiError)
    }
  }, [path])
  const connected = useLive("table", load)
  const now = useServerClock(view?.serverTime)
  const send = (action: string, body?: unknown, success?: string) =>
    run(async () => {
      try {
        await post(`${path}/${action}`, body)
      } finally {
        await load() // also after a refusal: the table has probably changed
      }
    }, success)

  if (error?.status === 404) return <Message title="QR code not valid" text={error.message} />
  if (!view)
    return error ? (
      <Message title="Cannot load" text={error.message}>
        <Button onClick={() => void load()}>Try again</Button>
      </Message>
    ) : (
      <Message title="Loading…" />
    )

  const { session, request, invoice, table, waiting } = view
  const inLine = waiting && waiting.status <= 2 && session?.status !== 1 && request?.status !== 1
  const ended = waiting && waiting.status > 2 ? waiting : null
  const key = ended ? `w${ended.waitingId}-${ended.status}` : request ? `r${request.requestId}-${request.status}` : session ? `s${session.sessionId}` : ""
  const playing = session?.status === 1
  const showBill = !inLine && !ended && !playing && request?.status !== 1 && session && invoice && dismissed !== key

  const closed = table.state === "outOfService" && !inLine && !playing && !showBill && request?.status !== 1

  let content: React.ReactNode
  let status: { text: string; color: string }
  if (playing) {
    status = session.stopRequestedAt ? { text: "Stopping", color: "text-stop" } : { text: "Playing", color: "" }
    content = <Playing session={session} now={now} busy={busy} onStop={() => send("request-stop")} onMember={(number) => send("member", { number }, "The staff will check it")} />
  } else if (request?.status === 1) {
    status = { text: "Waiting", color: "text-wait" }
    content = (
      <>
        <div>
          <h2 className="font-display text-2xl font-semibold">Waiting for the staff</h2>
          <p className="text-muted-foreground">
            We asked the staff to start {request.tableLabel}.{request.reservationId && " They will check your reservation."} Your time has not started. This page changes by itself when they answer.
          </p>
        </div>
        <Button variant="outline" className={big} disabled={busy} onClick={() => void send("cancel-request")}>
          Cancel my request
        </Button>
      </>
    )
  } else if (inLine) {
    status = waiting.status === 2 ? { text: "Your turn", color: "text-wait" } : { text: "Waiting", color: "text-wait" }
    content = <Waiting waiting={waiting} table={table} now={now} busy={busy} onAccept={() => void send("waiting/accept")} onPlay={() => void send("request", {})} onLeave={() => void send("waiting/leave")} />
  } else if (showBill) {
    const paid = invoice.status === 3
    status = paid ? { text: "Paid", color: "text-free" } : { text: "To pay", color: "text-wait" }
    content = (
      <>
        <h2 className="font-display text-2xl font-semibold">{paid ? "Thank you for playing" : "Please pay at the counter"}</h2>
        <InvoiceView invoice={invoice} />
        <Button variant="outline" className={big} onClick={() => setDismissed(key)}>
          Play again
        </Button>
      </>
    )
  } else {
    status = table.state === "available" ? { text: "Free", color: "text-free" } : { text: { occupied: "In use", held: "Kept", reserved: "Reserved", waitingList: "People waiting", outOfService: "Closed" }[table.state], color: "" }
    const notice =
      dismissed === key ? null
      : ended?.status === 6 ? { title: "Your turn is over", text: "The table was kept for you, but the time ran out. You can join the list again." }
      : request?.status === 3 ? { title: "The staff could not start your game", text: request.decisionReason }
      : request?.status === 5 ? { title: "Your request ran out of time", text: "Please ask again or see the staff." }
      : session?.status === 4 ? { title: "Your game was cancelled", text: "Nothing is charged for the table." }
      : ended ? { title: "You were taken off the waiting list", text: "Please see the staff if this is a mistake." }
      : null
    content = (
      <>
        {notice && (
          <div role="status" className="rounded-xl bg-wait/15 p-4 text-wait">
            <p className="font-semibold">{notice.title}</p>
            {notice.text && <p>{notice.text}</p>}
          </div>
        )}
        <Landing view={view} busy={busy} name={name} onName={setName} onPlay={(myReservation) => send("request", { name, myReservation })} onJoin={(anyTable) => send("waiting/join", { name, anyTable }, "You are on the list")} onConnect={(c) => send("connect", { code: c }, "Phone connected")} />
      </>
    )
  }

  // The table fills whatever height the glass panel below leaves free.
  return (
    <main className="mx-auto flex min-h-svh max-w-md flex-col">
      <div className="relative min-h-96 flex-1">
        {closed ? <FlatTable look="closed" className="absolute inset-x-6 top-1/2 w-[calc(100%-3rem)] -translate-y-1/3" /> : <Arena inPlay={playing || !!showBill} controls={!showBill} />}
        <div className="pointer-events-none absolute inset-x-0 top-0 bg-gradient-to-b from-background from-65% to-transparent p-5 pb-16">
          <header className="flex items-start justify-between gap-3">
            <div className="min-w-0">
              <p className="truncate text-[15px] text-muted-foreground">{view.club.name || "Snooker Club"}</p>
              <h1 className="font-display text-4xl font-semibold leading-tight">{((playing || showBill) && session.tableLabel) || table.label}</h1>
            </div>
            <span className={`glass shrink-0 rounded-full px-3.5 py-1 text-[15px] font-semibold ${status.color}`}>{status.text}</span>
          </header>
          {(!connected || error) && (
            <p role="status" className="mt-2 flex items-center justify-center gap-2 rounded-xl bg-wait/15 p-2 text-sm text-wait">
              <WifiOff className="size-4" /> Reconnecting… This may be out of date.
            </p>
          )}
        </div>
      </div>
      <section className="glass relative -mt-12 flex flex-col gap-4 rounded-t-[28px] border-b-0 px-5 pb-4 pt-5">
        {content}
        {view.orders.length > 0 && <GuestOrders orders={view.orders} playing={playing || !!showBill} busy={busy} onCancel={(id) => void send(`orders/${id}/cancel`, {}, "Order cancelled")} />}
        {view.hasMenu && (
          <Button variant="outline" className={big} onClick={() => setMenuOpen(true)}>
            <UtensilsCrossed className="size-5" /> Food and drinks
          </Button>
        )}
        <Button variant="ghost" size="lg" className="-mt-2 text-base" disabled={busy} onClick={() => void send("help", { atMyGame: playing || !!showBill }, "The staff have been told")}>
          <CircleHelp className="size-5" /> Ask the staff for help
        </Button>
      </section>
      {menuOpen && <GuestMenu path={path} version={view.serverTime} needsName={!playing} name={name} onName={setName} onClose={() => setMenuOpen(false)} onSent={load} />}
    </main>
  )
}

const big = "h-[54px] w-full rounded-2xl text-lg font-semibold"

const titles = {
  available: "This table is free",
  occupied: "This table is being used",
  held: "This table is kept for somebody",
  reserved: "This table is reserved",
  waitingList: "Other people are waiting",
  outOfService: "This table is out of service",
}

function Landing({ view, busy, name, onName, onPlay, onJoin, onConnect }: {
  view: GuestView
  busy: boolean
  name: string
  onName: (name: string) => void
  onPlay: (myReservation: boolean) => void
  onJoin: (anyTable: boolean) => void
  onConnect: (code: string) => void
}) {
  const [linkCode, setLinkCode] = React.useState("")
  const [hasCode, setHasCode] = React.useState(false)
  const { table } = view
  return (
    <>
      <div>
        <h2 className="font-display text-2xl font-semibold">
          {titles[table.state]}
        </h2>
        {table.state !== "outOfService" && (
          <p className="text-muted-foreground">
            {rateText(table)}
            <br />
            {minimumText(table)}
          </p>
        )}
        {table.reservedFrom && table.state !== "outOfService" && <p className="mt-2 text-wait">Reserved from {clockTime(table.reservedFrom)}.</p>}
      </div>
      {table.state === "available" && (
        <form
          className="space-y-3"
          onSubmit={(e) => {
            e.preventDefault()
            onPlay(false)
          }}
        >
          <div className="space-y-2">
            <Label htmlFor="name">Your name (optional)</Label>
            <Input id="name" className="h-12 bg-background/60 text-base md:text-base" maxLength={100} autoComplete="name" value={name} onChange={(e) => onName(e.target.value)} />
          </div>
          <Button type="submit" className={big} disabled={busy}>
            <span className="truncate">Play on {table.label}</span>
          </Button>
          <p className="text-center text-[15px] text-muted-foreground">Your time starts when the staff say yes.</p>
        </form>
      )}
      {table.state === "reserved" && (
        <Button className={big} disabled={busy} onClick={() => onPlay(true)}>
          This is my reservation
        </Button>
      )}
      {table.state !== "available" && <JoinWaiting table={table} count={view.waitingCount} name={name} onName={onName} busy={busy} onJoin={onJoin} />}
      {table.state === "occupied" &&
        (hasCode ? (
          <form
            className="flex items-end gap-2"
            onSubmit={(e) => {
              e.preventDefault()
              onConnect(linkCode)
            }}
          >
            <div className="flex-1 space-y-2">
              <Label htmlFor="link">Code from the staff</Label>
              <Input id="link" className="h-12 bg-background/60 text-base md:text-base" inputMode="numeric" autoComplete="one-time-code" maxLength={6} required value={linkCode} onChange={(e) => setLinkCode(e.target.value)} />
            </div>
            <Button type="submit" size="lg" className="h-12" disabled={busy}>
              Connect
            </Button>
          </form>
        ) : (
          <Button variant="link" onClick={() => setHasCode(true)}>
            I am playing here and have a code
          </Button>
        ))}
    </>
  )
}

function Playing({ session: s, now, busy, onStop, onMember }: { session: GuestSession; now: number; busy: boolean; onStop: () => void; onMember: (number: string) => void }) {
  const [asking, setAsking] = React.useState(false)
  const stopped = s.stopRequestedAt
  return (
    <>
      <RateChange session={s} />
      <div>
        <div className="flex flex-wrap items-end justify-between gap-x-3">
          <div>
            <p className="text-muted-foreground">Time played</p>
            <p className="font-display text-[56px] font-semibold leading-none tabular-nums" data-testid="timer">
              {duration(s.startTime, stopped ? new Date(stopped).getTime() : now)}
            </p>
          </div>
          <div className="ml-auto text-right">
            <p className="text-muted-foreground">Estimate so far</p>
            <p className="font-display text-3xl font-semibold leading-tight tabular-nums">{money((s.estimatedCharge ?? 0) + s.ordersTotal - s.estimatedDiscount)}</p>
          </div>
        </div>
        {s.chargeBy === byFrame && <p className="mt-2 font-semibold">{framesText(s.frames)} counted by the staff</p>}
        {(s.parts.length > 0 || s.ordersTotal > 0 || s.estimatedDiscount > 0) && (
          <ul className="mt-2 text-sm">
            {s.parts.map((p) => (
              <li key={p.sessionPartId}>{p.tableLabel}: {partText(p)}</li>
            ))}
            <li>{s.tableLabel}: {money((s.estimatedCharge ?? 0) - s.parts.reduce((sum, p) => sum + p.amount, 0))}</li>
            {s.ordersTotal > 0 && <li>Orders: {money(s.ordersTotal)}</li>}
            {s.estimatedDiscount > 0 && <li className="text-free">Your discount: - {money(s.estimatedDiscount)}</li>}
          </ul>
        )}
        <p className="mt-2 text-sm text-muted-foreground">
          Started at {clockTime(s.startTime)}. {rateText(s)}. {minimumText(s)}.
          {s.chargeBy === byMinute && s.chargeBlockMinutes > 1 && ` Time is charged in blocks of ${s.chargeBlockMinutes} minutes.`}
        </p>
        {s.reservedFrom && <p className="mt-2 text-wait">This table is reserved from {clockTime(s.reservedFrom)}.</p>}
      </div>
      <Membership session={s} busy={busy} onMember={onMember} />
      {stopped ? (
        <div role="status" className="rounded-xl bg-wait/15 p-3 text-wait">
          <p className="font-semibold">Waiting for the staff</p>
          <p className="text-sm">You asked to stop at {clockTime(stopped)}. The staff will confirm and make your bill.</p>
        </div>
      ) : asking ? (
        <div className="space-y-3">
          <p className="text-lg font-semibold">Stop playing now?</p>
          <div className="grid grid-cols-2 gap-3">
            <Button variant="outline" className={big} onClick={() => setAsking(false)}>
              Keep playing
            </Button>
            <Button variant="destructive" className={big} disabled={busy} onClick={() => {
              setAsking(false)
              onStop()
            }}>
              Yes, stop
            </Button>
          </div>
        </div>
      ) : (
        <Button className={big} onClick={() => setAsking(true)}>
          Ask to stop
        </Button>
      )}
    </>
  )
}

/** The customer's plan, or a way to say they have one. The staff check it, so a number alone gives nobody a discount. */
function Membership({ session: s, busy, onMember }: { session: GuestSession; busy: boolean; onMember: (number: string) => void }) {
  const [asking, setAsking] = React.useState(false)
  const [number, setNumber] = React.useState("")
  if (s.member)
    return (
      <p className="break-words rounded-xl bg-free/12 p-3">
        <b>{s.member.fullName}</b>{s.member.planName ? `, ${s.member.planName}. ${discountText(s.member)}.` : ". You have no plan now."}
      </p>
    )
  if (s.claimedMember) return <p role="status" className="text-wait">The staff are checking your membership.</p>
  if (!asking)
    return (
      <Button variant="link" className="h-11 self-start px-0 text-base" onClick={() => setAsking(true)}>
        I am a member
      </Button>
    )
  return (
    <form
      className="flex items-end gap-2"
      onSubmit={(e) => {
        e.preventDefault()
        onMember(number)
      }}
    >
      <div className="min-w-0 flex-1 space-y-2">
        <Label htmlFor="member-number">Your phone or member number</Label>
        <Input id="member-number" required autoFocus className="h-12 bg-background/60 text-base md:text-base" maxLength={30} value={number} onChange={(e) => setNumber(e.target.value)} />
      </div>
      <Button type="submit" size="lg" className="h-12" disabled={busy}>
        Send
      </Button>
    </form>
  )
}

/** Tells the customer that the move to this table changed the price, until they say they have seen it. */
function RateChange({ session: s }: { session: GuestSession }) {
  const last = s.parts.at(-1)
  const [seen, setSeen] = React.useState(() => Number(window.localStorage.getItem("seen-rate-change")))
  if (!last || seen >= last.sessionPartId) return null
  const dismiss = () => {
    window.localStorage.setItem("seen-rate-change", String(last.sessionPartId))
    setSeen(last.sessionPartId)
  }
  return (
    <div role="alert" className="space-y-3 rounded-xl bg-wait/15 p-4 text-wait">
      <p className="font-semibold">Your rate has changed</p>
      <p>
        You were moved to {s.tableLabel} at {clockTime(last.endTime)}. From then on it is {rateText(s)}. Before, it was {rateText({ ...last, minimumType: 1, minimumMinutes: 0, minimumAmount: 0 })}, and what you played until the move keeps that price.
      </p>
      <Button variant="outline" className="h-11 w-full text-base" onClick={dismiss}>
        OK
      </Button>
    </div>
  )
}
