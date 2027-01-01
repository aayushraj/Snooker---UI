"use client"

import * as React from "react"
import { Printer } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { InvoiceView } from "@/components/invoice-view"
import { PrintArea } from "@/components/print-area"
import { useStaff } from "@/components/staff/context"
import { useAction } from "@/hooks/use-action"
import { api, type InvoiceDetails, paymentMethods, post } from "@/lib/api"
import { money } from "@/lib/format"

/** Shows a bill, takes payment and prints it. */
export function InvoiceDialog({ invoiceId, onClose }: { invoiceId: number; onClose: () => void }) {
  const { can, version } = useStaff()
  const { busy, run } = useAction()
  const [invoice, setInvoice] = React.useState<InvoiceDetails | null>(null)
  const [method, setMethod] = React.useState(1)
  const [amount, setAmount] = React.useState("")
  const [reference, setReference] = React.useState("")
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
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
