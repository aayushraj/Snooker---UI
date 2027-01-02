"use client"

import * as React from "react"
import { PackagePlus, Plus, X } from "lucide-react"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { selectClass } from "@/components/table-management"
import { useAction } from "@/hooks/use-action"
import { api, post, type StockItem, type StockOverview } from "@/lib/api"
import { dateTime, money, shortDay } from "@/lib/format"

const kinds: Record<number, string> = { 1: "Food and drinks", 2: "Goods for sale", 3: "The club's own things" }

export function StockSection() {
  const { version, can } = useStaff()
  const { run } = useAction()
  const [stock, setStock] = React.useState<StockOverview | null>(null)
  const [receiving, setReceiving] = React.useState(false)
  const [open, setOpen] = React.useState<{ action: "count" | "loss" | "history"; item: StockItem } | null>(null)
  const load = React.useCallback(async () => setStock(await api("/stock")), [])
  React.useEffect(() => {
    void run(load)
  }, [load, run, version])
  if (!stock) return <p className="text-muted-foreground">Loading the stock…</p>
  return (
    <>
      <PageHeader title="Stock" description="Selling takes items off by itself. Enter here what arrives, what is lost and what you count.">
        <Button className="h-11" disabled={stock.items.length === 0} onClick={() => setReceiving(true)}>
          <PackagePlus className="size-4" /> Goods arrived
        </Button>
      </PageHeader>
      {stock.items.length === 0 && (
        <p className="rounded-2xl border border-dashed p-8 text-center text-muted-foreground">
          Nothing is counted yet. {can("MENU.MANAGE") ? "Under Setup, Menu & goods, tick “Count the stock” for an item, such as a bottle of water or a cue." : "Ask the owner which items to count."}
        </p>
      )}
      <div className="grid items-start gap-6 lg:grid-cols-2">
        {[1, 2, 3].filter((k) => stock.items.some((i) => i.itemType === k)).map((k) => (
          <section key={k} aria-label={kinds[k]} className="glass rounded-2xl p-5">
            <h2 className="font-display text-xl font-semibold">{kinds[k]}</h2>
            <ul className="divide-y">
              {stock.items.filter((i) => i.itemType === k).map((i) => (
                <li key={i.itemId} aria-label={i.itemName} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 py-3">
                  <div className="min-w-0 flex-1 basis-40">
                    <p className="break-words font-medium">{i.itemName}</p>
                    <p className="text-sm text-muted-foreground">
                      <b className={`text-base tabular-nums ${i.isLow ? "text-wait" : "text-foreground"}`}>{i.inStock}</b> in stock
                      {i.lastCost !== null && `, last bought for ${money(i.lastCost)}`} {i.isLow && k !== 3 && <Badge className="bg-wait/15 text-wait hover:bg-wait/15">{i.inStock <= 0 ? "Sold out" : "Running low"}</Badge>}
                    </p>
                  </div>
                  <div className="flex gap-2">
                    <Button variant="outline" className="h-11" aria-label={`Count ${i.itemName}`} onClick={() => setOpen({ action: "count", item: i })}>Count</Button>
                    <Button variant="outline" className="h-11" aria-label={`Lost or broken ${i.itemName}`} disabled={i.inStock <= 0} onClick={() => setOpen({ action: "loss", item: i })}>Lost</Button>
                    <Button variant="ghost" className="h-11 px-3" aria-label={`History of ${i.itemName}`} onClick={() => setOpen({ action: "history", item: i })}>History</Button>
                  </div>
                </li>
              ))}
            </ul>
          </section>
        ))}
        {stock.purchases.length > 0 && (
          <section aria-label="Bought" className="glass rounded-2xl p-5">
            <h2 className="font-display text-xl font-semibold">What the club bought</h2>
            <ul className="divide-y">
              {stock.purchases.map((p) => (
                <li key={p.purchaseOrderId} className="py-3">
                  <p className="flex justify-between gap-3 font-medium"><span className="min-w-0 break-words">{p.supplierName}</span> <span className="shrink-0 tabular-nums">{money(p.totalAmount)}</span></p>
                  <p className="break-words text-sm text-muted-foreground">{shortDay(p.orderDate)}, {p.purchaseOrderNumber}: {p.lines.map((l) => `${l.quantity} × ${l.itemName}`).join(", ")}{p.notes && `. ${p.notes}`}</p>
                </li>
              ))}
            </ul>
          </section>
        )}
      </div>
      {receiving && <Receive stock={stock} onClose={() => setReceiving(false)} onSaved={load} />}
      {open?.action === "count" && <Count item={open.item} onClose={() => setOpen(null)} onSaved={load} />}
      {open?.action === "loss" && <Loss item={open.item} onClose={() => setOpen(null)} onSaved={load} />}
      {open?.action === "history" && <History item={open.item} onClose={() => setOpen(null)} />}
    </>
  )
}

