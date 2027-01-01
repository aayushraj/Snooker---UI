"use client"

import * as React from "react"
import { ArrowRightLeft, Ban, CircleHelp, MoreVertical, Play, Smartphone, StopCircle } from "lucide-react"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { useAction } from "@/hooks/use-action"
import { type BoardSession, type BoardTable, post } from "@/lib/api"
import { clockTime, duration, minimumText, money, rateText } from "@/lib/format"

type Action = "start" | "approve" | "reject" | "stop" | "cancel" | "transfer" | "phone"
interface Open {
  action: Action
  table: BoardTable
  requestId?: number
}

function status(t: BoardTable) {
  if (t.session?.stopRequestedAt) return { text: "Wants to stop", color: "bg-red-100 text-red-900" }
  if (t.session) return { text: "Playing", color: "bg-green-100 text-green-900" }
  if (t.status === 2) return { text: "Maintenance", color: "bg-gray-200 text-gray-800" }
  if (t.status === 3) return { text: "Out of order", color: "bg-gray-200 text-gray-800" }
  if (t.requests.length) return { text: "New request", color: "bg-amber-100 text-amber-900" }
  return { text: "Available", color: "bg-blue-100 text-blue-900" }
}

const name = (s: BoardSession) => s.guestName || "Walk-in customer"

export function TablesOverview() {
  const { board, can } = useStaff()
  const [open, setOpen] = React.useState<Open | null>(null)
  if (!board) return <p className="text-muted-foreground">Loading tables…</p>
  return (
    <>
      <PageHeader title="Tables" description="Live view of every table" />
      {board.tables.length === 0 && (
        <p className="rounded-lg border border-dashed p-8 text-center text-muted-foreground">
          No tables yet. {can("TABLE.MANAGE") ? "Add a rate and your tables under Tables & rates." : "Ask the owner to add them."}
        </p>
      )}
      <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
        {board.tables.map((t) => (
          <TableCard key={t.tableId} table={t} onOpen={(action, requestId) => setOpen({ action, table: t, requestId })} />
        ))}
      </div>
      {open && <ActionDialog open={open} onClose={() => setOpen(null)} />}
    </>
  )
}

function TableCard({ table: t, onOpen }: { table: BoardTable; onOpen: (action: Action, requestId?: number) => void }) {
  const { now, can, reloadBoard } = useStaff()
  const { busy, run } = useAction()
  const s = t.session
  const state = status(t)
  return (
    <Card className={`gap-3 ${s?.stopRequestedAt || t.requests.length || t.help ? "border-amber-500" : ""}`} data-testid={`table-${t.tableNumber}`}>
      <CardHeader className="flex flex-row items-center justify-between gap-2 space-y-0">
        <CardTitle className="truncate text-lg">{t.label}</CardTitle>
        <Badge className={state.color}>{state.text}</Badge>
      </CardHeader>
      <CardContent className="space-y-3">
        {t.help && (
          <div className="flex items-center justify-between gap-2 rounded-md bg-amber-100 p-2 text-sm text-amber-900">
            <span className="flex items-center gap-2">
              <CircleHelp className="size-4" /> Needs help since {clockTime(t.help.createdDate)}
            </span>
            <Button size="sm" variant="outline" disabled={busy} onClick={() => void run(async () => { await post(`/help/${t.help!.helpRequestId}/done`); await reloadBoard() })}>
              Done
            </Button>
          </div>
        )}

        {s ? (
          <>
            <div className="flex items-end justify-between gap-2">
              <div className="min-w-0">
                <p className="truncate font-medium">{name(s)}</p>
                <p className="text-sm text-muted-foreground">Started {clockTime(s.startTime)}</p>
              </div>
              <div className="text-right">
                <p className="font-mono text-2xl font-bold tabular-nums">{duration(s.startTime, now)}</p>
                <p className="text-sm tabular-nums text-muted-foreground">About {money(s.estimatedCharge)}</p>
              </div>
            </div>
            {s.stopRequestedAt && <p className="rounded-md bg-red-50 p-2 text-sm text-red-900">Asked to stop at {clockTime(s.stopRequestedAt)}</p>}
            <div className="flex gap-2">
              {can("SESSION.STOP") && (
                <Button className="flex-1" variant={s.stopRequestedAt ? "default" : "outline"} onClick={() => onOpen("stop")}>
                  <StopCircle className="size-4" /> Stop
                </Button>
              )}
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button variant="outline" size="icon" aria-label={`More actions for ${t.label}`}>
                    <MoreVertical className="size-4" />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end">
                  {can("SESSION.TRANSFER") && (
                    <DropdownMenuItem onSelect={() => onOpen("transfer")}>
                      <ArrowRightLeft /> Move to another table
                    </DropdownMenuItem>
                  )}
                  {can("SESSION.START") && (
                    <DropdownMenuItem onSelect={() => onOpen("phone")}>
                      <Smartphone /> Connect {s.hasPhone ? "another" : "a"} phone
                    </DropdownMenuItem>
                  )}
                  {can("SESSION.CANCEL") && (
                    <DropdownMenuItem variant="destructive" onSelect={() => onOpen("cancel")}>
                      <Ban /> Started by mistake
                    </DropdownMenuItem>
                  )}
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
          </>
        ) : (
          <>
            <p className="text-sm text-muted-foreground">
              {rateText(t)}
              <br />
              {minimumText(t)}
            </p>
            {t.requests.map((r) => (
              <div key={r.requestId} className="flex items-center justify-between gap-2 rounded-md bg-amber-50 p-2">
                <div className="min-w-0 text-sm">
                  <p className="truncate font-medium">{r.guestName || "Walk-in customer"}</p>
                  <p className="text-muted-foreground">Asked at {clockTime(r.createdDate)}</p>
                </div>
                {can("SESSION.START") && (
                  <div className="flex gap-1">
                    <Button size="sm" variant="outline" onClick={() => onOpen("reject", r.requestId)}>
                      Reject
                    </Button>
                    <Button size="sm" onClick={() => onOpen("approve", r.requestId)}>
                      Approve
                    </Button>
                  </div>
                )}
              </div>
            ))}
            {t.status === 1 && t.requests.length === 0 && can("SESSION.START") && (
              <Button className="w-full" variant="outline" onClick={() => onOpen("start")}>
                <Play className="size-4" /> Start
              </Button>
            )}
          </>
        )}
      </CardContent>
    </Card>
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
