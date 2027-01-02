"use client"

import * as React from "react"
import { BadgePercent, BarChart3, CalendarClock, Contact, ChevronDown, CreditCard, Home, LogOut, Menu, Package, Settings, Table, Users, UtensilsCrossed, WifiOff, BookOpen } from "lucide-react"
import { toast } from "sonner"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu"
import { BillingSection } from "@/components/billing-section"
import { DashboardStats } from "@/components/dashboard-stats"
import { ClubSettings } from "@/components/staff/club-settings"
import { BookingsSection } from "@/components/staff/bookings-section"
import { MembersSection } from "@/components/staff/members-section"
import { MenuSection } from "@/components/staff/menu-section"
import { OrdersSection } from "@/components/staff/orders-section"
import { PlansSection } from "@/components/staff/plans-section"
import { StockSection } from "@/components/staff/stock-section"
import { StaffContext } from "@/components/staff/context"
import { InvoiceDialog } from "@/components/staff/invoice-dialog"
import { UsersAccess } from "@/components/staff/users-access"
import { TableManagement } from "@/components/table-management"
import { TablesOverview } from "@/components/tables-overview"
import { useLive, useServerClock } from "@/hooks/use-live"
import { api, ApiError, type Board, type ClubInfo, type Me } from "@/lib/api"
import { atTables, newOrders, nextInLine, waiting } from "@/lib/board"

const sections: { id: string; title: string; icon: typeof Table; permission: string; also?: string; setup?: boolean; view: React.ComponentType }[] = [
  { id: "tables", title: "Tables", icon: Table, permission: "SESSION.VIEW", view: TablesOverview },
  { id: "orders", title: "Orders", icon: UtensilsCrossed, permission: "ORDER.MANAGE", view: OrdersSection },
  { id: "bookings", title: "Waiting & reservations", icon: CalendarClock, permission: "QUEUE.MANAGE", also: "RESERVATION.MANAGE", view: BookingsSection },
  { id: "members", title: "Members", icon: Contact, permission: "CUSTOMER.MANAGE", view: MembersSection },
  { id: "dashboard", title: "Dashboard", icon: Home, permission: "SESSION.VIEW", view: DashboardStats },
  { id: "billing", title: "Billing", icon: CreditCard, permission: "BILLING.VIEW", view: BillingSection },
  { id: "setup", title: "Tables & rates", icon: BarChart3, permission: "TABLE.MANAGE", setup: true, view: TableManagement },
  { id: "menu", title: "Menu & goods", icon: BookOpen, permission: "MENU.MANAGE", setup: true, view: MenuSection },
  { id: "stock", title: "Stock", icon: Package, permission: "STOCK.MANAGE", setup: true, view: StockSection },
  { id: "plans", title: "Plans", icon: BadgePercent, permission: "PLAN.MANAGE", setup: true, view: PlansSection },
  { id: "users", title: "Users & access", icon: Users, permission: "USER.MANAGE", setup: true, view: UsersAccess },
  { id: "settings", title: "Club settings", icon: Settings, permission: "SETTINGS.MANAGE", setup: true, view: ClubSettings },
]

function WaitingCount({ count }: { count: number }) {
  return (
    count > 0 && (
      <Badge className="bg-wait text-background hover:bg-wait" aria-label={`${count} waiting`}>
        {count}
      </Badge>
    )
  )
}

interface NavigationProps {
  items: typeof sections
  current: string
  onSelect: (id: string) => void
  /** how many things wait in a section, by its id */
  counts: Record<string, number>
}

/** The sections in the top bar; on narrower screens they are in a menu. */
function Navigation({ items, current, onSelect, counts }: NavigationProps) {
  const setup = items.filter((i) => i.setup)
  const inSetup = setup.some((i) => i.id === current)
  const tab = (on: boolean) => `flex h-14 items-center gap-2 whitespace-nowrap border-b-2 px-3 text-[15px] ${on ? "border-ring font-semibold" : "border-transparent text-muted-foreground hover:text-foreground"}`
  const choices = (list: typeof sections) =>
    list.map((item) => (
      <DropdownMenuItem key={item.id} className="h-11 text-base" aria-current={current === item.id ? "page" : undefined} onSelect={() => onSelect(item.id)}>
        <item.icon />
        <span className={current === item.id ? "font-semibold" : ""}>{item.title}</span>
        <WaitingCount count={counts[item.id] ?? 0} />
      </DropdownMenuItem>
    ))
  return (
    <>
      <nav aria-label="Main" className="hidden gap-1 lg:flex">
        {items.filter((i) => !i.setup).map((item) => (
          <button
            key={item.id}
            type="button"
            aria-current={current === item.id ? "page" : undefined}
            onClick={() => onSelect(item.id)}
            className={tab(current === item.id)}
          >
            {item.title}
            <WaitingCount count={counts[item.id] ?? 0} />
          </button>
        ))}
        {setup.length > 0 && (
          <DropdownMenu>
            <DropdownMenuTrigger className={tab(inSetup)}>
              Setup <ChevronDown className="size-4" />
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" className="min-w-52">{choices(setup)}</DropdownMenuContent>
          </DropdownMenu>
        )}
      </nav>
      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <Button variant="outline" className="h-11 lg:hidden">
            <Menu className="size-4" /> Menu
            <WaitingCount count={Object.values(counts).reduce((a, b) => a + b, 0)} />
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="end" className="min-w-52">{choices(items)}</DropdownMenuContent>
      </DropdownMenu>
    </>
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
  const items = sections.filter((s) => can(s.permission) || (s.also && can(s.also)))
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
    <StaffContext.Provider value={{ me, club, board, now, can, reloadBoard, reloadClub, go: setCurrent, openInvoice: setInvoiceId, version }}>
      <header className="sticky top-0 z-30 flex min-h-14 items-center gap-3 border-b bg-background/75 px-4 backdrop-blur-lg md:px-8">
        <span className="mr-auto flex min-w-0 items-center gap-2.5">
          <span aria-hidden="true" className="size-6 shrink-0 rounded-full bg-[radial-gradient(circle_at_35%_28%,#ee9a8e_0_12%,#b32d22_30%)]" />
          <span className="truncate font-display text-xl font-semibold">{club.name || "Snooker Club"}</span>
        </span>
        <Navigation items={items} current={current ?? ""} onSelect={setCurrent} counts={{ tables: atTables(board).length, orders: newOrders(board).length, bookings: nextInLine(board).length }} />
        <span className="hidden max-w-56 truncate text-sm text-muted-foreground sm:block lg:hidden xl:block">
          {me.fullName} · {me.roles.join(", ")}
        </span>
        <Button variant="ghost" className="h-11 px-3" onClick={onLogout} aria-label="Log out">
          <LogOut className="size-4" /> <span className="hidden sm:inline">Log out</span>
        </Button>
      </header>
      {!connected && mayView && (
        <p role="status" className="flex items-center justify-center gap-2 bg-wait/15 p-2 text-sm text-wait">
          <WifiOff className="size-4" /> Live updates are off. Reconnecting; what you see may be out of date.
        </p>
      )}
      <main className="mx-auto max-w-[1560px] p-4 md:p-8">{View ? <View /> : <p className="text-muted-foreground">Your account has no access yet. Ask your manager.</p>}</main>
      {invoiceId !== null && <InvoiceDialog invoiceId={invoiceId} onClose={() => setInvoiceId(null)} />}
    </StaffContext.Provider>
  )
}
