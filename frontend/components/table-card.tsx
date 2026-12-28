"use client"

import * as React from "react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Button } from "@/components/ui/button"
import { Badge } from "@/components/ui/badge"
import { Clock, User, ShoppingCart, ArrowRightLeft, CalendarDays, Play, Pause, Square } from "lucide-react"
import { CustomerCreationDialog } from "./customer-creation-dialog"
import { OrderDialog } from "./order-dialog"
import { TransferTableDialog } from "./transfer-table-dialog"
import { ReserveTableDialog } from "./reserve-table-dialog"

interface Table {
  id: number
  name: string
  status: "available" | "occupied" | "paused" | "reserved"
  location: string
  hourlyRate: number
  currentSession?: {
    id: number
    customerName?: string
    customerPhone?: string
    membershipPlan?: string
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

interface TableCardProps {
  table: Table
  onStartSession: (tableId: number, customer?: any) => void
  onPauseSession: (tableId: number) => void
  onResumeSession: (tableId: number) => void
  onEndSession: (tableId: number) => void
  onTransferTable: (fromTableId: number, toTableId: number) => void
  onReserveTable: (tableId: number, reservation: any) => void
  onCancelReservation: (tableId: number) => void
  availableTables: Table[]
}

export function TableCard({ 
  table, 
  onStartSession, 
  onPauseSession, 
  onResumeSession, 
  onEndSession,
  onTransferTable,
  onReserveTable,
  onCancelReservation,
  availableTables 
}: TableCardProps) {
  const [showCustomerDialog, setShowCustomerDialog] = React.useState(false)
  const [showOrderDialog, setShowOrderDialog] = React.useState(false)
  const [showTransferDialog, setShowTransferDialog] = React.useState(false)
  const [showReserveDialog, setShowReserveDialog] = React.useState(false)
  const [currentTime, setCurrentTime] = React.useState(new Date())

  React.useEffect(() => {
    const timer = setInterval(() => {
      setCurrentTime(new Date())
    }, 1000)
    return () => clearInterval(timer)
  }, [])

  const getStatusColor = (status: string) => {
    switch (status) {
      case "available": return "bg-green-500"
      case "occupied": return "bg-blue-500"
      case "paused": return "bg-yellow-500"
      case "reserved": return "bg-purple-500"
      default: return "bg-gray-500"
    }
  }

  const getStatusText = (status: string) => {
    switch (status) {
      case "available": return "Available"
      case "occupied": return "Occupied"
      case "paused": return "Paused"
      case "reserved": return "Reserved"
      default: return "Unknown"
    }
  }

  const formatDuration = (startTime: string, pausedTime?: number) => {
    const start = new Date(startTime)
    const now = currentTime
    const paused = pausedTime || 0
    const totalSeconds = Math.floor((now.getTime() - start.getTime()) / 1000) - paused
    const hours = Math.floor(totalSeconds / 3600)
    const minutes = Math.floor((totalSeconds % 3600) / 60)
    const seconds = totalSeconds % 60
    return `${hours.toString().padStart(2, '0')}:${minutes.toString().padStart(2, '0')}:${seconds.toString().padStart(2, '0')}`
  }

  const calculateAmount = (startTime: string, hourlyRate: number, pausedTime?: number) => {
    const start = new Date(startTime)
    const now = currentTime
    const paused = pausedTime || 0
    const totalSeconds = Math.floor((now.getTime() - start.getTime()) / 1000) - paused
    const hours = totalSeconds / 3600
    return (hours * hourlyRate).toFixed(2)
  }

  const handleStartSession = (customer?: any) => {
    onStartSession(table.id, customer)
    setShowCustomerDialog(false)
  }

  const handleTransfer = (toTableId: number) => {
    onTransferTable(table.id, toTableId)
    setShowTransferDialog(false)
  }

  const handleReserve = (reservation: any) => {
    onReserveTable(table.id, reservation)
    setShowReserveDialog(false)
  }

  return (
    <Card className="w-full">
      <CardHeader className="pb-3">
        <div className="flex items-center justify-between">
          <div>
            <CardTitle className="text-lg">{table.name}</CardTitle>
            <CardDescription>{table.location}</CardDescription>
          </div>
          <Badge className={getStatusColor(table.status)}>
            {getStatusText(table.status)}
          </Badge>
        </div>
      </CardHeader>
      <CardContent className="space-y-4">
        {/* Timer Display - Dominant Feature */}
        {table.currentSession && (
          <div className="text-center space-y-2">
            <div className="text-3xl font-mono font-bold text-primary">
              {formatDuration(table.currentSession.startTime, table.currentSession.pausedTime)}
            </div>
            <div className="text-sm text-muted-foreground">
              ${calculateAmount(table.currentSession.startTime, table.hourlyRate, table.currentSession.pausedTime)}
            </div>
          </div>
        )}

        {/* Customer Info */}
        {table.currentSession?.customerName && (
          <div className="flex items-center space-x-2 text-sm">
            <User className="h-4 w-4" />
            <span>{table.currentSession.customerName}</span>
            {table.currentSession.membershipPlan && (
              <Badge variant="secondary">{table.currentSession.membershipPlan}</Badge>
            )}
          </div>
        )}

        {/* Reservation Info */}
        {table.reservation && (
          <div className="flex items-center space-x-2 text-sm">
            <CalendarDays className="h-4 w-4" />
            <span>Reserved by {table.reservation.customerName}</span>
            <span className="text-muted-foreground">
              {new Date(table.reservation.reservationTime).toLocaleTimeString()}
            </span>
          </div>
        )}

        {/* Action Buttons */}
        <div className="flex flex-wrap gap-2">
          {table.status === "available" && (
            <>
              <Button 
                onClick={() => setShowCustomerDialog(true)}
                className="flex-1"
              >
                <Play className="h-4 w-4 mr-2" />
                Start Session
              </Button>
              <Button 
                onClick={() => setShowReserveDialog(true)}
                variant="outline"
                className="flex-1"
              >
                <CalendarDays className="h-4 w-4 mr-2" />
                Reserve
              </Button>
            </>
          )}

          {table.status === "occupied" && (
            <>
              <Button 
                onClick={() => setShowOrderDialog(true)}
                className="flex-1"
              >
                <ShoppingCart className="h-4 w-4 mr-2" />
                Order
              </Button>
              <Button 
                onClick={() => onPauseSession(table.id)}
                variant="outline"
              >
                <Pause className="h-4 w-4" />
              </Button>
              <Button 
                onClick={() => setShowTransferDialog(true)}
                variant="outline"
              >
                <ArrowRightLeft className="h-4 w-4" />
              </Button>
              <Button 
                onClick={() => onEndSession(table.id)}
                variant="destructive"
              >
                <Square className="h-4 w-4" />
              </Button>
            </>
          )}

          {table.status === "paused" && (
            <>
              <Button 
                onClick={() => onResumeSession(table.id)}
                className="flex-1"
              >
                <Play className="h-4 w-4 mr-2" />
                Resume
              </Button>
              <Button 
                onClick={() => onEndSession(table.id)}
                variant="destructive"
              >
                <Square className="h-4 w-4" />
              </Button>
            </>
          )}

          {table.status === "reserved" && table.reservation && (
            <Button 
              onClick={() => onCancelReservation(table.id)}
              variant="destructive"
              className="flex-1"
            >
              Cancel Reservation
            </Button>
          )}
        </div>
      </CardContent>

      {/* Dialogs */}
      <CustomerCreationDialog
        open={showCustomerDialog}
        onOpenChange={setShowCustomerDialog}
        onCustomerCreated={handleStartSession}
        onStartWithoutCustomer={() => handleStartSession()}
      />

      <OrderDialog
        open={showOrderDialog}
        onOpenChange={setShowOrderDialog}
        tableId={table.id}
        customer={table.currentSession}
      />

      <TransferTableDialog
        open={showTransferDialog}
        onOpenChange={setShowTransferDialog}
        fromTable={table}
        availableTables={availableTables}
        onTransfer={handleTransfer}
      />

      <ReserveTableDialog
        open={showReserveDialog}
        onOpenChange={setShowReserveDialog}
        table={table}
        onReserve={handleReserve}
      />
    </Card>
  )
}
