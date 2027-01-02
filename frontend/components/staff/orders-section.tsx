"use client"

import * as React from "react"
import { Plus } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { AddOrder } from "@/components/staff/add-order"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { useAction } from "@/hooks/use-action"
import { api, type BoardOrder, type MenuCategory, post } from "@/lib/api"
import { clockTime, money } from "@/lib/format"

const groups = [
  { title: "New", color: "text-wait", empty: "No new orders.", has: (o: BoardOrder) => o.status === 1 },
  { title: "Preparing", color: "text-foreground", empty: "Nothing is being prepared.", has: (o: BoardOrder) => o.status === 2 },
  { title: "Ready", color: "text-free", empty: "Nothing is waiting to be served.", has: (o: BoardOrder) => o.status === 3 },
  { title: "To be paid", color: "text-stop", empty: "Nobody has to pay for food alone.", has: (o: BoardOrder) => o.status === 4 && !o.sessionId },
]

export function OrdersSection() {
  const { board, can } = useStaff()
  const [soldOut, setSoldOut] = React.useState(false)
  const [adding, setAdding] = React.useState(false)
  const [cancelling, setCancelling] = React.useState<BoardOrder | null>(null)
  if (!can("SESSION.VIEW")) return <p className="text-muted-foreground">To see orders, your role also needs permission to see the tables.</p>
  if (!board) return <p className="text-muted-foreground">Loading orders…</p>
  return (
    <>
      <PageHeader title="Orders" description="Food, drinks and goods. What players order goes on the bill of their game.">
        <div className="flex gap-2">
          <Button variant="outline" className="h-11" onClick={() => setSoldOut(true)}>
            Sold out…
          </Button>
          <Button className="h-11" onClick={() => setAdding(true)}>
            <Plus className="size-4" /> Add an order
          </Button>
        </div>
      </PageHeader>
      <div className="grid items-start gap-6 md:grid-cols-2 xl:grid-cols-4">
        {groups.map((g) => {
          const orders = board.orders.filter(g.has)
          return (
            <section key={g.title} aria-label={g.title} className="space-y-3">
              <h2 className={`font-display text-xl font-semibold ${g.color}`}>
                {g.title} <span className="tabular-nums">{orders.length}</span>
              </h2>
              {orders.length === 0 && <p className="text-[15px] text-muted-foreground">{g.empty}</p>}
              {orders.map((o) => (
                <OrderCard key={o.orderId} order={o} onCancel={() => setCancelling(o)} />
              ))}
            </section>
          )
        })}
      </div>
      {soldOut && <SoldOut onClose={() => setSoldOut(false)} />}
      {adding && <AddOrder onClose={() => setAdding(false)} />}
      {cancelling && <CancelOrder order={cancelling} onClose={() => setCancelling(null)} />}
    </>
  )
}