interface SavedProps {
  onClose: () => void
  onSaved: () => Promise<void>
}

const blank = { itemId: 0, quantity: "", unitCost: "" }

function Receive({ stock, onClose, onSaved }: SavedProps & { stock: StockOverview }) {
  const [supplier, setSupplier] = React.useState("")
  const [notes, setNotes] = React.useState("")
  const [lines, setLines] = React.useState([{ ...blank, key: 0 }])
  const next = React.useRef(1)
  const change = (key: number, part: Partial<typeof blank>) => setLines(lines.map((l) => (l.key === key ? { ...l, ...part } : l)))
  const total = lines.reduce((sum, l) => sum + Number(l.quantity) * Math.round(Number(l.unitCost) * 100), 0) / 100
  const save = async () => {
    await post("/stock/purchases", { supplier, notes, lines: lines.map((l) => ({ itemId: l.itemId, quantity: Number(l.quantity), unitCost: Number(l.unitCost) })) })
    await onSaved()
  }
  return (
    <Confirm title="Goods arrived" description={`They are added to the stock. Total ${money(total)}.`} action="Add to stock" success="Added to the stock" disabled={lines.some((l) => !l.itemId)} onClose={onClose} onConfirm={save}>
      <div className="space-y-2">
        <Label htmlFor="supplier">Supplier</Label>
        <Input id="supplier" required autoFocus maxLength={100} list="suppliers" autoComplete="off" value={supplier} onChange={(e) => setSupplier(e.target.value)} />
        <datalist id="suppliers">{stock.suppliers.map((s) => <option key={s} value={s} />)}</datalist>
      </div>
      <ul className="-mx-1 max-h-[40svh] space-y-4 overflow-y-auto px-1 pb-1">
        {lines.map((l, i) => (
          <li key={l.key} className="grid grid-cols-[1fr_1fr_auto] items-end gap-2">
            <div className="col-span-3 space-y-1">
              <Label htmlFor={`item-${l.key}`}>Item {lines.length > 1 && i + 1}</Label>
              <select id={`item-${l.key}`} className={selectClass} value={l.itemId} onChange={(e) => change(l.key, { itemId: Number(e.target.value) })}>
                <option value={0}>Choose…</option>
                {stock.items.map((s) => <option key={s.itemId} value={s.itemId}>{s.itemName}</option>)}
              </select>
            </div>
            <div className="space-y-1">
              <Label htmlFor={`quantity-${l.key}`}>How many</Label>
              <Input id={`quantity-${l.key}`} required type="number" min="1" step="1" value={l.quantity} onChange={(e) => change(l.key, { quantity: e.target.value })} />
            </div>
            <div className="space-y-1">
              <Label htmlFor={`cost-${l.key}`}>Price for one</Label>
              <Input id={`cost-${l.key}`} required type="number" min="0" step="0.01" value={l.unitCost} onChange={(e) => change(l.key, { unitCost: e.target.value })} />
            </div>
            <Button type="button" variant="ghost" className="size-9 p-0" aria-label={`Remove line ${i + 1}`} disabled={lines.length === 1} onClick={() => setLines(lines.filter((x) => x.key !== l.key))}>
              <X className="size-4" />
            </Button>
          </li>
        ))}
      </ul>
      <Button type="button" variant="outline" className="h-11" onClick={() => setLines([...lines, { ...blank, key: next.current++ }])}>
        <Plus className="size-4" /> Another item
      </Button>
      <div className="space-y-2">
        <Label htmlFor="purchase-notes">Note (optional)</Label>
        <Input id="purchase-notes" maxLength={500} placeholder="Their bill number" value={notes} onChange={(e) => setNotes(e.target.value)} />
      </div>
    </Confirm>
  )
}

