"use client"

import * as React from "react"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table"
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { useAction } from "@/hooks/use-action"
import { api, type InvoiceSummary, invoiceStatuses } from "@/lib/api"
import { dateTime, money } from "@/lib/format"

const colors: Record<number, string> = {
  1: "bg-red-100 text-red-900",
  2: "bg-amber-100 text-amber-900",
  3: "bg-green-100 text-green-900",
  4: "bg-gray-200 text-gray-800",
}

export function BillingSection() {
  const { version, openInvoice } = useStaff()
  const { run } = useAction()
  const [tab, setTab] = React.useState("open")
  const [invoices, setInvoices] = React.useState<InvoiceSummary[] | null>(null)

  React.useEffect(() => {
    void run(async () => setInvoices(await api(`/invoices?open=${tab === "open"}`)))
  }, [run, tab, version])

  return (
    <>
      <PageHeader title="Billing" description="Bills are made when a game is stopped">
        <Tabs value={tab} onValueChange={setTab}>
          <TabsList>
            <TabsTrigger value="open">To be paid</TabsTrigger>
            <TabsTrigger value="all">Last 200 bills</TabsTrigger>
          </TabsList>
        </Tabs>
      </PageHeader>
      {!invoices ? (
        <p className="text-muted-foreground">Loading bills…</p>
      ) : invoices.length === 0 ? (
        <p className="rounded-lg border border-dashed p-8 text-center text-muted-foreground">{tab === "open" ? "Everything is paid." : "No bills yet."}</p>
      ) : (
        <div className="rounded-lg border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Bill</TableHead>
                <TableHead>Date</TableHead>
                <TableHead>Customer</TableHead>
                <TableHead>Table</TableHead>
                <TableHead className="text-right">Total</TableHead>
                <TableHead className="text-right">Left to pay</TableHead>
                <TableHead>Status</TableHead>
                <TableHead />
              </TableRow>
            </TableHeader>
            <TableBody>
              {invoices.map((i) => (
                <TableRow key={i.invoiceId}>
                  <TableCell className="font-medium">{i.invoiceNumber}</TableCell>
                  <TableCell>{dateTime(i.invoiceDate)}</TableCell>
                  <TableCell>{i.customerName}</TableCell>
                  <TableCell>{i.tableLabel}</TableCell>
                  <TableCell className="text-right tabular-nums">{money(i.totalAmount)}</TableCell>
                  <TableCell className="text-right tabular-nums">{money(i.due)}</TableCell>
                  <TableCell>
                    <Badge className={colors[i.status]}>{invoiceStatuses[i.status]}</Badge>
                  </TableCell>
                  <TableCell className="text-right">
                    <Button size="sm" variant="outline" onClick={() => openInvoice(i.invoiceId)}>
                      Open
                    </Button>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      )}
    </>
  )
}
