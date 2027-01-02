"use client"

import * as React from "react"
import { Minus, Plus } from "lucide-react"
import { Button } from "@/components/ui/button"
import type { MenuCategory } from "@/lib/api"
import { money } from "@/lib/format"

/** How many of each item, by item id. */
export type Cart = Record<number, number>

const max = 50

/** The chosen items that can still be ordered, and what they cost. */
export function chosen(menu: MenuCategory[], cart: Cart) {
  const lines = menu.flatMap((c) => c.items).filter((i) => i.isAvailable && cart[i.itemId] > 0).map((item) => ({ item, quantity: cart[item.itemId] }))
  // In whole paisa, because 0.1 + 0.2 is not 0.3 for a computer.
  const total = lines.reduce((sum, l) => sum + Math.round(l.item.sellingPrice * 100) * l.quantity, 0) / 100
  return { lines, total, count: lines.reduce((n, l) => n + l.quantity, 0) }
}

export function Quantity({ name, value, most, onChange }: { name: string; value: number; most?: number | null; onChange: (value: number) => void }) {
  if (value === 0)
    return (
      <Button type="button" variant="outline" className="h-11 px-5" aria-label={`Add ${name}`} onClick={() => onChange(1)}>
        Add
      </Button>
    )
  return (
    <div role="group" aria-label={name} className="flex items-center gap-1">
      <Button type="button" variant="outline" className="size-11" aria-label={`One less ${name}`} onClick={() => onChange(value - 1)}>
        <Minus className="size-4" />
      </Button>
      <span aria-live="polite" className="w-8 text-center text-lg font-semibold tabular-nums">
        {value}
      </span>
      <Button type="button" variant="outline" className="size-11" aria-label={`One more ${name}`} disabled={value >= Math.min(max, most ?? max)} onClick={() => onChange(value + 1)}>
        <Plus className="size-4" />
      </Button>
    </div>
  )
}

/** The menu by category, for customers and for staff who take an order. */
export function MenuPicker({ menu, cart, onChange }: { menu: MenuCategory[]; cart: Cart; onChange: (cart: Cart) => void }) {
  const [category, setCategory] = React.useState<number | null>(null)
  const shown = menu.some((c) => c.categoryId === category) ? menu.filter((c) => c.categoryId === category) : menu
  if (menu.length === 0) return <p className="text-muted-foreground">There is nothing on the menu yet.</p>
  return (
    <div className="space-y-4">
      {menu.length > 1 && (
        <div role="group" aria-label="Show only" className="flex flex-wrap gap-2">
          {[{ categoryId: null, categoryName: "All" }, ...menu].map((c) => {
            const on = c.categoryId === null ? shown === menu : shown !== menu && c.categoryId === category
            return (
              <button
                key={c.categoryId ?? "all"}
                type="button"
                aria-pressed={on}
                onClick={() => setCategory(c.categoryId)}
                className={`h-11 rounded-full border px-4 text-[15px] ${on ? "border-ring bg-ring/25 font-semibold" : "border-white/20 bg-white/8 hover:bg-white/15"}`}
              >
                {c.categoryName}
              </button>
            )
          })}
        </div>
      )}
      {shown.map((c) => (
        <section key={c.categoryId} aria-label={c.categoryName}>
          <h3 className="font-display text-xl font-semibold">{c.categoryName}</h3>
          <ul className="divide-y">
            {c.items.map((i) => (
              <li key={i.itemId} className="flex items-center justify-between gap-3 py-3">
                <div className={`min-w-0 ${i.isAvailable ? "" : "text-muted-foreground"}`}>
                  <p className="break-words font-medium">{i.itemName}</p>
                  {i.description && <p className="break-words text-sm text-muted-foreground">{i.description}</p>}
                  <p className="tabular-nums">{money(i.sellingPrice)}{i.isAvailable && i.inStock != null && <span className="text-sm text-muted-foreground"> · {i.inStock} left</span>}</p>
                </div>
                {i.isAvailable ? (
                  <Quantity name={i.itemName} value={cart[i.itemId] ?? 0} most={i.inStock} onChange={(n) => onChange({ ...cart, [i.itemId]: n })} />
                ) : (
                  <span className="shrink-0 text-sm text-muted-foreground">Sold out</span>
                )}
              </li>
            ))}
          </ul>
        </section>
      ))}
    </div>
  )
}