function Count({ item, onClose, onSaved }: SavedProps & { item: StockItem }) {
  const [counted, setCounted] = React.useState("")
  const [notes, setNotes] = React.useState("")
  return (
    <Confirm title={`Count ${item.itemName}`} description={`There should be ${item.inStock}. Enter what is really there.`} action="Save" success="Stock corrected" onClose={onClose}
      onConfirm={async () => { await post(`/stock/${item.itemId}/count`, { counted: Number(counted), notes }); await onSaved() }}>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="space-y-2">
          <Label htmlFor="counted">Counted</Label>
          <Input id="counted" required autoFocus type="number" min="0" step="1" value={counted} onChange={(e) => setCounted(e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="count-notes">Note (optional)</Label>
          <Input id="count-notes" maxLength={300} value={notes} onChange={(e) => setNotes(e.target.value)} />
        </div>
      </div>
    </Confirm>
  )
}

function Loss({ item, onClose, onSaved }: SavedProps & { item: StockItem }) {
  const [quantity, setQuantity] = React.useState("1")
  const [reason, setReason] = React.useState("")
  return (
    <Confirm title={`${item.itemName}: lost or broken`} action="Take off the stock" destructive success="Taken off the stock" onClose={onClose}
      onConfirm={async () => { await post(`/stock/${item.itemId}/loss`, { quantity: Number(quantity), reason }); await onSaved() }}>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="space-y-2">
          <Label htmlFor="lost">How many</Label>
          <Input id="lost" required type="number" min="1" max={item.inStock} step="1" value={quantity} onChange={(e) => setQuantity(e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="loss-reason">Reason</Label>
          <Input id="loss-reason" required autoFocus maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} />
        </div>
      </div>
    </Confirm>
  )
}

const moves: Record<number, string> = { 1: "Bought", 2: "Sold", 3: "Counted", 4: "Lost or broken", 5: "Order cancelled" }

function History({ item, onClose }: { item: StockItem; onClose: () => void }) {
  const { run } = useAction()
  const [list, setList] = React.useState<{ transactionType: number; quantity: number; notes: string | null; reference: string | null; userName: string; createdDate: string }[] | null>(null)
  React.useEffect(() => {
    void run(async () => setList(await api(`/stock/${item.itemId}/history`)))
  }, [run, item.itemId])
  return (
    <Confirm title={`History of ${item.itemName}`} description="The newest first, at most 100." action="Done" onClose={onClose} onConfirm={async () => {}}>
      {list?.length === 0 && <p>Nothing yet.</p>}
      <ul className="max-h-[50svh] divide-y overflow-y-auto">
        {list?.map((m, i) => (
          <li key={i} className="flex justify-between gap-3 py-2">
            <div className="min-w-0">
              <p>{moves[m.transactionType]}{m.reference && `, ${m.reference}`}</p>
              <p className="break-words text-sm text-muted-foreground">{dateTime(m.createdDate)}, {m.userName}{m.notes && `: ${m.notes}`}</p>
            </div>
            <b className="tabular-nums">{m.quantity > 0 ? `+${m.quantity}` : m.quantity}</b>
          </li>
        ))}
      </ul>
    </Confirm>
  )
}
