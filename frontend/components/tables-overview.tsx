"use client"

import * as React from "react"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Separator } from "@/components/ui/separator"
import { Clock, DollarSign, Play, Pause, Square, StopCircle, User, Plus, Settings, ShoppingCart, ArrowRightLeft, CalendarDays } from "lucide-react"
import { CustomerCreationDialog } from "@/components/customer-creation-dialog"
import { OrderDialog } from "@/components/order-dialog"
import { TransferTableDialog } from "@/components/transfer-table-dialog"
import { ReserveTableDialog } from "@/components/reserve-table-dialog"
import { getTables, startSession as apiStartSession, pauseSession as apiPauseSession, resumeSession as apiResumeSession, endSession as apiEndSession, transferSession as apiTransferSession, reserveTable as apiReserveTable, cancelReservation as apiCancelReservation } from "@/lib/api"

interface Table {
  id: number
  name: string
  status: "available" | "occupied" | "paused" | "reserved"
  location: string
  hourlyRate: number
  currentSession?: {
    id: number
    customerName: string
    customerPhone: string
    membershipPlan: string
    startTime: string
    pausedTime?: number
    totalAmount: number
    discount: number
  }
  reservation?: {
    customerName: string
    customerPhone: string
    reservationTime: string
    duration: number
  }
}

interface Customer {
  name: string
  phone: string
  email: string
  membershipPlan: string
}

const membershipPlans = {
  "Walk-in": { name: "Walk-in", discount: 0, color: "bg-gray-100 text-gray-800" },
  "Basic": { name: "Basic", discount: 5, color: "bg-blue-100 text-blue-800" },
  "Premium": { name: "Premium", discount: 15, color: "bg-purple-100 text-purple-800" },
  "VIP": { name: "VIP", discount: 25, color: "bg-yellow-100 text-yellow-800" },
  // Fallback for any other membership plans
  "none": { name: "Walk-in", discount: 0, color: "bg-gray-100 text-gray-800" },
  "basic": { name: "Basic", discount: 5, color: "bg-blue-100 text-blue-800" },
  "premium": { name: "Premium", discount: 15, color: "bg-purple-100 text-purple-800" },
  "vip": { name: "VIP", discount: 25, color: "bg-yellow-100 text-yellow-800" },
}

// Safe lookup function for membership plans
function getMembershipPlan(membershipPlan: string) {
  return membershipPlans[membershipPlan as keyof typeof membershipPlans] || membershipPlans["Walk-in"]
}

function getStatusColor(status: string) {
  switch (status) {
    case "occupied":
      return "bg-green-100 text-green-800 border-green-200"
    case "paused":
      return "bg-yellow-100 text-yellow-800 border-yellow-200"
    case "available":
      return "bg-blue-100 text-blue-800 border-blue-200"
    case "reserved":
      return "bg-purple-100 text-purple-800 border-purple-200"
    default:
      return "bg-gray-100 text-gray-800 border-gray-200"
  }
}

function getStatusIcon(status: string) {
  switch (status) {
    case "occupied":
      return <Play className="h-4 w-4" />
    case "paused":
      return <Pause className="h-4 w-4" />
    case "available":
      return <Square className="h-4 w-4" />
    case "reserved":
      return <Clock className="h-4 w-4" />
    default:
      return <Square className="h-4 w-4" />
  }
}

function formatDuration(startTime: string, currentTime: Date, pausedTime?: number) {
  const start = new Date(startTime)
  const diffMs = currentTime.getTime() - start.getTime() - (pausedTime || 0) * 60000
  const hours = Math.floor(diffMs / (1000 * 60 * 60))
  const minutes = Math.floor((diffMs % (1000 * 60 * 60)) / (1000 * 60))
  const seconds = Math.floor((diffMs % (1000 * 60)) / 1000)
  return `${hours.toString().padStart(2, '0')}:${minutes.toString().padStart(2, '0')}:${seconds.toString().padStart(2, '0')}`
}

function calculateAmount(startTime: string, hourlyRate: number, currentTime: Date, pausedTime?: number) {
  const start = new Date(startTime)
  const diffMs = currentTime.getTime() - start.getTime() - (pausedTime || 0) * 60000
  const hours = diffMs / (1000 * 60 * 60)
  return (hours * hourlyRate).toFixed(2)
}

