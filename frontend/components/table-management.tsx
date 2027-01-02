"use client"

import * as React from "react"
import QRCode from "qrcode"
import { Plus, Printer } from "lucide-react"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { PrintArea } from "@/components/print-area"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { useAction } from "@/hooks/use-action"
import { api, byFrame, byMinute, customerChooses, post, type RateTerms } from "@/lib/api"
import { minimumText, rateText } from "@/lib/format"

interface Rate extends RateTerms {
  tableRateId: number
  rateName: string
}
interface ClubTable {
  tableId: number
  tableNumber: string
  tableName: string | null
  label: string
  tableRateId: number
  rateName: string
  status: number
  qrCode: string
}

const statuses: Record<number, string> = { 1: "In service", 2: "Maintenance", 3: "Out of order" }
export const selectClass = "h-9 w-full rounded-md border bg-background px-3 text-sm"

export function TableManagement() {
  const { version } = useStaff()
  const { run } = useAction()
  const [rates, setRates] = React.useState<Rate[] | null>(null)
  const [tables, setTables] = React.useState<ClubTable[]>([])
  const [editRate, setEditRate] = React.useState<Partial<Rate> | null>(null)
  const [editTable, setEditTable] = React.useState<Partial<ClubTable> | null>(null)
  const [qr, setQr] = React.useState<ClubTable[] | null>(null)

  const load = React.useCallback(async () => {
    const [r, t] = await Promise.all([api<Rate[]>("/config/rates"), api<ClubTable[]>("/config/tables")])
    setRates(r)
    setTables(t)
  }, [])
  React.useEffect(() => {
    void run(load)
  }, [load, run, version])

  if (!rates) return <p className="text-muted-foreground">Loading…</p>
  return (
    <>
      <PageHeader title="Tables & rates" description="Changing a rate does not affect games already being played" />
      <div className="grid items-start gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader className="flex flex-row items-center justify-between space-y-0">
            <CardTitle>Rates</CardTitle>
            <Button size="sm" onClick={() => setEditRate({ minimumType: 1, chargeBy: byMinute })}>
              <Plus className="size-4" /> Add rate
            </Button>
          </CardHeader>
          <CardContent className="divide-y">
            {rates.length === 0 && <p className="text-sm text-muted-foreground">Start here: add what a table costs per minute or per frame.</p>}
            {rates.map((r) => (
              <div key={r.tableRateId} className="flex items-center justify-between gap-3 py-3">
                <div>
                  <p className="font-medium">{r.rateName}</p>
                  <p className="text-sm text-muted-foreground">
                    {rateText(r)}. {minimumText(r)}.
                  </p>
                </div>
                <Button size="sm" variant="outline" onClick={() => setEditRate(r)}>
                  Edit
                </Button>
              </div>
            ))}
          </CardContent>
        </Card>

        <Card>
          <CardHeader className="flex flex-row items-center justify-between space-y-0">
            <CardTitle>Tables</CardTitle>
            <div className="flex gap-2">
              {tables.length > 0 && (
                <Button size="sm" variant="outline" onClick={() => setQr(tables)}>
                  <Printer className="size-4" /> All QR codes
                </Button>
              )}
              <Button size="sm" disabled={rates.length === 0} onClick={() => setEditTable({ status: 1, tableRateId: rates[0]?.tableRateId })}>
                <Plus className="size-4" /> Add table
              </Button>
            </div>
          </CardHeader>
          <CardContent className="divide-y">
            {tables.length === 0 && <p className="text-sm text-muted-foreground">No tables yet.</p>}
            {tables.map((t) => (
              <div key={t.tableId} className="flex items-center justify-between gap-3 py-3">
                <div>
                  <p className="font-medium">
                    {t.label} {t.status !== 1 && <Badge variant="secondary">{statuses[t.status]}</Badge>}
                  </p>
                  <p className="text-sm text-muted-foreground">
                    Number {t.tableNumber} · {t.rateName}
                  </p>
                </div>
                <div className="flex gap-2">
                  <Button size="sm" variant="outline" onClick={() => setQr([t])}>
                    QR code
                  </Button>
                  <Button size="sm" variant="outline" onClick={() => setEditTable(t)}>
                    Edit
                  </Button>
                </div>
              </div>
            ))}
          </CardContent>
        </Card>
      </div>
      {editRate && <RateDialog rate={editRate} onClose={() => setEditRate(null)} onSaved={load} />}
      {editTable && <TableDialog table={editTable} rates={rates} onClose={() => setEditTable(null)} onSaved={load} />}
      {qr && <QrDialog tables={qr} onClose={() => setQr(null)} onSaved={load} />}
    </>
  )
}

