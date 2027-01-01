"use client"

import * as React from "react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select"
import { User, Phone, Mail, Crown, Star, Gift, Plus, Edit, Trash2, Search } from "lucide-react"

interface Customer {
  id: number
  name: string
  phone: string
  email: string
  membershipPlan: string
  createdAt: string
  totalSessions: number
  totalSpent: number
}

interface CustomerManagementProps {
  customers: Customer[]
  onAddCustomer: (customer: Omit<Customer, 'id' | 'createdAt' | 'totalSessions' | 'totalSpent'>) => void
  onUpdateCustomer: (id: number, customer: Partial<Customer>) => void
  onDeleteCustomer: (id: number) => void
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

export function CustomerManagement({
  customers,
  onAddCustomer,
  onUpdateCustomer,
  onDeleteCustomer
}: CustomerManagementProps) {
  const [showAddDialog, setShowAddDialog] = React.useState(false)
  const [showEditDialog, setShowEditDialog] = React.useState(false)
  const [editingCustomer, setEditingCustomer] = React.useState<Customer | null>(null)
  const [searchTerm, setSearchTerm] = React.useState("")
  const [newCustomer, setNewCustomer] = React.useState({
    name: "",
    phone: "",
    email: "",
    membershipPlan: "walk-in"
  })

  const filteredCustomers = customers.filter(customer =>
    customer.name.toLowerCase().includes(searchTerm.toLowerCase()) ||
    customer.phone.includes(searchTerm) ||
    customer.email.toLowerCase().includes(searchTerm.toLowerCase())
  )

  const handleAddCustomer = (e: React.FormEvent) => {
    e.preventDefault()
    if (newCustomer.name.trim() && newCustomer.phone.trim()) {
      onAddCustomer(newCustomer)
      setNewCustomer({ name: "", phone: "", email: "", membershipPlan: "walk-in" })
      setShowAddDialog(false)
    }
  }

  const handleEditCustomer = (e: React.FormEvent) => {
    e.preventDefault()
    if (editingCustomer && editingCustomer.name.trim() && editingCustomer.phone.trim()) {
      onUpdateCustomer(editingCustomer.id, {
        name: editingCustomer.name,
        phone: editingCustomer.phone,
        email: editingCustomer.email,
        membershipPlan: editingCustomer.membershipPlan
      })
      setEditingCustomer(null)
      setShowEditDialog(false)
    }
  }

  const handleDeleteCustomer = (customerId: number) => {
    if (confirm("Are you sure you want to delete this customer?")) {
      onDeleteCustomer(customerId)
    }
  }

  const getMembershipPlan = (planId: string) => {
    return membershipPlans.find(plan => plan.id === planId) || membershipPlans[0]
  }

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex items-center justify-between">
        <div>
          <h2 className="text-2xl font-bold">Customer Management</h2>
          <p className="text-muted-foreground">Manage customer profiles and membership plans</p>
        </div>
        <Button onClick={() => setShowAddDialog(true)}>
          <Plus className="h-4 w-4 mr-2" />
          Add Customer
        </Button>
      </div>

      {/* Search */}
      <div className="relative">
        <Search className="absolute left-3 top-1/2 transform -translate-y-1/2 h-4 w-4 text-muted-foreground" />
        <Input
          placeholder="Search customers by name, phone, or email..."
          value={searchTerm}
          onChange={(e) => setSearchTerm(e.target.value)}
          className="pl-10"
        />
      </div>

      {/* Customer Grid */}
      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
        {filteredCustomers.map(customer => {
          const plan = getMembershipPlan(customer.membershipPlan)
          const Icon = plan.icon
          
          return (
            <Card key={customer.id} className="hover:shadow-md transition-shadow">
              <CardHeader className="pb-3">
                <div className="flex items-center justify-between">
                  <div className="flex items-center gap-2">
                    <Icon className={`h-5 w-5 ${plan.color} text-white rounded-full p-1`} />
                    <CardTitle className="text-lg">{customer.name}</CardTitle>
                  </div>
                  <Badge variant="secondary">{plan.discount}%</Badge>
                </div>
                <CardDescription>{plan.name} Member</CardDescription>
              </CardHeader>
              <CardContent className="space-y-3">
                <div className="space-y-2 text-sm">
                  <div className="flex items-center gap-2">
                    <Phone className="h-4 w-4 text-muted-foreground" />
                    <span>{customer.phone}</span>
                  </div>
                  {customer.email && (
                    <div className="flex items-center gap-2">
                      <Mail className="h-4 w-4 text-muted-foreground" />
                      <span>{customer.email}</span>
                    </div>
                  )}
                </div>

                <div className="flex items-center justify-between text-sm">
                  <span className="text-muted-foreground">Sessions:</span>
                  <span className="font-medium">{customer.totalSessions}</span>
                </div>
                <div className="flex items-center justify-between text-sm">
                  <span className="text-muted-foreground">Total Spent:</span>
                  <span className="font-medium">${customer.totalSpent.toFixed(2)}</span>
                </div>

                <div className="flex gap-2 pt-2">
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => {
                      setEditingCustomer(customer)
                      setShowEditDialog(true)
                    }}
                    className="flex-1"
                  >
                    <Edit className="h-4 w-4 mr-1" />
                    Edit
                  </Button>
                  <Button
                    size="sm"
                    variant="destructive"
                    onClick={() => handleDeleteCustomer(customer.id)}
                  >
                    <Trash2 className="h-4 w-4" />
                  </Button>
                </div>
              </CardContent>
            </Card>
          )
        })}
      </div>

