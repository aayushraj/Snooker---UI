"use client"

import * as React from "react"
import type { Board, ClubInfo, Me } from "@/lib/api"

interface Staff {
  me: Me
  club: ClubInfo
  /** null until loaded, or when this user may not see the board */
  board: Board | null
  /** ticking server time in milliseconds */
  now: number
  can: (permission: string) => boolean
  reloadBoard: () => Promise<void>
  reloadClub: () => Promise<void>
  /** opens another section */
  go: (section: string) => void
  openInvoice: (id: number) => void
  /** goes up whenever anything changes, so lists know to reload */
  version: number
}

export const StaffContext = React.createContext<Staff | null>(null)

export function useStaff() {
  const staff = React.useContext(StaffContext)
  if (!staff) throw new Error("useStaff must be used inside the staff app")
  return staff
}
