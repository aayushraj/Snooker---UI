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
      <PageHeader title="Food menu" description="A new price is for new orders. Orders already sent keep theirs.">
        <Button className="h-11" onClick={() => setCategory({})}>
          <Plus className="size-4" /> Add category
        </Button>
      </PageHeader>
      {menu.length === 0 && <p className="rounded-2xl border border-dashed p-8 text-center text-muted-foreground">Start with a category, such as Hot drinks. Customers see the menu as soon as it has one item.</p>}
      <div className="grid items-start gap-6 lg:grid-cols-2">
        {menu.map((c) => (
          <Card key={c.categoryId} role="region" aria-label={c.categoryName}>
            <CardHeader className="flex flex-row items-center justify-between gap-2 space-y-0">
              <CardTitle className="min-w-0 break-words">{c.categoryName}</CardTitle>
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
                      {i.itemName} {!i.isAvailable && <Badge variant="secondary">Sold out</Badge>}
                    </p>
                    {i.description && <p className="break-words text-sm text-muted-foreground">{i.description}</p>}
                    <p className="text-sm tabular-nums text-muted-foreground">{money(i.sellingPrice)}</p>
                  </div>
                  <div className="flex shrink-0 gap-2">
                    <Button size="sm" variant="outline" disabled={busy} aria-label={`${i.itemName}: ${i.isAvailable ? "sold out" : "back on sale"}`} onClick={() => void toggle(i)}>
                      {i.isAvailable ? "Sold out" : "Back on sale"}
                    </Button>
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
  const id = category.categoryId
  const path = `${base}/categories${id ? `/${id}` : ""}`
  return (
    <Confirm title={id ? "Edit category" : "Add category"} action="Save" success="Category saved" onClose={onClose}
      onConfirm={async () => { await api(path, id ? "PUT" : "POST", { categoryName }); await onSaved() }}
      extra={id ? { label: "Delete", onClick: async () => { await api(path, "DELETE"); await onSaved() } } : undefined}>
      <div className="space-y-2">
        <Label htmlFor="categoryName">Name</Label>
        <Input id="categoryName" required autoFocus maxLength={50} placeholder="Hot drinks" value={categoryName} onChange={(e) => setName(e.target.value)} />
      </div>
    </Confirm>
  )
}

function ItemDialog({ item, menu, onClose, onSaved }: DialogProps & { item: Partial<MenuItem>; menu: MenuCategory[] }) {
  const [form, setForm] = React.useState({
    itemName: item.itemName ?? "",
    description: item.description ?? "",
    sellingPrice: item.sellingPrice?.toString() ?? "",
    categoryId: item.categoryId!,
  })
  const id = item.itemId
  const path = `${base}/items${id ? `/${id}` : ""}`
  return (
    <Confirm title={id ? "Edit item" : "Add item"} action="Save" success="Item saved" onClose={onClose}
      onConfirm={async () => { await api(path, id ? "PUT" : "POST", { ...form, sellingPrice: Number(form.sellingPrice), isAvailable: item.isAvailable }); await onSaved() }}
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
        <div className="space-y-2">
          <Label htmlFor="sellingPrice">Price</Label>
          <Input id="sellingPrice" required type="number" min="0" step="0.01" value={form.sellingPrice} onChange={(e) => setForm({ ...form, sellingPrice: e.target.value })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="categoryId">Category</Label>
          <select id="categoryId" className={selectClass} value={form.categoryId} onChange={(e) => setForm({ ...form, categoryId: Number(e.target.value) })}>
            {menu.map((c) => (
              <option key={c.categoryId} value={c.categoryId}>{c.categoryName}</option>
            ))}
          </select>
        </div>
      </div>
    </Confirm>
  )
}
