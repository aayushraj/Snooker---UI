"use client"

import * as React from "react"
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { CalendarDays, Clock, User, Phone } from "lucide-react"

interface Table {
  id: number
  name: string
  status: "available" | "occupied" | "paused" | "reserved"
  location: string
  hourlyRate: number
}

interface Reservation {
  customerName: string
  customerPhone: string
  reservationTime: string
  duration: number
}

interface ReserveTableDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  table: Table | null
  onReserve: (reservation: Reservation) => void
}

export function ReserveTableDialog({
  open,
  onOpenChange,
  table,
  onReserve
}: ReserveTableDialogProps) {
  const [reservation, setReservation] = React.useState<Reservation>({
    customerName: "",
    customerPhone: "",
    reservationTime: "",
    duration: 2
  })

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    if (reservation.customerName.trim() && reservation.customerPhone.trim() && reservation.reservationTime) {
      onReserve(reservation)
      setReservation({
        customerName: "",
        customerPhone: "",
        reservationTime: "",
        duration: 2
      })
    }
  }

  const getMinDateTime = () => {
    const now = new Date()
    now.setMinutes(now.getMinutes() + 30) // Minimum 30 minutes from now
    return now.toISOString().slice(0, 16)
  }

  const getMaxDateTime = () => {
    const max = new Date()
    max.setDate(max.getDate() + 7) // Maximum 7 days from now
    return max.toISOString().slice(0, 16)
  }

  // Don't render if table is null
  if (!table) {
    return null
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[500px]">
        <DialogHeader>
          <DialogTitle>Reserve Table</DialogTitle>
          <DialogDescription>
            Book {table.name} for a future time slot
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="space-y-4">
          {/* Table Info */}
          <Card className="border-primary/20 bg-primary/5">
            <CardHeader className="pb-3">
              <CardTitle className="text-lg">{table.name}</CardTitle>
              <CardDescription>{table.location}</CardDescription>
            </CardHeader>
            <CardContent>
              <div className="flex items-center justify-between">
                <span className="text-sm text-muted-foreground">Rate:</span>
                <Badge variant="secondary">${table.hourlyRate}/hour</Badge>
              </div>
            </CardContent>
          </Card>

          {/* Customer Details */}
          <div className="space-y-3">
            <div className="space-y-2">
              <Label htmlFor="customerName">Customer Name *</Label>
              <Input
                id="customerName"
                placeholder="Enter customer name"
                value={reservation.customerName}
                onChange={(e) => setReservation({ ...reservation, customerName: e.target.value })}
                required
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="customerPhone">Phone Number *</Label>
              <Input
                id="customerPhone"
                placeholder="Enter phone number"
                value={reservation.customerPhone}
                onChange={(e) => setReservation({ ...reservation, customerPhone: e.target.value })}
                required
              />
            </div>
          </div>

          {/* Reservation Details */}
          <div className="space-y-3">
            <div className="space-y-2">
              <Label htmlFor="reservationTime">Reservation Time *</Label>
              <Input
                id="reservationTime"
                type="datetime-local"
                min={getMinDateTime()}
                max={getMaxDateTime()}
                value={reservation.reservationTime}
                onChange={(e) => setReservation({ ...reservation, reservationTime: e.target.value })}
                required
              />
              <div className="text-xs text-muted-foreground">
                Minimum 30 minutes from now, maximum 7 days in advance
              </div>
            </div>

            <div className="space-y-2">
              <Label htmlFor="duration">Duration (hours)</Label>
              <select
                id="duration"
                className="w-full px-3 py-2 border border-input rounded-md bg-background"
                value={reservation.duration}
                onChange={(e) => setReservation({ ...reservation, duration: parseInt(e.target.value) })}
              >
                <option value={1}>1 hour</option>
                <option value={2}>2 hours</option>
                <option value={3}>3 hours</option>
                <option value={4}>4 hours</option>
                <option value={5}>5 hours</option>
                <option value={6}>6 hours</option>
              </select>
            </div>
          </div>

          {/* Reservation Summary */}
          {reservation.reservationTime && (
            <Card className="border-green-200 bg-green-50">
              <CardContent className="p-4">
                <div className="space-y-2">
                  <div className="flex items-center gap-2">
                    <CalendarDays className="h-4 w-4 text-green-600" />
                    <span className="font-medium">Reservation Summary</span>
                  </div>
                  <div className="text-sm space-y-1">
                    <div>
                      <span className="font-medium">Date:</span>{" "}
                      {new Date(reservation.reservationTime).toLocaleDateString()}
                    </div>
                    <div>
                      <span className="font-medium">Time:</span>{" "}
                      {new Date(reservation.reservationTime).toLocaleTimeString()}
                    </div>
                    <div>
                      <span className="font-medium">Duration:</span> {reservation.duration} hours
                    </div>
                    <div>
                      <span className="font-medium">Total Cost:</span> ${(table.hourlyRate * reservation.duration).toFixed(2)}
                    </div>
                  </div>
                </div>
              </CardContent>
            </Card>
          )}

          {/* Action Buttons */}
          <div className="flex gap-2 pt-4">
            <Button
              type="button"
              variant="outline"
              onClick={() => onOpenChange(false)}
              className="flex-1"
            >
              Cancel
            </Button>
            <Button
              type="submit"
              disabled={!reservation.customerName.trim() || !reservation.customerPhone.trim() || !reservation.reservationTime}
              className="flex-1"
            >
              <CalendarDays className="h-4 w-4 mr-2" />
              Reserve Table
            </Button>
          </div>
        </form>
      </DialogContent>
    </Dialog>
  )
}
