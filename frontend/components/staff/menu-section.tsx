"use client"

import * as React from "react"
import { Plus } from "lucide-react"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { selectClass } from "@/components/table-management"
import { useAction } from "@/hooks/use-action"
import { api, type MenuCategory, type MenuItem } from "@/lib/api"
import { money } from "@/lib/format"

const base = "/config/menu"
const kinds: Record<number, string> = { 1: "Food and drinks", 2: "Goods for sale, such as cues and shirts", 3: "The club's own things, such as chairs (never sold)" }

export function MenuSection() {
  const { version } = useStaff()
  const { busy, run } = useAction()
  const [menu, setMenu] = React.useState<MenuCategory[] | null>(null)
  const [category, setCategory] = React.useState<Partial<MenuCategory> | null>(null)
  const [item, setItem] = React.useState<Partial<MenuItem> | null>(null)
  const load = React.useCallback(async () => setMenu(await api(base)), [])
  React.useEffect(() => {
    void run(load)
  }, [load, run, version])

  if (!menu) return <p className="text-muted-foreground">Loading the menu…</p>
  const toggle = (i: MenuItem) => run(async () => { await api(`${base}/items/${i.itemId}`, "PUT", { ...i, isAvailable: !i.isAvailable }); await load() })
  return (
    <>
      <PageHeader title="Menu & goods" description="Customers order food and drinks on their phone. Goods are sold at the counter.">
        <Button className="h-11" onClick={() => setCategory({})}>
          <Plus className="size-4" /> Add category
        </Button>
      </PageHeader>
      {menu.length === 0 && <p className="rounded-2xl border border-dashed p-8 text-center text-muted-foreground">Start with a category, such as Hot drinks. Customers see the menu as soon as it has one item.</p>}
      <div className="grid items-start gap-6 lg:grid-cols-2">
        {menu.map((c) => (
          <Card key={c.categoryId} role="region" aria-label={c.categoryName}>
            <CardHeader className="flex flex-row items-center justify-between gap-2 space-y-0">
              <CardTitle className="min-w-0 break-words">
                {c.categoryName}
                {c.itemType !== 1 && <span className="mt-1 block text-sm font-normal text-muted-foreground">{c.itemType === 2 ? "Goods for sale" : "Not for sale"}</span>}
              </CardTitle>
              <div className="flex shrink-0 gap-2">
                <Button size="sm" variant="outline" aria-label={`Edit ${c.categoryName}`} onClick={() => setCategory(c)}>
                  Edit
                </Button>
                <Button size="sm" onClick={() => setItem({ categoryId: c.categoryId, isAvailable: true })}>
                  <Plus className="size-4" /> Add item
                </Button>
              </div>
            </CardHeader>
            <CardContent className="divide-y">
              {c.items.length === 0 && <p className="text-sm text-muted-foreground">No items yet.</p>}
              {c.items.map((i) => (
                <div key={i.itemId} className="flex items-center justify-between gap-3 py-3">
                  <div className="min-w-0">
                    <p className="break-words font-medium">
                      {i.itemName} {c.itemType !== 3 && (!i.isAvailable || (i.inStock != null && i.inStock <= 0)) && <Badge variant="secondary">Sold out</Badge>}
                    </p>
                    {i.description && <p className="break-words text-sm text-muted-foreground">{i.description}</p>}
                    <p className="text-sm tabular-nums text-muted-foreground">{[c.itemType !== 3 && money(i.sellingPrice), i.inStock != null && `${i.inStock} in stock`].filter(Boolean).join(", ")}</p>
                  </div>
                  <div className="flex shrink-0 gap-2">
                    {c.itemType !== 3 && (
                      <Button size="sm" variant="outline" disabled={busy} aria-label={`${i.itemName}: ${i.isAvailable ? "sold out" : "back on sale"}`} onClick={() => void toggle(i)}>
                        {i.isAvailable ? "Sold out" : "Back on sale"}
                      </Button>
                    )}
                    <Button size="sm" variant="outline" aria-label={`Edit ${i.itemName}`} onClick={() => setItem(i)}>
                      Edit
                    </Button>
                  </div>
                </div>
              ))}
            </CardContent>
          </Card>
        ))}
      </div>
      {category && <CategoryDialog category={category} onClose={() => setCategory(null)} onSaved={load} />}
      {item && <ItemDialog item={item} menu={menu} onClose={() => setItem(null)} onSaved={load} />}
    </>
  )
}

interface DialogProps {
  onClose: () => void
  onSaved: () => Promise<void>
}