function OrderCard({ order: o, onCancel }: { order: BoardOrder; onCancel: () => void }) {
  const { reloadBoard, openInvoice, can } = useStaff()
  const { busy, run } = useAction()
  const moveTo = (status: number) => () =>
    void run(async () => {
      try {
        await post(`/orders/${o.orderId}/status`, { status })
      } finally {
        await reloadBoard() // also after a refusal: somebody else was faster
      }
    })
  const bill = () =>
    void run(async () => {
      const { invoiceId } = await post<{ invoiceId: number }>(`/orders/${o.orderId}/bill`)
      await reloadBoard()
      if (can("BILLING.VIEW")) openInvoice(invoiceId)
    })
  const next = { 1: ["Accept", 2], 2: ["Ready", 3], 3: ["Served", 4] }[o.status] as [string, number] | undefined
  return (
    <article aria-label={o.orderNumber} className="glass space-y-3 rounded-2xl p-4">
      <div>
        <p className="break-words text-lg font-semibold">
          {o.sessionId ? o.tableLabel : o.guestName || "Walk-in customer"}
          {o.sessionId && o.guestName && <span className="font-normal text-muted-foreground"> · {o.guestName}</span>}
        </p>
        <p className="text-sm text-muted-foreground">
          {!o.sessionId && !o.billed && (o.tableLabel ? `Not playing, near ${o.tableLabel}. ` : "At the counter. ")}
          {clockTime(o.createdDate)}, {o.orderNumber}
          {o.billed && ". Already on the bill"}
        </p>
      </div>
      <ul className="space-y-1">
        {o.lines.map((l, i) => (
          <li key={i} className="flex gap-2">
            <b className="tabular-nums">{l.quantity} ×</b> <span className="min-w-0 break-words">{l.itemName}</span>
          </li>
        ))}
      </ul>
      {o.notes && <p className="break-words rounded-lg bg-wait/15 px-3 py-2 text-wait">{o.notes}</p>}
      <p className="font-semibold tabular-nums">{money(o.total)}</p>
      <div className="flex flex-wrap gap-2">
        {next && (
          <Button className="h-11 flex-1" disabled={busy} onClick={moveTo(next[1])}>
            {next[0]}
          </Button>
        )}
        {o.status === 2 && (
          <Button variant="outline" className="h-11 flex-1" disabled={busy} onClick={moveTo(4)}>
            Served
          </Button>
        )}
        {!o.sessionId && !o.billed && o.status > 1 && (
          <Button variant={o.status === 4 ? "default" : "outline"} className="h-11 flex-1" disabled={busy} onClick={bill}>
            Make bill
          </Button>
        )}
        {!o.billed && (
          <Button variant="ghost" className="h-11 px-3" disabled={busy} onClick={onCancel}>
            Cancel
          </Button>
        )}
      </div>
    </article>
  )
}

function CancelOrder({ order, onClose }: { order: BoardOrder; onClose: () => void }) {
  const { reloadBoard } = useStaff()
  const [reason, setReason] = React.useState("")
  return (
    <Confirm title={`Cancel ${order.orderNumber}?`} description="The customer sees your reason on their phone. Nothing is charged for this order." action="Cancel order" destructive disabled={!reason.trim()} success="Order cancelled" onClose={onClose}
      onConfirm={async () => { await post(`/orders/${order.orderId}/cancel`, { reason }); await reloadBoard() }}>
      <div className="space-y-2">
        <Label htmlFor="cancel-reason">Reason</Label>
        <Input id="cancel-reason" required autoFocus maxLength={300} placeholder="Sold out" value={reason} onChange={(e) => setReason(e.target.value)} />
      </div>
    </Confirm>
  )
}

/** What customers cannot order right now. Each tick is saved at once. */
function SoldOut({ onClose }: { onClose: () => void }) {
  const { busy, run } = useAction()
  const [menu, setMenu] = React.useState<MenuCategory[] | null>(null)
  const load = React.useCallback(async () => setMenu(await api("/menu")), [])
  React.useEffect(() => {
    void run(load)
  }, [load, run])
  return (
    <Confirm title="What is sold out?" description="Customers cannot order what you tick. Take the tick away when it is back." action="Done" onClose={onClose} onConfirm={async () => {}}>
      <ul className="max-h-[50svh] divide-y overflow-y-auto">
        {menu?.length === 0 && <li>There is nothing on the menu yet.</li>}
        {menu?.flatMap((c) => c.items).map((i) => (
          <li key={i.itemId}>
            <label className="flex min-h-12 cursor-pointer items-center gap-3">
              <input type="checkbox" className="size-5 accent-[#74c5ff]" checked={!i.isAvailable} disabled={busy || (i.inStock != null && i.inStock <= 0)}
                onChange={() => void run(async () => { await post(`/menu/items/${i.itemId}/available`, { isAvailable: !i.isAvailable }); await load() })} />
              <span className="min-w-0 break-words">{i.itemName}{i.inStock != null && <span className="text-sm text-muted-foreground"> · {i.inStock} in stock</span>}</span>
            </label>
          </li>
        ))}
      </ul>
    </Confirm>
  )
}
