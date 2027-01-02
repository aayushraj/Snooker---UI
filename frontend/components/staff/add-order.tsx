"use client"

import * as React from "react"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { type Cart, chosen, MenuPicker } from "@/components/menu-picker"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { selectClass } from "@/components/table-management"
import { useAction } from "@/hooks/use-action"
import { api, type MenuCategory, post } from "@/lib/api"
import { money } from "@/lib/format"
import { newKey } from "@/lib/utils"

/** An order told to the staff, for a game or for someone at the counter. */
export function AddOrder({ sessionId, onClose }: { sessionId?: number; onClose: () => void }) {
  const { board, reloadBoard } = useStaff()
  const { run } = useAction()
  const [menu, setMenu] = React.useState<MenuCategory[] | null>(null)
  const [cart, setCart] = React.useState<Cart>({})
  const [session, setSession] = React.useState(sessionId ?? 0)
  const [name, setName] = React.useState("")
  const [note, setNote] = React.useState("")
  const key = React.useRef(newKey())
  React.useEffect(() => {
    void run(async () => setMenu(await api("/menu")))
  }, [run])

  const games = (board?.tables ?? []).filter((t) => t.session)
  const { lines, total, count } = chosen(menu ?? [], cart)
  const save = async () => {
    await post("/orders", { sessionId: session || null, name: session ? null : name, note, total, key: key.current, items: lines.map((l) => ({ itemId: l.item.itemId, quantity: l.quantity })) })
    await reloadBoard()
  }
  return (
    <Confirm title="Add an order" action={count ? `Add for ${money(total)}` : "Add"} disabled={count === 0} success="Order added" onClose={onClose} onConfirm={save}>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="space-y-2">
          <Label htmlFor="order-for">For</Label>
          <select id="order-for" className={selectClass} value={session} onChange={(e) => setSession(Number(e.target.value))}>
            <option value={0}>Someone who is not playing</option>
            {games.map((t) => (
              <option key={t.tableId} value={t.session!.sessionId}>
                {t.label}{t.session!.guestName ? `, ${t.session!.guestName}` : ""}
              </option>
            ))}
          </select>
        </div>
        {!session && (
          <div className="space-y-2">
            <Label htmlFor="order-name">Customer name</Label>
            <Input id="order-name" required maxLength={100} value={name} onChange={(e) => setName(e.target.value)} />
          </div>
        )}
      </div>
      <div className="max-h-[45svh] overflow-y-auto pr-1">{menu ? <MenuPicker menu={menu} cart={cart} onChange={setCart} /> : <p className="text-muted-foreground">Loading the menu…</p>}</div>
      <div className="space-y-2">
        <Label htmlFor="order-note">Note (optional)</Label>
        <Input id="order-note" maxLength={200} value={note} onChange={(e) => setNote(e.target.value)} />
      </div>
    </Confirm>
  )
}
