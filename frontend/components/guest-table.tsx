"use client"

import * as React from "react"
import { CircleHelp, WifiOff } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Card, CardContent } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { InvoiceView } from "@/components/invoice-view"
import { useAction } from "@/hooks/use-action"
import { useLive, useServerClock } from "@/hooks/use-live"
import { api, ApiError, type GuestSession, type GuestView, post } from "@/lib/api"
import { clockTime, duration, minimumText, money, rateText, setFormats } from "@/lib/format"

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
      <h1 className="text-2xl font-bold">{title}</h1>
      {text && <p className="text-muted-foreground">{text}</p>}
      {children}
    </main>
  )
}

function Visit({ code }: { code: string }) {
  const [view, setView] = React.useState<GuestView | null>(null)
  const [error, setError] = React.useState<ApiError | null>(null)
  const [dismissed, setDismissed] = React.useState("")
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

  const { session, request, invoice, table } = view
  const key = request ? `r${request.requestId}-${request.status}` : session ? `s${session.sessionId}` : ""
  const playing = session?.status === 1
  const showBill = !playing && request?.status !== 1 && session && invoice && dismissed !== key

  let content: React.ReactNode
  if (playing) content = <Playing session={session} now={now} busy={busy} onStop={() => send("request-stop")} />
  else if (request?.status === 1)
    content = (
      <Card>
        <CardContent className="pt-6 space-y-4 text-center">
          <h2 className="text-xl font-semibold">Waiting for the staff</h2>
          <p className="text-muted-foreground">
            We asked the staff to start {request.tableLabel}. Your time has not started. This page changes by itself when they answer.
          </p>
          <Button variant="outline" size="lg" className="w-full" disabled={busy} onClick={() => void send("cancel-request")}>
            Cancel my request
          </Button>
        </CardContent>
      </Card>
    )
  else if (showBill)
    content = (
      <>
        <Card>
          <CardContent className="pt-6 space-y-4">
            <h2 className="text-center text-xl font-semibold">{invoice.status === 3 ? "Thank you for playing" : "Please pay at the counter"}</h2>
            <InvoiceView invoice={invoice} />
          </CardContent>
        </Card>
        <Button variant="outline" size="lg" className="w-full" onClick={() => setDismissed(key)}>
          Play again
        </Button>
      </>
    )
  else {
    const notice =
      dismissed === key ? null
      : request?.status === 3 ? { title: "The staff could not start your game", text: request.decisionReason }
      : request?.status === 5 ? { title: "Your request ran out of time", text: "Please ask again or see the staff." }
      : session?.status === 4 ? { title: "Your game was cancelled", text: "Nothing is charged for the table." }
      : null
    content = (
      <>
        {notice && (
          <div role="status" className="rounded-lg bg-amber-100 p-4 text-amber-900">
            <p className="font-semibold">{notice.title}</p>
            {notice.text && <p>{notice.text}</p>}
          </div>
        )}
        <Landing view={view} busy={busy} onPlay={(name) => send("request", { name })} onConnect={(c) => send("connect", { code: c }, "Phone connected")} />
      </>
    )
  }

  return (
    <main className="mx-auto flex min-h-svh max-w-md flex-col gap-4 p-4 pb-8">
      <header className="pt-4 text-center">
        <p className="text-muted-foreground">{view.club.name || "Snooker Club"}</p>
        <h1 className="text-3xl font-bold">{((playing || showBill) && session.tableLabel) || table.label}</h1>
      </header>
      {(!connected || error) && (
        <p role="status" className="flex items-center justify-center gap-2 rounded-lg bg-amber-100 p-2 text-sm text-amber-900">
          <WifiOff className="size-4" /> Reconnecting… This may be out of date.
        </p>
      )}
      {content}
      <Button variant="ghost" size="lg" className="mt-auto" disabled={busy} onClick={() => void send("help", undefined, "The staff have been told")}>
        <CircleHelp className="size-5" /> Ask the staff for help
      </Button>
    </main>
  )
}

