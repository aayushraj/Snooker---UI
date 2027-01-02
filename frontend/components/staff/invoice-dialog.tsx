"use client"

import * as React from "react"
import { Printer } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { InvoiceView } from "@/components/invoice-view"
import { PrintArea } from "@/components/print-area"
import { Confirm } from "@/components/staff/confirm"
import { FindCustomer } from "@/components/staff/find-customer"
import { useStaff } from "@/components/staff/context"
import { selectClass } from "@/components/table-management"
import { useAction } from "@/hooks/use-action"
import { api, type InvoiceDetails, paymentMethods, post } from "@/lib/api"
import { discountText, money } from "@/lib/format"

/** Shows a bill, takes payment and prints it. */
export function InvoiceDialog({ invoiceId, onClose }: { invoiceId: number; onClose: () => void }) {
  const { can, version } = useStaff()
  const { busy, run } = useAction()
  const [invoice, setInvoice] = React.useState<InvoiceDetails | null>(null)
  const [method, setMethod] = React.useState(1)
  const [amount, setAmount] = React.useState("")
  const [reference, setReference] = React.useState("")
  const [changing, setChanging] = React.useState<"member" | "discount" | null>(null)
  const [printing, setPrinting] = React.useState(false)

  const load = React.useCallback(async () => setInvoice(await api<InvoiceDetails>(`/invoices/${invoiceId}`)), [invoiceId])
  React.useEffect(() => {
    void run(load)
  }, [load, run, version])

  const due = invoice?.due ?? 0
  // Shown until staff type something else, so the usual full payment is one click.
  const value = amount === "" ? due : Number(amount)
  const open = invoice && (invoice.status === 1 || invoice.status === 2)
  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="max-h-[95svh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>{invoice ? `Bill ${invoice.invoiceNumber}` : "Bill"}</DialogTitle>
          <DialogDescription>{open ? `${money(due)} to pay` : invoice ? "Settled" : "Loading…"}</DialogDescription>
        </DialogHeader>
        {invoice && (
          <>
            <InvoiceView invoice={invoice} />
            {invoice.member && <p className="break-words text-sm">{invoice.member.customerCode}{invoice.member.planName && `, ${invoice.member.planName}: ${discountText(invoice.member)}`}</p>}
            {invoice.extraDiscount && <p className="break-words text-sm text-muted-foreground">Extra discount, because: {invoice.extraDiscount.reason}</p>}
            {invoice.status === 1 && !invoice.isMembershipFee && (
              <div className="flex flex-wrap gap-2">
                {can("CUSTOMER.MANAGE") && can("BILLING.PAY") && (
                  <Button variant="outline" className="h-11 flex-1" onClick={() => setChanging("member")}>
                    {invoice.member ? "Change the member" : "Add a member"}
                  </Button>
                )}
                {can("DISCOUNT.GIVE") && (
                  <Button variant="outline" className="h-11 flex-1" onClick={() => setChanging("discount")}>
                    {invoice.extraDiscount ? "Change the extra discount" : "Extra discount"}
                  </Button>
                )}
              </div>
            )}
            {open && can("BILLING.PAY") && (
              <form
                className="space-y-3 rounded-lg bg-muted p-3"
                onSubmit={(e) => {
                  e.preventDefault()
                  void run(async () => {
                    await post(`/invoices/${invoiceId}/payments`, { method, amount: value, reference })
                    setAmount("")
                    setReference("")
                    await load()
                  }, "Payment recorded")
                }}
              >
                <div role="radiogroup" aria-label="Payment method" className="grid grid-cols-2 gap-2 sm:grid-cols-4">
                  {Object.entries(paymentMethods).map(([id, label]) => (
                    <Button key={id} type="button" size="sm" role="radio" aria-checked={method === Number(id)} variant={method === Number(id) ? "default" : "outline"} onClick={() => setMethod(Number(id))}>
                      {label}
                    </Button>
                  ))}
                </div>
                <div className="flex gap-2">
                  <div className="flex-1 space-y-1">
                    <Label htmlFor="amount">Amount</Label>
                    <Input id="amount" type="number" step="0.01" min="0.01" max={due} placeholder={due.toFixed(2)} value={amount} onChange={(e) => setAmount(e.target.value)} className="bg-background" />
                  </div>
                  {method !== 1 && (
                    <div className="flex-1 space-y-1">
                      <Label htmlFor="reference">Reference</Label>
                      <Input id="reference" maxLength={50} value={reference} onChange={(e) => setReference(e.target.value)} className="bg-background" />
                    </div>
                  )}
                </div>
                <Button type="submit" className="w-full" disabled={busy || !(value > 0)}>
                  Record {money(value || 0)} as paid
                </Button>
              </form>
            )}
            <Button variant="outline" onClick={() => setPrinting(true)}>
              <Printer className="size-4" /> Print
            </Button>
            {printing && (
              <PrintArea onDone={() => setPrinting(false)}>
                <InvoiceView invoice={invoice} paper />
              </PrintArea>
            )}
            {changing === "member" && (
              <FindCustomer title="Whose bill is this?" description="The discount of their plan is taken off." current={invoice.member?.fullName} onClose={() => setChanging(null)}
                onPick={async (c) => { await post(`/invoices/${invoiceId}/member`, { customerId: c?.customerId ?? null }); setAmount(""); await load() }} />
            )}
            {changing === "discount" && <ExtraDiscount invoice={invoice} onClose={() => setChanging(null)} onSaved={async () => { setAmount(""); await load() }} />}
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}

function ExtraDiscount({ invoice, onClose, onSaved }: { invoice: InvoiceDetails; onClose: () => void; onSaved: () => Promise<void> }) {
  const now = invoice.extraDiscount
  const [type, setType] = React.useState(now?.type ?? 1)
  const [value, setValue] = React.useState(now?.value.toString() ?? "")
  const [reason, setReason] = React.useState(now?.reason ?? "")
  const save = (body: object) => async () => {
    await post(`/invoices/${invoice.invoiceId}/discount`, body)
    await onSaved()
  }
  return (
    <Confirm title="Extra discount" description="It comes off after the discount of the plan. The customer sees the amount, and only the staff see the reason." action="Save" success="Bill changed" disabled={!(Number(value) > 0) || !reason.trim()} onClose={onClose}
      onConfirm={save({ type, value: Number(value), reason })} extra={now ? { label: "Take it away", onClick: save({ type, value: 0 }) } : undefined}>
      <div className="grid grid-cols-2 gap-3">
        <div className="space-y-2">
          <Label htmlFor="extra-value">Discount</Label>
          <Input id="extra-value" required autoFocus type="number" min="0.01" max={type === 1 ? 100 : invoice.subTotal} step="0.01" value={value} onChange={(e) => setValue(e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="extra-type">In</Label>
          <select id="extra-type" className={selectClass} value={type} onChange={(e) => setType(Number(e.target.value))}>
            <option value={1}>Percent</option>
            <option value={2}>Rupees</option>
          </select>
        </div>
      </div>
      <div className="space-y-2">
        <Label htmlFor="extra-reason">Reason</Label>
        <Input id="extra-reason" required maxLength={200} value={reason} onChange={(e) => setReason(e.target.value)} />
      </div>
    </Confirm>
  )
}