function RateDialog({ rate, onClose, onSaved }: { rate: Partial<Rate>; onClose: () => void; onSaved: () => Promise<void> }) {
  const [form, setForm] = React.useState({
    rateName: rate.rateName ?? "",
    chargeBy: rate.chargeBy ?? byMinute,
    ratePerMinute: rate.ratePerMinute?.toString() ?? "",
    ratePerFrame: rate.ratePerFrame?.toString() ?? "",
    minimumType: rate.minimumType ?? 1,
    minimum: (rate.minimumType === 2 ? rate.minimumAmount : rate.minimumMinutes)?.toString() ?? "0",
  })
  const id = rate.tableRateId
  const minute = form.chargeBy !== byFrame
  const frame = form.chargeBy !== byMinute
  const save = async () => {
    const body = {
      rateName: form.rateName,
      chargeBy: form.chargeBy,
      ratePerMinute: minute ? Number(form.ratePerMinute) : 0,
      ratePerFrame: frame ? Number(form.ratePerFrame) : 0,
      minimumType: form.minimumType,
      minimumMinutes: form.minimumType === 1 ? Number(form.minimum) : 0,
      minimumAmount: form.minimumType === 2 ? Number(form.minimum) : 0,
    }
    await api(id ? `/config/rates/${id}` : "/config/rates", id ? "PUT" : "POST", body)
    await onSaved()
  }
  return (
    <Confirm title={id ? "Edit rate" : "Add rate"} action="Save" success="Rate saved" onClose={onClose} onConfirm={save}
      extra={id ? { label: "Delete", onClick: async () => { await api(`/config/rates/${id}`, "DELETE"); await onSaved() } } : undefined}>
      <div className="space-y-2">
        <Label htmlFor="rateName">Name</Label>
        <Input id="rateName" required maxLength={50} placeholder="Standard" value={form.rateName} onChange={(e) => setForm({ ...form, rateName: e.target.value })} />
      </div>
      <div className="space-y-2">
        <Label htmlFor="chargeBy">Charge by</Label>
        <select id="chargeBy" className={selectClass} value={form.chargeBy} onChange={(e) => setForm({ ...form, chargeBy: Number(e.target.value) })}>
          <option value={byMinute}>The minute</option>
          <option value={byFrame}>The frame (per game)</option>
          <option value={customerChooses}>Either: the customer chooses</option>
        </select>
      </div>
      {frame && (
        <div className="space-y-2">
          <Label htmlFor="ratePerFrame">Price per frame</Label>
          <Input id="ratePerFrame" required type="number" min="0" step="0.01" value={form.ratePerFrame} onChange={(e) => setForm({ ...form, ratePerFrame: e.target.value })} />
        </div>
      )}
      {minute && <div className="space-y-2">
        <Label htmlFor="ratePerMinute">Price per minute</Label>
        <Input id="ratePerMinute" required type="number" min="0" step="0.0001" value={form.ratePerMinute} onChange={(e) => setForm({ ...form, ratePerMinute: e.target.value })} />
        {Number(form.ratePerMinute) > 0 && <p className="text-xs text-muted-foreground">{(Number(form.ratePerMinute) * 60).toFixed(2)} per hour</p>}
      </div>}
      {minute && <div className="grid grid-cols-2 gap-3">
        <div className="space-y-2">
          <Label htmlFor="minimumType">Minimum charge by</Label>
          <select id="minimumType" className={selectClass} value={form.minimumType} onChange={(e) => setForm({ ...form, minimumType: Number(e.target.value), minimum: "0" })}>
            <option value={1}>Time</option>
            <option value={2}>Amount</option>
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="minimum">{form.minimumType === 1 ? "Minimum minutes" : "Minimum amount"}</Label>
          <Input id="minimum" required type="number" min="0" step={form.minimumType === 1 ? "1" : "0.01"} value={form.minimum} onChange={(e) => setForm({ ...form, minimum: e.target.value })} />
        </div>
      </div>}
    </Confirm>
  )
}

