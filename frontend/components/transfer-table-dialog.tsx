"use client"

import * as React from "react"
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { ArrowRightLeft, AlertCircle } from "lucide-react"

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
}

interface TransferTableDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  fromTable: Table | null
  availableTables: Table[]
  onTransfer: (toTableId: number) => void
}

export function TransferTableDialog({
  open,
  onOpenChange,
  fromTable,
  availableTables,
  onTransfer
}: TransferTableDialogProps) {
  const [selectedTableId, setSelectedTableId] = React.useState<number | null>(null)

  const handleTransfer = () => {
    if (selectedTableId) {
      onTransfer(selectedTableId)
      setSelectedTableId(null)
    }
  }

  // Don't render if fromTable is null
  if (!fromTable) {
    return null
  }

  const availableTablesForTransfer = availableTables.filter(table => 
    table.id !== fromTable.id && table.status === "available"
  )

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[600px]">
        <DialogHeader>
          <DialogTitle>Transfer Table</DialogTitle>
          <DialogDescription>
            Transfer customer from {fromTable.name} to another available table
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4">
          {/* Current Table Info */}
          <Card className="border-primary/20 bg-primary/5">
            <CardHeader className="pb-3">
              <CardTitle className="text-lg">From: {fromTable.name}</CardTitle>
              <CardDescription>{fromTable.location}</CardDescription>
            </CardHeader>
            <CardContent>
              {fromTable.currentSession?.customerName && (
                <div className="space-y-2">
                  <div className="flex items-center gap-2">
                    <span className="font-medium">Customer:</span>
                    <span>{fromTable.currentSession.customerName}</span>
                    {fromTable.currentSession.membershipPlan && (
                      <Badge variant="secondary">{fromTable.currentSession.membershipPlan}</Badge>
                    )}
                  </div>
                  <div className="text-sm text-muted-foreground">
                    Session started: {new Date(fromTable.currentSession.startTime).toLocaleTimeString()}
                  </div>
                </div>
              )}
            </CardContent>
          </Card>

          {/* Available Tables */}
          <div className="space-y-3">
            <h3 className="font-semibold">Select Destination Table</h3>
            
            {availableTablesForTransfer.length === 0 ? (
              <div className="text-center py-8 text-muted-foreground">
                <AlertCircle className="h-8 w-8 mx-auto mb-2" />
                <p>No available tables for transfer</p>
              </div>
            ) : (
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                {availableTablesForTransfer.map(table => (
                  <Card
                    key={table.id}
                    className={`cursor-pointer transition-colors ${
                      selectedTableId === table.id
                        ? "border-primary bg-primary/5"
                        : "hover:border-primary/50"
                    }`}
                    onClick={() => setSelectedTableId(table.id)}
                  >
                    <CardContent className="p-4">
                      <div className="flex items-center justify-between">
                        <div>
                          <div className="font-medium">{table.name}</div>
                          <div className="text-sm text-muted-foreground">{table.location}</div>
                          <div className="text-sm font-medium text-primary">
                            ${table.hourlyRate}/hour
                          </div>
                        </div>
                        <Badge className="bg-green-500">Available</Badge>
                      </div>
                    </CardContent>
                  </Card>
                ))}
              </div>
            )}
          </div>

          {/* Action Buttons */}
          <div className="flex gap-2 pt-4">
            <Button
              variant="outline"
              onClick={() => onOpenChange(false)}
              className="flex-1"
            >
              Cancel
            </Button>
            <Button
              onClick={handleTransfer}
              disabled={!selectedTableId || availableTablesForTransfer.length === 0}
              className="flex-1"
            >
              <ArrowRightLeft className="h-4 w-4 mr-2" />
              Transfer
            </Button>
          </div>
        </div>
      </DialogContent>
    </Dialog>
  )
}