function CategoryDialog({ category, onClose, onSaved }: DialogProps & { category: Partial<MenuCategory> }) {
  const [categoryName, setName] = React.useState(category.categoryName ?? "")
  const [itemType, setType] = React.useState(1)
  const id = category.categoryId
  const path = `${base}/categories${id ? `/${id}` : ""}`
  return (
    <Confirm title={id ? "Edit category" : "Add category"} action="Save" success="Category saved" onClose={onClose}
      onConfirm={async () => { await api(path, id ? "PUT" : "POST", { categoryName, itemType }); await onSaved() }}
      extra={id ? { label: "Delete", onClick: async () => { await api(path, "DELETE"); await onSaved() } } : undefined}>
      <div className="space-y-2">
        <Label htmlFor="categoryName">Name</Label>
        <Input id="categoryName" required autoFocus maxLength={50} placeholder="Hot drinks" value={categoryName} onChange={(e) => setName(e.target.value)} />
      </div>
      {!id && (
        <div className="space-y-2">
          <Label htmlFor="itemType">For</Label>
          <select id="itemType" className={selectClass} value={itemType} onChange={(e) => setType(Number(e.target.value))}>
            {Object.entries(kinds).map(([kind, label]) => (
              <option key={kind} value={kind}>{label}</option>
            ))}
          </select>
        </div>
      )}
    </Confirm>
  )
}

function ItemDialog({ item, menu, onClose, onSaved }: DialogProps & { item: Partial<MenuItem>; menu: MenuCategory[] }) {
  const [form, setForm] = React.useState({
    itemName: item.itemName ?? "",
    description: item.description ?? "",
    sellingPrice: item.sellingPrice?.toString() ?? "",
    categoryId: item.categoryId!,
    isStockTracked: item.isStockTracked ?? false,
    reorderLevel: item.reorderLevel?.toString() ?? "0",
  })
  const kind = menu.find((c) => c.categoryId === item.categoryId)?.itemType
  const id = item.itemId
  const path = `${base}/items${id ? `/${id}` : ""}`
  return (
    <Confirm title={id ? "Edit item" : "Add item"} action="Save" success="Item saved" onClose={onClose}
      onConfirm={async () => { await api(path, id ? "PUT" : "POST", { ...form, sellingPrice: Number(form.sellingPrice), reorderLevel: Number(form.reorderLevel), isAvailable: item.isAvailable }); await onSaved() }}
      extra={id ? { label: "Delete", onClick: async () => { await api(path, "DELETE"); await onSaved() } } : undefined}>
      <div className="space-y-2">
        <Label htmlFor="itemName">Name</Label>
        <Input id="itemName" required autoFocus maxLength={100} placeholder="Milk tea" value={form.itemName} onChange={(e) => setForm({ ...form, itemName: e.target.value })} />
      </div>
      <div className="space-y-2">
        <Label htmlFor="description">Description (optional)</Label>
        <Input id="description" maxLength={200} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} />
      </div>
      <div className="grid grid-cols-2 gap-3">
        {kind !== 3 && (
          <div className="space-y-2">
            <Label htmlFor="sellingPrice">Price</Label>
            <Input id="sellingPrice" required type="number" min="0" step="0.01" value={form.sellingPrice} onChange={(e) => setForm({ ...form, sellingPrice: e.target.value })} />
          </div>
        )}
        <div className="space-y-2">
          <Label htmlFor="categoryId">Category</Label>
          <select id="categoryId" className={selectClass} value={form.categoryId} onChange={(e) => setForm({ ...form, categoryId: Number(e.target.value) })}>
            {menu.filter((c) => c.itemType === kind).map((c) => (
              <option key={c.categoryId} value={c.categoryId}>{c.categoryName}</option>
            ))}
          </select>
        </div>
      </div>
      {kind !== 3 && (
        <label className="flex min-h-11 cursor-pointer items-center gap-3">
          <input type="checkbox" className="size-5 shrink-0 accent-[#74c5ff]" checked={form.isStockTracked} onChange={(e) => setForm({ ...form, isStockTracked: e.target.checked })} />
          <span>
            Count the stock
            {form.isStockTracked && !item.isStockTracked && <span className="block text-sm text-wait">It is sold out until you enter under Stock how many there are.</span>}
          </span>
        </label>
      )}
      {(form.isStockTracked || kind === 3) && (
        <div className="space-y-2">
          <Label htmlFor="reorderLevel">Warn when this many or fewer are left</Label>
          <Input id="reorderLevel" required type="number" min="0" step="1" value={form.reorderLevel} onChange={(e) => setForm({ ...form, reorderLevel: e.target.value })} />
        </div>
      )}
    </Confirm>
  )
}
