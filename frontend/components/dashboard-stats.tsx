"use client"

import * as React from "react"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { api, type CustomerRow, type StockOverview } from "@/lib/api"
import { dateTime, money } from "@/lib/format"

interface Backup {
  lastAt: string | null
  problem: string | null
}

interface Today {
  takings: number
  sessionsStarted: number
  sessionsCancelled: number
  unpaidCount: number
  unpaidAmount: number
}

function Stat({ title, value, note }: { title: string; value: React.ReactNode; note?: string }) {
  return (
    <Card>
      <CardHeader className="pb-2">
        <CardTitle className="text-sm font-medium text-muted-foreground">{title}</CardTitle>
      </CardHeader>
      <CardContent>
        <div className="text-2xl font-bold tabular-nums">{value}</div>
        {note && <p className="text-xs text-muted-foreground">{note}</p>}
      </CardContent>
    </Card>
  )
}

export function DashboardStats() {
  const { board, can, version, go } = useStaff()
  const [today, setToday] = React.useState<Today | null>(null)
  const [backup, setBackup] = React.useState<Backup | null>(null)
  const mayReport = can("REPORT.VIEW")
  const mayStock = can("STOCK.MANAGE")
  const mayCheck = can("KYC.VERIFY") && can("CUSTOMER.MANAGE")
  const [low, setLow] = React.useState<string[]>([])
  const [toCheck, setToCheck] = React.useState(0)

  React.useEffect(() => {
    if (mayStock) api<StockOverview>("/stock").then((s) => setLow(s.items.filter((i) => i.isLow && i.itemType !== 3).map((i) => `${i.itemName} (${i.inStock})`))).catch(() => {})
    if (mayCheck) api<CustomerRow[]>("/customers?toCheck=true").then((c) => setToCheck(c.length)).catch(() => {})
  }, [mayStock, mayCheck, version])

  React.useEffect(() => {
    if (!mayReport) return
    // After a failure the last figures stay; both are asked for again on the next update.
    api<Today>("/today").then(setToday).catch(() => {})
    api<Backup | null>("/backup").then(setBackup).catch(() => {})
  }, [mayReport, version])

  const tables = board?.tables ?? []
  const playing = tables.filter((t) => t.session).length
  const outOfService = tables.filter((t) => t.status !== 1).length
  return (
    <>
      <PageHeader title="Dashboard" description="The club right now" />
      {backup?.problem && (
        <p role="alert" className="mb-4 rounded-xl bg-wait/15 p-4 text-wait">
          <b>{backup.problem}</b> {backup.lastAt ? `The newest backup is from ${dateTime(backup.lastAt)}.` : "There is no backup yet."}
        </p>
      )}
      {toCheck > 0 && (
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-xl bg-wait/15 p-4 text-wait">
          <span>{toCheck === 1 ? "1 customer waits" : `${toCheck} customers wait`} for an identity check.</span>
          <Button variant="outline" className="h-11" onClick={() => go("members")}>Open members</Button>
        </div>
      )}
      {low.length > 0 && (
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-xl bg-wait/15 p-4 text-wait">
          <span className="min-w-0 break-words"><b>Running low:</b> {low.join(", ")}</span>
          <Button variant="outline" className="h-11" onClick={() => go("stock")}>Open stock</Button>
        </div>
      )}
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <Stat title="Playing" value={board ? playing : "–"} note={`of ${tables.length} tables`} />
        <Stat title="Available" value={board ? tables.length - playing - outOfService : "–"} note={outOfService ? `${outOfService} out of service` : undefined} />
        <Stat title="Requests to play" value={board ? tables.reduce((n, t) => n + t.requests.length, 0) : "–"} />
        <Stat title="Want to stop" value={board ? tables.filter((t) => t.session?.stopRequestedAt).length : "–"} />
      </div>
      {mayReport && (
        <>
          <h2 className="mb-3 mt-8 text-lg font-semibold">Today</h2>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Stat title="Money received" value={today ? money(today.takings) : "–"} />
            <Stat title="Games started" value={today?.sessionsStarted ?? "–"} />
            <Stat title="Games cancelled" value={today?.sessionsCancelled ?? "–"} note="Not charged" />
            <Stat title="Still to be paid" value={today ? money(today.unpaidAmount) : "–"} note={today ? `${today.unpaidCount} bills, any day` : undefined} />
          </div>
        </>
      )}
    </>
  )
}
