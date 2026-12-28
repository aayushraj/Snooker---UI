"use client"

import * as React from "react"
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select"
import { Badge } from "@/components/ui/badge"
import { User, Phone, Mail, Crown, Star, Gift } from "lucide-react"

interface Customer {
  name: string
  phone: string
  email: string
  membershipPlan: string
}

interface CustomerCreationDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  onCustomerCreated: (customer?: Customer) => void
  onStartWithoutCustomer: () => void
}

const membershipPlans = [
  {
    id: "walk-in",
    name: "Walk-in",
    discount: 0,
    description: "No membership",
    icon: User,
    color: "bg-gray-500"
  },
  {
    id: "basic",
    name: "Basic",
    discount: 5,
    description: "5% discount on all services",
    icon: Star,
    color: "bg-blue-500"
  },
  {
    id: "premium",
    name: "Premium",
    discount: 10,
    description: "10% discount + priority booking",
    icon: Crown,
    color: "bg-purple-500"
  },
  {
    id: "vip",
    name: "VIP",
    discount: 15,
    description: "15% discount + exclusive benefits",
    icon: Gift,
    color: "bg-yellow-500"
  }
]

export function CustomerCreationDialog({
  open,
  onOpenChange,
  onCustomerCreated,
  onStartWithoutCustomer
}: CustomerCreationDialogProps) {
  const [customer, setCustomer] = React.useState<Customer>({
    name: "",
    phone: "",
    email: "",
    membershipPlan: "walk-in"
  })

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    if (customer.name.trim()) {
      onCustomerCreated(customer)
      setCustomer({
        name: "",
        phone: "",
        email: "",
        membershipPlan: "walk-in"
      })
    }
  }

  const handleStartWithoutCustomer = () => {
    onStartWithoutCustomer()
    setCustomer({
      name: "",
      phone: "",
      email: "",
      membershipPlan: "walk-in"
    })
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[500px]">
        <DialogHeader>
          <DialogTitle>Start Session</DialogTitle>
          <DialogDescription>
            Create a customer profile or start without customer details
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="space-y-4">
          {/* Customer Details */}
          <div className="space-y-3">
            <div className="space-y-2">
              <Label htmlFor="name">Customer Name</Label>
              <Input
                id="name"
                placeholder="Enter customer name"
                value={customer.name}
                onChange={(e) => setCustomer({ ...customer, name: e.target.value })}
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="phone">Phone Number</Label>
              <Input
                id="phone"
                placeholder="Enter phone number"
                value={customer.phone}
                onChange={(e) => setCustomer({ ...customer, phone: e.target.value })}
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="email">Email (Optional)</Label>
              <Input
                id="email"
                type="email"
                placeholder="Enter email address"
                value={customer.email}
                onChange={(e) => setCustomer({ ...customer, email: e.target.value })}
              />
            </div>
          </div>

          {/* Membership Plans */}
          <div className="space-y-3">
            <Label>Membership Plan</Label>
            <div className="grid grid-cols-2 gap-2">
              {membershipPlans.map((plan) => {
                const Icon = plan.icon
                return (
                  <div
                    key={plan.id}
                    className={`p-3 border rounded-lg cursor-pointer transition-colors ${
                      customer.membershipPlan === plan.id
                        ? "border-primary bg-primary/5"
                        : "border-border hover:border-primary/50"
                    }`}
                    onClick={() => setCustomer({ ...customer, membershipPlan: plan.id })}
                  >
                    <div className="flex items-center space-x-2">
                      <Icon className={`h-4 w-4 ${plan.color} text-white rounded-full p-0.5`} />
                      <div className="flex-1">
                        <div className="font-medium text-sm">{plan.name}</div>
                        <div className="text-xs text-muted-foreground">{plan.description}</div>
                      </div>
                      <Badge variant="secondary">{plan.discount}%</Badge>
                    </div>
                  </div>
                )
              })}
            </div>
          </div>

          {/* Action Buttons */}
          <div className="flex gap-2 pt-4">
            <Button
              type="button"
              variant="outline"
              onClick={handleStartWithoutCustomer}
              className="flex-1"
            >
              Start Without Customer
            </Button>
            <Button
              type="submit"
              disabled={!customer.name.trim()}
              className="flex-1"
            >
              Start Session
            </Button>
          </div>
        </form>
      </DialogContent>
    </Dialog>
  )
}
