"use client"

import * as React from "react"
import { Plus } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { selectClass } from "@/components/table-management"
import { useAction } from "@/hooks/use-action"
import { api, type Plan } from "@/lib/api"
import { discountText, money } from "@/lib/format"

const base = "/config/plans"

export function PlansSection() {
  const { version } = useStaff()
  const { run } = useAction()
  const [plans, setPlans] = React.useState<Plan[] | null>(null)
  const [editing, setEditing] = React.useState<Partial<Plan> | null>(null)
  const load = React.useCallback(async () => setPlans(await api(base)), [])
  React.useEffect(() => {
    void run(load)
  }, [load, run, version])
  return (
    <>
      <PageHeader title="Membership plans" description="People without a plan pay the normal prices.">
        <Button className="h-11" onClick={() => setEditing({})}>
          <Plus className="size-4" /> Add plan
        </Button>
      </PageHeader>
      {plans?.length === 0 && <p className="rounded-2xl border border-dashed p-8 text-center text-muted-foreground">No plans yet. A plan has a fee, a length and a discount, such as Monthly: 30 days, 10% off table time.</p>}
      <ul className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
        {plans?.map((p) => (
          <li key={p.planId} aria-label={p.planName} className="glass flex flex-col gap-3 rounded-2xl p-5">
            <div className="flex items-start justify-between gap-3">
              <h2 className="min-w-0 break-words font-display text-2xl font-semibold">{p.planName}</h2>
              <Button variant="outline" className="h-11" aria-label={`Edit ${p.planName}`} onClick={() => setEditing(p)}>
                Edit
              </Button>
            </div>
            <p className="text-lg font-semibold tabular-nums">{p.fee ? money(p.fee) : "Free"}<span className="font-normal text-muted-foreground"> {p.validityDays ? `for ${p.validityDays} days` : "and never ends"}</span></p>
            <p className="text-free">{discountText(p)}</p>
            <p className="text-sm text-muted-foreground">
              {p.membershipGroupId === 2 ? "For employees" : "For customers"}. {p.requiresKyc ? "Identity check needed" : "No identity check"}. {p.members} {p.members === 1 ? "person has" : "people have"} it.
            </p>
          </li>
        ))}
      </ul>
      {editing && <PlanDialog plan={editing} onClose={() => setEditing(null)} onSaved={load} />}
    </>
  )
}

function PlanDialog({ plan: p, onClose, onSaved }: { plan: Partial<Plan>; onClose: () => void; onSaved: () => Promise<void> }) {
  const id = p.planId
  const [form, setForm] = React.useState({
    planName: p.planName ?? "", membershipGroupId: p.membershipGroupId ?? 1, validityDays: id ? (p.validityDays?.toString() ?? "") : "30", fee: p.fee?.toString() ?? "",
    discountType: p.discountType ?? 1, discountValue: p.discountValue?.toString() ?? "", discountScope: p.discountScope ?? 1, requiresKyc: p.requiresKyc ?? true,
  })
  const body = { ...form, validityDays: form.validityDays ? Number(form.validityDays) : null, fee: Number(form.fee), discountValue: Number(form.discountValue) }
  const path = `${base}${id ? `/${id}` : ""}`
  return (
    <Confirm title={id ? "Edit plan" : "Add plan"} description={p.members ? "A new discount counts for everybody who has this plan, from now on. The fee and the length count for new and renewed plans." : undefined} action="Save" success="Plan saved" onClose={onClose}
      onConfirm={async () => { await api(path, id ? "PUT" : "POST", body); await onSaved() }}
      extra={id ? { label: "Delete", onClick: async () => { await api(path, "DELETE"); await onSaved() } } : undefined}>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="space-y-2">
          <Label htmlFor="plan-name">Name</Label>
          <Input id="plan-name" required autoFocus maxLength={100} placeholder="Monthly" value={form.planName} onChange={(e) => setForm({ ...form, planName: e.target.value })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="plan-group">For</Label>
          <select id="plan-group" className={selectClass} value={form.membershipGroupId} onChange={(e) => setForm({ ...form, membershipGroupId: Number(e.target.value) })}>
            <option value={1}>Customers</option>
            <option value={2}>Employees</option>
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="plan-fee">Fee</Label>
          <Input id="plan-fee" required type="number" min="0" step="0.01" value={form.fee} onChange={(e) => setForm({ ...form, fee: e.target.value })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="plan-days">Days (empty = never ends)</Label>
          <Input id="plan-days" type="number" min="1" max="3650" value={form.validityDays} onChange={(e) => setForm({ ...form, validityDays: e.target.value })} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="plan-discount">Discount</Label>
          <div className="flex gap-2">
            <Input id="plan-discount" required type="number" min="0" max={form.discountType === 1 ? 100 : undefined} step="0.01" value={form.discountValue} onChange={(e) => setForm({ ...form, discountValue: e.target.value })} />
            <select aria-label="Discount in" className={selectClass} value={form.discountType} onChange={(e) => setForm({ ...form, discountType: Number(e.target.value) })}>
              <option value={1}>%</option>
              <option value={2}>rupees a bill</option>
            </select>
          </div>
        </div>
        <div className="space-y-2">
          <Label htmlFor="plan-scope">Discount on</Label>
          <select id="plan-scope" className={selectClass} value={form.discountScope} onChange={(e) => setForm({ ...form, discountScope: Number(e.target.value) })}>
            <option value={1}>Table time only</option>
            <option value={2}>Table time, food and drinks</option>
            <option value={3}>Everything, goods too</option>
          </select>
        </div>
      </div>
      <label className="flex min-h-11 cursor-pointer items-center gap-3">
        <input type="checkbox" className="size-5 accent-[#74c5ff]" checked={form.requiresKyc} onChange={(e) => setForm({ ...form, requiresKyc: e.target.checked })} />
        Only after an identity check
      </label>
    </Confirm>
  )
}