export function TablesOverview() {
  const [tables, setTables] = React.useState<Table[]>([])
  const [selectedTable, setSelectedTable] = React.useState<Table | null>(null)
  const [showCustomerDialog, setShowCustomerDialog] = React.useState(false)
  const [showOrderDialog, setShowOrderDialog] = React.useState(false)
  const [showTransferDialog, setShowTransferDialog] = React.useState(false)
  const [showReserveDialog, setShowReserveDialog] = React.useState(false)
  const [currentTime, setCurrentTime] = React.useState(new Date())
  const [loading, setLoading] = React.useState(false)
  const [error, setError] = React.useState<string | null>(null)

  const refreshTables = React.useCallback(async () => {
    try {
      setLoading(true)
      setError(null)
      const data = await getTables()
      setTables(data as unknown as Table[])
    } catch (e: any) {
      setError(e.message || "Failed to load tables")
    } finally {
      setLoading(false)
    }
  }, [])

  React.useEffect(() => {
    refreshTables()
  }, [refreshTables])

  React.useEffect(() => {
    const timer = setInterval(() => {
      setCurrentTime(new Date())
    }, 1000)

    return () => clearInterval(timer)
  }, [])

  const handleStartSession = async (customer: Customer | undefined) => {
    if (!selectedTable) return
    await apiStartSession(selectedTable.id, {
      customerId: undefined,
      customerName: customer?.name ?? "Walk-in Customer",
      customerPhone: customer?.phone ?? "",
      membershipPlan: customer?.membershipPlan ?? "walk-in",
    })
    setSelectedTable(null)
    setShowCustomerDialog(false)
    await refreshTables()
  }

  const handlePauseSession = async (tableId: number) => {
    await apiPauseSession(tableId)
    await refreshTables()
  }

  const handleResumeSession = async (tableId: number) => {
    await apiResumeSession(tableId)
    await refreshTables()
  }

  const handleEndSession = async (tableId: number) => {
    // TODO: confirmation + billing popup trigger
    await apiEndSession(tableId)
    await refreshTables()
  }

  const handleTransferTable = async (fromTableId: number, toTableId: number) => {
    await apiTransferSession(fromTableId, toTableId)
    setShowTransferDialog(false)
    await refreshTables()
  }

  const handleReserveTable = async (tableId: number, reservation: any) => {
    await apiReserveTable(tableId, reservation)
    setShowReserveDialog(false)
    await refreshTables()
  }

  const handleCancelReservation = async (tableId: number) => {
    await apiCancelReservation(tableId)
    await refreshTables()
  }

  const activeTables = tables.filter((t) => t.status === "occupied").length
  const pausedTables = tables.filter((t) => t.status === "paused").length
  const availableTables = tables.filter((t) => t.status === "available").length
  const reservedTables = tables.filter((t) => t.status === "reserved").length

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h2 className="text-3xl font-bold tracking-tight">Tables Overview</h2>
          <p className="text-muted-foreground">Monitor and manage all snooker tables</p>
        </div>
        <Button>
          <Settings className="h-4 w-4 mr-2" />
          Table Settings
        </Button>
      </div>

      {error && (
        <div className="text-sm text-red-600">{error}</div>
      )}

      {/* Statistics Cards */}
      <div className="grid gap-4 md:grid-cols-4">
        <Card className="border-green-200 bg-green-50">
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-sm font-medium text-green-800">Active Tables</CardTitle>
            <Play className="h-4 w-4 text-green-600" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-green-900">{activeTables}</div>
            <p className="text-xs text-green-600">Currently playing</p>
          </CardContent>
        </Card>

        <Card className="border-yellow-200 bg-yellow-50">
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-sm font-medium text-yellow-800">Paused Tables</CardTitle>
            <Pause className="h-4 w-4 text-yellow-600" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-yellow-900">{pausedTables}</div>
            <p className="text-xs text-yellow-600">Temporarily paused</p>
          </CardContent>
        </Card>

        <Card className="border-blue-200 bg-blue-50">
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-sm font-medium text-blue-800">Available Tables</CardTitle>
            <Square className="h-4 w-4 text-blue-600" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-blue-900">{availableTables}</div>
            <p className="text-xs text-blue-600">Ready for use</p>
          </CardContent>
        </Card>

        <Card className="border-purple-200 bg-purple-50">
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-sm font-medium text-purple-800">Reserved Tables</CardTitle>
            <Clock className="h-4 w-4 text-purple-600" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-purple-900">{reservedTables}</div>
            <p className="text-xs text-purple-600">Booked in advance</p>
          </CardContent>
        </Card>
      </div>

      {/* Tables Grid */}
      <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
        {tables.map((table) => (
          <Card key={table.id} className="relative">
            <CardHeader className="pb-3">
              <div className="flex items-center justify-between">
                <CardTitle className="text-lg">{table.name}</CardTitle>
                <Badge className={getStatusColor(table.status)}>
                  {getStatusIcon(table.status)}
                  <span className="ml-1 capitalize">{table.status}</span>
                </Badge>
              </div>
              <CardDescription>
                {table.location} • ${table.hourlyRate}/hour
              </CardDescription>
            </CardHeader>
            <CardContent className="space-y-4">
              {table.currentSession ? (
                <div className="space-y-3">
                  <div className="flex items-center gap-2">
                    <User className="h-4 w-4 text-muted-foreground" />
                    <span className="font-medium">{table.currentSession.customerName}</span>
                    <Badge
                      className={
                        getMembershipPlan(table.currentSession.membershipPlan).color
                      }
                    >
                      {getMembershipPlan(table.currentSession.membershipPlan).name}
                    </Badge>
                  </div>

                  {/* Dominant Timer Display */}
                  <div className="text-center space-y-2">
                    <div className="text-3xl font-mono font-bold text-primary">
                      {formatDuration(table.currentSession.startTime, currentTime, table.currentSession.pausedTime)}
                    </div>
                    <div className="text-sm text-muted-foreground">
                      ${calculateAmount(table.currentSession.startTime, table.hourlyRate, currentTime, table.currentSession.pausedTime)}
                    </div>
                  </div>

                  <Separator />

                  <div className="flex flex-wrap gap-2">
                    {/* Order Button */}
                    <Button 
                      size="sm" 
                      variant="outline" 
                      onClick={() => {
                        setSelectedTable(table)
                        setShowOrderDialog(true)
                      }}
                      className="flex-1"
                    >
                      <ShoppingCart className="h-3 w-3 mr-1" />
                      Order
                    </Button>

                    {/* Transfer Button */}
                    <Button 
                      size="sm" 
                      variant="outline" 
                      onClick={() => {
                        setSelectedTable(table)
                        setShowTransferDialog(true)
                      }}
                    >
                      <ArrowRightLeft className="h-3 w-3" />
                    </Button>

                    {/* Pause/Resume Button */}
                    {table.status === "occupied" && (
                      <Button size="sm" variant="outline" onClick={() => handlePauseSession(table.id)}>
                        <Pause className="h-3 w-3" />
                      </Button>
                    )}
                    {table.status === "paused" && (
                      <Button size="sm" variant="outline" onClick={() => handleResumeSession(table.id)}>
                        <Play className="h-3 w-3" />
                      </Button>
                    )}

                    {/* End Session Button */}
                    <Button size="sm" variant="destructive" onClick={() => handleEndSession(table.id)}>
                      <StopCircle className="h-3 w-3" />
                    </Button>
                  </div>
                </div>
              ) : table.reservation ? (
                <div className="space-y-3">
                  <div className="flex items-center gap-2">
                    <CalendarDays className="h-4 w-4 text-muted-foreground" />
                    <span className="font-medium">Reserved by {table.reservation.customerName}</span>
                  </div>
                  <div className="text-sm text-muted-foreground">
                    {new Date(table.reservation.reservationTime).toLocaleString()}
                  </div>
                  <Button 
                    size="sm" 
                    variant="destructive" 
                    onClick={() => handleCancelReservation(table.id)}
                    className="w-full"
                  >
                    Cancel Reservation
                  </Button>
                </div>
              ) : (
                <div className="text-center py-4">
                  <p className="text-sm text-muted-foreground mb-3">
                    Ready for new session
                  </p>
                  <div className="flex flex-col gap-2">
                    <Button
                      onClick={() => {
                        setSelectedTable(table)
                        setShowCustomerDialog(true)
                      }}
                      className="w-full"
                    >
                      <Plus className="h-4 w-4 mr-2" />
                      Start Session
                    </Button>
                    <Button
                      variant="outline"
                      onClick={() => {
                        setSelectedTable(table)
                        setShowReserveDialog(true)
                      }}
                      className="w-full"
                    >
                      <CalendarDays className="h-4 w-4 mr-2" />
                      Reserve Table
                    </Button>
                  </div>
                </div>
              )}
            </CardContent>
          </Card>
        ))}
      </div>

      {/* Dialogs */}
      <CustomerCreationDialog
        open={showCustomerDialog}
        onOpenChange={setShowCustomerDialog}
        onCustomerCreated={handleStartSession}
        onStartWithoutCustomer={() => handleStartSession(undefined)}
      />

      <OrderDialog
        open={showOrderDialog}
        onOpenChange={setShowOrderDialog}
        tableId={selectedTable?.id || 0}
        customer={selectedTable?.currentSession}
      />

      <TransferTableDialog
        open={showTransferDialog}
        onOpenChange={setShowTransferDialog}
        fromTable={selectedTable}
        availableTables={tables.filter(t => t.status === "available")}
        onTransfer={(toTableId) => {
          if (selectedTable) {
            handleTransferTable(selectedTable.id, toTableId)
          }
        }}
      />

      <ReserveTableDialog
        open={showReserveDialog}
        onOpenChange={setShowReserveDialog}
        table={selectedTable}
        onReserve={(reservation) => {
          if (selectedTable) {
            handleReserveTable(selectedTable.id, reservation)
          }
        }}
      />
    </div>
  )
}