      {filteredCustomers.length === 0 && (
        <div className="text-center py-12 text-muted-foreground">
          <User className="h-12 w-12 mx-auto mb-4" />
          <p>No customers found</p>
          {searchTerm && <p>Try adjusting your search terms</p>}
        </div>
      )}

      {/* Add Customer Dialog */}
      <Dialog open={showAddDialog} onOpenChange={setShowAddDialog}>
        <DialogContent className="sm:max-w-[500px]">
          <DialogHeader>
            <DialogTitle>Add New Customer</DialogTitle>
            <DialogDescription>
              Create a new customer profile with membership plan
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleAddCustomer} className="space-y-4">
            <div className="space-y-3">
              <div className="space-y-2">
                <Label htmlFor="name">Customer Name *</Label>
                <Input
                  id="name"
                  placeholder="Enter customer name"
                  value={newCustomer.name}
                  onChange={(e) => setNewCustomer({ ...newCustomer, name: e.target.value })}
                  required
                />
              </div>

              <div className="space-y-2">
                <Label htmlFor="phone">Phone Number *</Label>
                <Input
                  id="phone"
                  placeholder="Enter phone number"
                  value={newCustomer.phone}
                  onChange={(e) => setNewCustomer({ ...newCustomer, phone: e.target.value })}
                  required
                />
              </div>

              <div className="space-y-2">
                <Label htmlFor="email">Email (Optional)</Label>
                <Input
                  id="email"
                  type="email"
                  placeholder="Enter email address"
                  value={newCustomer.email}
                  onChange={(e) => setNewCustomer({ ...newCustomer, email: e.target.value })}
                />
              </div>
            </div>

            <div className="space-y-3">
              <Label>Membership Plan</Label>
              <div className="grid grid-cols-2 gap-2">
                {membershipPlans.map((plan) => {
                  const Icon = plan.icon
                  return (
                    <div
                      key={plan.id}
                      className={`p-3 border rounded-lg cursor-pointer transition-colors ${
                        newCustomer.membershipPlan === plan.id
                          ? "border-primary bg-primary/5"
                          : "border-border hover:border-primary/50"
                      }`}
                      onClick={() => setNewCustomer({ ...newCustomer, membershipPlan: plan.id })}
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

            <div className="flex gap-2 pt-4">
              <Button
                type="button"
                variant="outline"
                onClick={() => setShowAddDialog(false)}
                className="flex-1"
              >
                Cancel
              </Button>
              <Button
                type="submit"
                disabled={!newCustomer.name.trim() || !newCustomer.phone.trim()}
                className="flex-1"
              >
                Add Customer
              </Button>
            </div>
          </form>
        </DialogContent>
      </Dialog>

      {/* Edit Customer Dialog */}
      <Dialog open={showEditDialog} onOpenChange={setShowEditDialog}>
        <DialogContent className="sm:max-w-[500px]">
          <DialogHeader>
            <DialogTitle>Edit Customer</DialogTitle>
            <DialogDescription>
              Update customer information and membership plan
            </DialogDescription>
          </DialogHeader>

          {editingCustomer && (
            <form onSubmit={handleEditCustomer} className="space-y-4">
              <div className="space-y-3">
                <div className="space-y-2">
                  <Label htmlFor="edit-name">Customer Name *</Label>
                  <Input
                    id="edit-name"
                    placeholder="Enter customer name"
                    value={editingCustomer.name}
                    onChange={(e) => setEditingCustomer({ ...editingCustomer, name: e.target.value })}
                    required
                  />
                </div>

                <div className="space-y-2">
                  <Label htmlFor="edit-phone">Phone Number *</Label>
                  <Input
                    id="edit-phone"
                    placeholder="Enter phone number"
                    value={editingCustomer.phone}
                    onChange={(e) => setEditingCustomer({ ...editingCustomer, phone: e.target.value })}
                    required
                  />
                </div>

                <div className="space-y-2">
                  <Label htmlFor="edit-email">Email (Optional)</Label>
                  <Input
                    id="edit-email"
                    type="email"
                    placeholder="Enter email address"
                    value={editingCustomer.email}
                    onChange={(e) => setEditingCustomer({ ...editingCustomer, email: e.target.value })}
                  />
                </div>
              </div>

              <div className="space-y-3">
                <Label>Membership Plan</Label>
                <div className="grid grid-cols-2 gap-2">
                  {membershipPlans.map((plan) => {
                    const Icon = plan.icon
                    return (
                      <div
                        key={plan.id}
                        className={`p-3 border rounded-lg cursor-pointer transition-colors ${
                          editingCustomer.membershipPlan === plan.id
                            ? "border-primary bg-primary/5"
                            : "border-border hover:border-primary/50"
                        }`}
                        onClick={() => setEditingCustomer({ ...editingCustomer, membershipPlan: plan.id })}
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

              <div className="flex gap-2 pt-4">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setShowEditDialog(false)}
                  className="flex-1"
                >
                  Cancel
                </Button>
                <Button
                  type="submit"
                  disabled={!editingCustomer.name.trim() || !editingCustomer.phone.trim()}
                  className="flex-1"
                >
                  Update Customer
                </Button>
              </div>
            </form>
          )}
        </DialogContent>
      </Dialog>
    </div>
  )
}
