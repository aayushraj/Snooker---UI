"use client"

import * as React from "react"
import { BarChart3, CreditCard, Home, LogOut, Settings, Table, Users, WifiOff } from "lucide-react"
import { toast } from "sonner"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import {
  Sidebar, SidebarContent, SidebarGroup, SidebarGroupContent, SidebarHeader, SidebarInset, SidebarMenu,
  SidebarMenuButton, SidebarMenuItem, SidebarProvider, SidebarRail, SidebarTrigger, useSidebar,
} from "@/components/ui/sidebar"
import { BillingSection } from "@/components/billing-section"
import { DashboardStats } from "@/components/dashboard-stats"
import { ClubSettings } from "@/components/staff/club-settings"
import { StaffContext } from "@/components/staff/context"
import { InvoiceDialog } from "@/components/staff/invoice-dialog"
import { UsersAccess } from "@/components/staff/users-access"
import { TableManagement } from "@/components/table-management"
import { TablesOverview } from "@/components/tables-overview"
import { useLive, useServerClock } from "@/hooks/use-live"
import { api, ApiError, type Board, type ClubInfo, type Me } from "@/lib/api"

const sections = [
  { id: "dashboard", title: "Dashboard", icon: Home, permission: "SESSION.VIEW", view: DashboardStats },
  { id: "tables", title: "Tables", icon: Table, permission: "SESSION.VIEW", view: TablesOverview },
  { id: "billing", title: "Billing", icon: CreditCard, permission: "BILLING.VIEW", view: BillingSection },
  { id: "setup", title: "Tables & rates", icon: BarChart3, permission: "TABLE.MANAGE", view: TableManagement },
  { id: "users", title: "Users & access", icon: Users, permission: "USER.MANAGE", view: UsersAccess },
  { id: "settings", title: "Club settings", icon: Settings, permission: "SETTINGS.MANAGE", view: ClubSettings },
]

/** Things waiting for a staff member, as unique keys so each is announced once. */
const waiting = (board: Board | null) =>
  (board?.tables ?? []).flatMap((t) => [
    ...t.requests.map((r) => ({ key: `r${r.requestId}`, text: `${r.guestName || "A customer"} wants to play at ${t.label}` })),
    ...(t.session?.stopRequestedAt ? [{ key: `s${t.session.sessionId}-${t.session.stopRequestedAt}`, text: `${t.label} wants to stop` }] : []),
    ...(t.help ? [{ key: `h${t.help.helpRequestId}`, text: `${t.label} needs help` }] : []),
  ])

function Navigation({ items, current, onSelect, waitingCount, clubName }: {
  items: typeof sections
  current: string
  onSelect: (id: string) => void
  waitingCount: number
  clubName: string
}) {
  const { setOpenMobile } = useSidebar()
  return (
    <Sidebar>
      <SidebarHeader>
        <div className="flex items-center gap-2 p-2">
          <div className="flex size-8 items-center justify-center rounded-lg bg-primary text-primary-foreground">
            <Table className="size-4" />
          </div>
          <span className="truncate font-semibold">{clubName}</span>
        </div>
      </SidebarHeader>
      <SidebarContent>
        <SidebarGroup>
          <SidebarGroupContent>
            <SidebarMenu>
              {items.map((item) => (
                <SidebarMenuItem key={item.id}>
                  <SidebarMenuButton
                    isActive={current === item.id}
                    onClick={() => {
                      onSelect(item.id)
                      setOpenMobile(false)
                    }}
                  >
                    <item.icon />
                    <span>{item.title}</span>
                    {item.id === "tables" && waitingCount > 0 && (
                      <Badge variant="destructive" className="ml-auto text-white" aria-label={`${waitingCount} waiting`}>
                        {waitingCount}
                      </Badge>
                    )}
                  </SidebarMenuButton>
                </SidebarMenuItem>
              ))}
            </SidebarMenu>
          </SidebarGroupContent>
        </SidebarGroup>
      </SidebarContent>
      <SidebarRail />
    </Sidebar>
  )
}

export function SnookerClubLayout({ me, club, reloadClub, onLogout, onLoginExpired }: {
  me: Me
  club: ClubInfo
  reloadClub: () => Promise<void>
  onLogout: () => void
  onLoginExpired: () => void
}) {
  const can = React.useCallback((permission: string) => me.permissions.includes(permission), [me])
  const items = sections.filter((s) => can(s.permission))
  const [current, setCurrent] = React.useState(items[0]?.id)
  const [board, setBoard] = React.useState<Board | null>(null)
  const [version, setVersion] = React.useState(0)
  const [invoiceId, setInvoiceId] = React.useState<number | null>(null)
  const announced = React.useRef<Set<string> | null>(null)
  const mayView = can("SESSION.VIEW")

  const reloadBoard = React.useCallback(async () => {
    if (!mayView) return
    try {
      const next = await api<Board>("/board")
      setBoard(next)
      const now = waiting(next)
      // The first load is not news.
      if (announced.current) for (const item of now) if (!announced.current.has(item.key)) toast.info(item.text, { duration: 10_000 })
      announced.current = new Set(now.map((i) => i.key))
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) onLoginExpired()
      // otherwise keep the last known board; the connection warning is shown above
    }
  }, [mayView, onLoginExpired])

  const connected = useLive("staff", () => {
    setVersion((v) => v + 1)
    void reloadBoard()
  })
  const now = useServerClock(board?.serverTime)

  const View = items.find((s) => s.id === current)?.view
  return (
    <StaffContext.Provider value={{ me, club, board, now, can, reloadBoard, reloadClub, openInvoice: setInvoiceId, version }}>
      <SidebarProvider>
        <Navigation items={items} current={current ?? ""} onSelect={setCurrent} waitingCount={waiting(board).length} clubName={club.name || "Snooker Club"} />
        <SidebarInset className="min-w-0">
          <header className="flex h-14 shrink-0 items-center gap-3 border-b px-4">
            <SidebarTrigger className="-ml-1" />
            <span className="ml-auto truncate text-sm text-muted-foreground">
              {me.fullName} · {me.roles.join(", ")}
            </span>
            <Button variant="ghost" size="sm" onClick={onLogout}>
              <LogOut className="size-4" /> Log out
            </Button>
          </header>
          {!connected && mayView && (
            <p role="status" className="flex items-center justify-center gap-2 bg-amber-100 p-2 text-sm text-amber-900">
              <WifiOff className="size-4" /> Live updates are off. Reconnecting; what you see may be out of date.
            </p>
          )}
          <div className="p-4 md:p-6">{View ? <View /> : <p className="text-muted-foreground">Your account has no access yet. Ask your manager.</p>}</div>
        </SidebarInset>
        {invoiceId !== null && <InvoiceDialog invoiceId={invoiceId} onClose={() => setInvoiceId(null)} />}
      </SidebarProvider>
    </StaffContext.Provider>
  )
}
