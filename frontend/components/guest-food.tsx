"use client"

import * as React from "react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Sheet, SheetContent, SheetDescription, SheetTitle } from "@/components/ui/sheet"
import { type Cart, chosen, MenuPicker, Quantity } from "@/components/menu-picker"
import { useAction } from "@/hooks/use-action"
import { api, type GuestOrder, type MenuCategory, post } from "@/lib/api"
import { clockTime, money } from "@/lib/format"
import { newKey } from "@/lib/utils"

const states: Record<number, { text: string; color: string }> = {
  1: { text: "Waiting for the staff", color: "text-wait" },
  2: { text: "Being prepared", color: "text-foreground" },
  3: { text: "Ready", color: "text-free" },
  4: { text: "Served", color: "text-free" },
  5: { text: "Cancelled", color: "text-stop" },
}

/** The customer's own orders. */
export function GuestOrders({ orders, playing, busy, onCancel }: { orders: GuestOrder[]; playing: boolean; busy: boolean; onCancel: (orderId: number) => void }) {
  const unpaid = orders.some((o) => o.status !== 5 && !o.paid)
  return (
    <section aria-label="Your orders">
      <h2 className="font-display text-xl font-semibold">Your orders</h2>
      <ul className="divide-y">
        {orders.map((o) => (
          <li key={o.orderId} className="py-3">
            <div className="flex justify-between gap-3">
              <span role="status" className={`font-semibold ${states[o.status].color}`}>{states[o.status].text}</span>
              <span className="tabular-nums">{money(o.total)}</span>
            </div>
            <p className="break-words text-[15px] text-muted-foreground">
              {o.lines.map((l) => `${l.quantity} × ${l.itemName}`).join(", ")}. {clockTime(o.createdDate)}, {o.orderNumber}
              {o.paid && ". Paid"}
            </p>
            {o.status === 5 && o.cancelReason && <p className="break-words text-[15px]">{o.cancelReason}</p>}
            {o.status === 1 && (
              <Button variant="link" className="h-11 px-0" disabled={busy} onClick={() => onCancel(o.orderId)}>
                Cancel this order
              </Button>
            )}
          </li>
        ))}
      </ul>
      {!playing && unpaid && <p className="text-[15px] text-muted-foreground">Please pay at the counter.</p>}
    </section>
  )
}

/** The menu on the customer's phone: choose, check, send. */
export function GuestMenu({ path, version, needsName, name, onName, onClose, onSent }: {
  path: string
  /** Changes when the menu may have changed. */
  version: string
  /** Somebody who is not playing has to say who the order is for. */
  needsName: boolean
  name: string
  onName: (name: string) => void
  onClose: () => void
  onSent: () => Promise<void>
}) {
  const { busy, run } = useAction()
  const { run: runLoad } = useAction()
  const [menu, setMenu] = React.useState<MenuCategory[] | null>(null)
  const [cart, setCart] = React.useState<Cart>({})
  const [checking, setChecking] = React.useState(false)
  const [note, setNote] = React.useState("")
  // The same key until the order arrives, so trying again after a lost connection does not order twice.
  const key = React.useRef(newKey())
  const load = React.useCallback(async () => setMenu(await api<MenuCategory[]>(`${path}/menu`)), [path])
  React.useEffect(() => {
    void runLoad(load)
  }, [load, runLoad, version])

  const { lines, total, count } = chosen(menu ?? [], cart)
  const review = checking && count > 0
  const send = () =>
    run(async () => {
      try {
        await post(`${path}/orders`, { key: key.current, total, note, name: needsName ? name : null, items: lines.map((l) => ({ itemId: l.item.itemId, quantity: l.quantity })) })
      } catch (e) {
        await load().catch(() => {}) // a price or an item may have changed
        throw e
      }
      await onSent()
      onClose()
    }, "Order sent")
  const change = (next: Cart) => {
    key.current = newKey()
    setCart(next)
  }

  return (
    <Sheet open onOpenChange={(open) => !open && !busy && onClose()}>
      <SheetContent side="bottom" className="mx-auto flex h-[94svh] max-w-md flex-col gap-0 rounded-t-3xl border-white/20 bg-popover p-0">
        <form
          className="flex min-h-0 flex-1 flex-col"
          onSubmit={(e) => {
            e.preventDefault()
            if (review) void send()
            else setChecking(true)
          }}
        >
          <div className="px-5 pb-3 pt-5">
            <SheetTitle className="font-display text-3xl font-semibold">{review ? "Check your order" : "Food and drinks"}</SheetTitle>
            <SheetDescription className="text-[15px]">{review ? "The staff will accept it before they start." : needsName ? "You pay at the counter." : "It is added to the bill of your game."}</SheetDescription>
          </div>
          <div className="min-h-0 flex-1 overflow-y-auto px-5 pb-4">
            {!menu ? (
              <p className="text-muted-foreground">Loading the menu…</p>
            ) : review ? (
              <div className="space-y-4">
                <ul className="divide-y">
                  {lines.map(({ item, quantity }) => (
                    <li key={item.itemId} className="flex items-center justify-between gap-3 py-3">
                      <div className="min-w-0">
                        <p className="break-words font-medium">{item.itemName}</p>
                        <p className="tabular-nums text-muted-foreground">{money(item.sellingPrice * quantity)}</p>
                      </div>
                      <Quantity name={item.itemName} value={quantity} onChange={(n) => change({ ...cart, [item.itemId]: n })} />
                    </li>
                  ))}
                </ul>
                {needsName && (
                  <div className="space-y-2">
                    <Label htmlFor="order-name">Your name, so the staff can find you</Label>
                    <Input id="order-name" required className="h-12 bg-background/60 text-base md:text-base" maxLength={100} autoComplete="name" value={name} onChange={(e) => onName(e.target.value)} />
                  </div>
                )}
                <div className="space-y-2">
                  <Label htmlFor="order-note">Note for the kitchen (optional)</Label>
                  <Input id="order-note" className="h-12 bg-background/60 text-base md:text-base" maxLength={200} placeholder="No sugar in the tea" value={note} onChange={(e) => setNote(e.target.value)} />
                </div>
              </div>
            ) : (
              <MenuPicker menu={menu} cart={cart} onChange={change} />
            )}
          </div>
          <div className="space-y-2 border-t px-5 pb-5 pt-4">
            <Button type="submit" className="h-[54px] w-full justify-between rounded-2xl px-5 text-lg font-semibold" disabled={busy || count === 0}>
              <span>{review ? "Send order" : count === 0 ? "Choose something" : `Check order (${count})`}</span>
              {count > 0 && <span className="tabular-nums">{money(total)}</span>}
            </Button>
            {review && (
              <Button type="button" variant="ghost" className="h-11 w-full text-base" disabled={busy} onClick={() => setChecking(false)}>
                Add something else
              </Button>
            )}
          </div>
        </form>
      </SheetContent>
    </Sheet>
  )
}