function Landing({ view, busy, onPlay, onConnect }: {
  view: GuestView
  busy: boolean
  onPlay: (name: string) => void
  onConnect: (code: string) => void
}) {
  const [name, setName] = React.useState("")
  const [linkCode, setLinkCode] = React.useState("")
  const [hasCode, setHasCode] = React.useState(false)
  const { table } = view
  return (
    <>
      <Card>
        <CardContent className="pt-6 space-y-4">
          <div className="text-center">
            <h2 className="text-xl font-semibold">
              {table.state === "available" ? "This table is free" : table.state === "occupied" ? "This table is being used" : "This table is out of service"}
            </h2>
            {table.state !== "outOfService" && (
              <p className="mt-1 text-muted-foreground">
                {rateText(table)}
                <br />
                {minimumText(table)}
              </p>
            )}
            {table.state !== "available" && <p className="mt-2">Please ask the staff for another table.</p>}
          </div>
          {table.state === "available" && (
            <form
              className="space-y-3"
              onSubmit={(e) => {
                e.preventDefault()
                onPlay(name)
              }}
            >
              <div className="space-y-2">
                <Label htmlFor="name">Your name (optional)</Label>
                <Input id="name" className="h-11 text-base" maxLength={100} autoComplete="name" value={name} onChange={(e) => setName(e.target.value)} />
              </div>
              <Button type="submit" size="lg" className="h-12 w-full text-base" disabled={busy}>
                Ask to play
              </Button>
              <p className="text-center text-sm text-muted-foreground">Your time starts when the staff say yes.</p>
            </form>
          )}
        </CardContent>
      </Card>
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
              <Input id="link" className="h-11 text-base" inputMode="numeric" autoComplete="one-time-code" maxLength={6} required value={linkCode} onChange={(e) => setLinkCode(e.target.value)} />
            </div>
            <Button type="submit" size="lg" className="h-11" disabled={busy}>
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

function Playing({ session: s, now, busy, onStop }: { session: GuestSession; now: number; busy: boolean; onStop: () => void }) {
  const [asking, setAsking] = React.useState(false)
  const stopped = s.stopRequestedAt
  return (
    <>
      <Card>
        <CardContent className="pt-6 space-y-4 text-center">
          <div>
            <p className="text-muted-foreground">Time played</p>
            <p className="font-mono text-5xl font-bold tabular-nums" data-testid="timer">
              {duration(s.startTime, stopped ? new Date(stopped).getTime() : now)}
            </p>
            <p className="text-sm text-muted-foreground">Started at {clockTime(s.startTime)}</p>
          </div>
          <div className="rounded-lg bg-muted p-3">
            <p className="text-sm text-muted-foreground">Estimate so far</p>
            <p className="text-2xl font-semibold tabular-nums">{money(s.estimatedCharge ?? 0)}</p>
            <p className="text-sm text-muted-foreground">
              {rateText(s)}
              <br />
              {minimumText(s)}
              {s.chargeBlockMinutes > 1 && (
                <>
                  <br />
                  Time is charged in blocks of {s.chargeBlockMinutes} minutes
                </>
              )}
            </p>
          </div>
          {stopped && (
            <div role="status" className="rounded-lg bg-amber-100 p-3 text-amber-900">
              <p className="font-semibold">Waiting for the staff</p>
              <p className="text-sm">You asked to stop at {clockTime(stopped)}. The staff will confirm and make your bill.</p>
            </div>
          )}
        </CardContent>
      </Card>
      {!stopped &&
        (asking ? (
          <Card>
            <CardContent className="pt-6 space-y-3 text-center">
              <p className="font-semibold">Stop playing now?</p>
              <div className="grid grid-cols-2 gap-2">
                <Button size="lg" variant="outline" onClick={() => setAsking(false)}>
                  Keep playing
                </Button>
                <Button size="lg" variant="destructive" disabled={busy} onClick={() => {
                  setAsking(false)
                  onStop()
                }}>
                  Yes, stop
                </Button>
              </div>
            </CardContent>
          </Card>
        ) : (
          <Button size="lg" className="h-12 w-full text-base" onClick={() => setAsking(true)}>
            Ask to stop
          </Button>
        ))}
    </>
  )
}