function TableDialog({ table, rates, onClose, onSaved }: { table: Partial<ClubTable>; rates: Rate[]; onClose: () => void; onSaved: () => Promise<void> }) {
  const [form, setForm] = React.useState({
    tableNumber: table.tableNumber ?? "",
    tableName: table.tableName ?? "",
    tableRateId: table.tableRateId ?? rates[0].tableRateId,
    status: table.status ?? 1,
  })
  const id = table.tableId
  return (
    <Confirm title={id ? `Edit ${table.label}` : "Add table"} action="Save" success="Table saved" onClose={onClose}
      onConfirm={async () => { await api(id ? `/config/tables/${id}` : "/config/tables", id ? "PUT" : "POST", form); await onSaved() }}
      extra={id ? { label: "Delete", onClick: async () => { await api(`/config/tables/${id}`, "DELETE"); await onSaved() } } : undefined}>
      <div className="grid grid-cols-2 gap-3">
        <div className="space-y-2">
          <Label htmlFor="tableNumber">Number</Label>
          <Input id="tableNumber" required maxLength={10} value={form.tableNumber} onChange={(e) => setForm({ ...form, tableNumber: e.target.value })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="tableName">Name (optional)</Label>
          <Input id="tableName" maxLength={50} placeholder="VIP table" value={form.tableName} onChange={(e) => setForm({ ...form, tableName: e.target.value })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="tableRate">Rate</Label>
          <select id="tableRate" className={selectClass} value={form.tableRateId} onChange={(e) => setForm({ ...form, tableRateId: Number(e.target.value) })}>
            {rates.map((r) => (
              <option key={r.tableRateId} value={r.tableRateId}>{r.rateName}</option>
            ))}
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="tableStatus">Status</Label>
          <select id="tableStatus" className={selectClass} value={form.status} onChange={(e) => setForm({ ...form, status: Number(e.target.value) })}>
            {Object.entries(statuses).map(([value, label]) => (
              <option key={value} value={value}>{label}</option>
            ))}
          </select>
        </div>
      </div>
    </Confirm>
  )
}

function QrDialog({ tables, onClose, onSaved }: { tables: ClubTable[]; onClose: () => void; onSaved: () => Promise<void> }) {
  const { club } = useStaff()
  const [images, setImages] = React.useState<string[]>([])
  const [printing, setPrinting] = React.useState(false)
  const base = club.publicUrl || window.location.origin
  const urls = tables.map((t) => `${base}/t/${t.qrCode}`)
  const key = urls.join()
  React.useEffect(() => {
    void Promise.all(key.split(",").map((u) => QRCode.toDataURL(u, { width: 600, margin: 2 }))).then(setImages)
  }, [key])
  const single = tables.length === 1 ? tables[0] : null
  const cards = tables.map((t, i) => (
    <div key={t.tableId} className="break-inside-avoid rounded-lg border p-4 text-center">
      <p className="text-sm">{club.name}</p>
      <p className="text-2xl font-bold">{t.label}</p>
      {/* eslint-disable-next-line @next/next/no-img-element */}
      {images[i] && <img src={images[i]} alt={`QR code for ${t.label}`} className="mx-auto w-full max-w-60" />}
      <p className="text-sm">Scan with your phone to play</p>
    </div>
  ))
  return (
    <Confirm title={single ? `QR code for ${single.label}` : "QR codes"} action="Print" onClose={onClose} disabled={images.length === 0}
      onConfirm={async () => { setPrinting(true); await new Promise((r) => window.addEventListener("afterprint", r, { once: true })) }}
      extra={single ? { label: "Replace code", onClick: async () => { await post(`/config/tables/${single.tableId}/new-qr`); await onSaved() } } : undefined}
      description={
        <div className="space-y-2">
          {!club.publicUrl && <p className="rounded-md bg-wait/15 p-2 text-wait">Set the public web address in Club settings before you print. Until then the code opens {base}, which customers&apos; phones may not reach.</p>}
          {single && <p className="break-all">{urls[0]}</p>}
          {single && <p>Replacing the code makes printed copies stop working.</p>}
        </div>
      }>
      <div className={`grid max-h-[50svh] gap-3 overflow-y-auto ${single ? "" : "grid-cols-2"}`}>{cards}</div>
      {printing && (
        <PrintArea onDone={() => setPrinting(false)}>
          <div className="grid grid-cols-2 gap-4">{cards}</div>
        </PrintArea>
      )}
    </Confirm>
  )
}
