import type { Metadata } from "next"
import { GuestTable } from "@/components/guest-table"

export const metadata: Metadata = { title: "Your table" }

/** What a customer sees after scanning the QR code on a table: /table/?c=CODE */
export default function TablePage() {
  return <GuestTable />
}
