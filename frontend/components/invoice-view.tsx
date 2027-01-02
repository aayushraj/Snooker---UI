import { type InvoiceDetails, invoiceStatuses, paymentMethods } from "@/lib/api"
import { dateTime, money } from "@/lib/format"

function Row({ label, value, strong }: { label: string; value: string; strong?: boolean }) {
  return (
    <div className={`flex justify-between gap-4 ${strong ? "text-base font-semibold" : ""}`}>
      <span>{label}</span>
      <span className="whitespace-nowrap tabular-nums">{value}</span>
    </div>
  )
}

/** The bill, used on screen, on the customer's phone and on paper (up to 80 mm wide). */
export function InvoiceView({ invoice, paper }: { invoice: InvoiceDetails; paper?: boolean }) {
  return (
    <div className={`space-y-3 text-sm ${paper ? "mx-auto max-w-[72mm] text-black" : ""}`}>
      <div className="text-center">
        {invoice.club.name && <p className="text-base font-semibold">{invoice.club.name}</p>}
        {invoice.club.address && <p>{invoice.club.address}</p>}
        {invoice.club.panVat && <p>PAN/VAT: {invoice.club.panVat}</p>}
      </div>
      <div>
        <Row label="Bill" value={invoice.invoiceNumber} />
        <Row label="Date" value={dateTime(invoice.invoiceDate)} />
        <Row label="Customer" value={invoice.customerName} />
      </div>
      <div className="space-y-1 border-y border-dashed py-2">
        {invoice.lines.map((line, i) => (
          <Row key={i} label={line.quantity > 1 ? `${line.quantity} × ${line.description}` : line.description} value={money(line.lineTotal)} />
        ))}
      </div>
      <div className="space-y-1">
        {invoice.totalAmount !== invoice.subTotal && <Row label="Subtotal" value={money(invoice.subTotal)} />}
        {invoice.discounts.map((d, i) => (
          <Row key={i} label={d.label} value={`- ${money(d.amount)}`} />
        ))}
        {invoice.taxAmount > 0 && <Row label={`Tax (${invoice.taxRate}%)`} value={money(invoice.taxAmount)} />}
        {invoice.roundOff !== 0 && <Row label="Round off" value={money(invoice.roundOff)} />}
        <Row label="Total" value={money(invoice.totalAmount)} strong />
        {invoice.payments.map((p, i) => (
          <Row key={i} label={`Paid by ${paymentMethods[p.paymentMethod]}`} value={money(p.amount)} />
        ))}
        {invoice.due > 0 && invoice.paidAmount > 0 && <Row label="Left to pay" value={money(invoice.due)} strong />}
      </div>
      <p className="text-center font-medium">{invoiceStatuses[invoice.status]}</p>
    </div>
  )
}
