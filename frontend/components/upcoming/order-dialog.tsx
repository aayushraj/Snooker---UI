"use client"

import * as React from "react"
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Badge } from "@/components/ui/badge"
import { Card, CardContent } from "@/components/ui/card"
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { Plus, Minus, ShoppingCart, Coffee, Utensils, Wine, Cookie } from "lucide-react"

interface MenuItem {
  id: number
  name: string
  description: string
  price: number
  category: string
  available: boolean
}

interface OrderItem {
  menuItem: MenuItem
  quantity: number
}

interface OrderDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  tableId: number
  customer?: any
  /** Will be connected to the orders API in the food stage. */
  onSubmit: (order: object) => Promise<void>
}

const menuItems: MenuItem[] = [
  // Beverages
  { id: 1, name: "Coffee", description: "Fresh brewed coffee", price: 3.50, category: "beverages", available: true },
  { id: 2, name: "Tea", description: "Hot tea selection", price: 2.50, category: "beverages", available: true },
  { id: 3, name: "Soft Drink", description: "Coca Cola, Sprite, Fanta", price: 2.00, category: "beverages", available: true },
  { id: 4, name: "Juice", description: "Orange, Apple, Pineapple", price: 3.00, category: "beverages", available: true },
  
  // Snacks
  { id: 5, name: "Chips", description: "Potato chips", price: 1.50, category: "snacks", available: true },
  { id: 6, name: "Nuts", description: "Mixed nuts", price: 2.50, category: "snacks", available: true },
  { id: 7, name: "Popcorn", description: "Fresh popcorn", price: 2.00, category: "snacks", available: true },
  
  // Meals
  { id: 8, name: "Burger", description: "Beef burger with fries", price: 8.50, category: "meals", available: true },
  { id: 9, name: "Pizza", description: "Margherita pizza", price: 12.00, category: "meals", available: true },
  { id: 10, name: "Sandwich", description: "Chicken sandwich", price: 6.50, category: "meals", available: true },
  
  // Alcohol
  { id: 11, name: "Beer", description: "Local beer", price: 4.50, category: "alcohol", available: true },
  { id: 12, name: "Wine", description: "Red wine glass", price: 6.00, category: "alcohol", available: true },
  { id: 13, name: "Whiskey", description: "Premium whiskey", price: 8.00, category: "alcohol", available: true },
]

const categories = [
  { id: "beverages", name: "Beverages", icon: Coffee },
  { id: "snacks", name: "Snacks", icon: Cookie },
  { id: "meals", name: "Meals", icon: Utensils },
  { id: "alcohol", name: "Alcohol", icon: Wine },
]

export function OrderDialog({ open, onOpenChange, tableId, customer, onSubmit }: OrderDialogProps) {
  const [orderItems, setOrderItems] = React.useState<OrderItem[]>([])
  const [activeCategory, setActiveCategory] = React.useState("beverages")
  const [submitting, setSubmitting] = React.useState(false)

  const addToOrder = (menuItem: MenuItem) => {
    setOrderItems(prev => {
      const existing = prev.find(item => item.menuItem.id === menuItem.id)
      if (existing) {
        return prev.map(item =>
          item.menuItem.id === menuItem.id
            ? { ...item, quantity: item.quantity + 1 }
            : item
        )
      }
      return [...prev, { menuItem, quantity: 1 }]
    })
  }

  const removeFromOrder = (menuItemId: number) => {
    setOrderItems(prev => {
      const existing = prev.find(item => item.menuItem.id === menuItemId)
      if (existing && existing.quantity > 1) {
        return prev.map(item =>
          item.menuItem.id === menuItemId
            ? { ...item, quantity: item.quantity - 1 }
            : item
        )
      }
      return prev.filter(item => item.menuItem.id !== menuItemId)
    })
  }

  const getTotalAmount = () => {
    const subtotal = orderItems.reduce((sum, item) => sum + (item.menuItem.price * item.quantity), 0)
    const discount = customer?.membershipPlan ? getDiscountRate(customer.membershipPlan) : 0
    const discountAmount = subtotal * (discount / 100)
    return {
      subtotal,
      discount: discountAmount,
      total: subtotal - discountAmount
    }
  }

  const getDiscountRate = (membershipPlan: string) => {
    switch (membershipPlan) {
      case "Basic": return 5
      case "Premium": return 15
      case "VIP": return 25
      case "basic": return 5
      case "premium": return 15
      case "vip": return 25
      default: return 0
    }
  }

  const handlePlaceOrder = async () => {
    setSubmitting(true)
    try {
      // The backend accepts Items as JSON string for compatibility; include minimal structure
      await onSubmit({
        tableId: tableId || undefined,
        customerId: undefined,
        customerName: customer?.customerName ?? "Walk-in Customer",
        items: JSON.stringify(orderItems.map(o => ({ id: o.menuItem.id, name: o.menuItem.name, qty: o.quantity, price: o.menuItem.price }))),
        total: Number(getTotalAmount().total.toFixed(2)),
        orderType: tableId ? "table" : "takeaway",
      })
    } catch (e) {
      // noop for now; could show toast
    } finally {
      setSubmitting(false)
      setOrderItems([])
      onOpenChange(false)
    }
  }

  const filteredItems = menuItems.filter(item => item.category === activeCategory)

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[800px] max-h-[80vh] overflow-hidden">
        <DialogHeader>
          <DialogTitle>Place Order - Table {tableId}</DialogTitle>
          <DialogDescription>
            Select items from the menu to add to your order
          </DialogDescription>
        </DialogHeader>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-4 h-[600px]">
          {/* Menu Section */}
          <div className="md:col-span-2 space-y-4 overflow-y-auto">
            <Tabs value={activeCategory} onValueChange={setActiveCategory}>
              <TabsList className="grid w-full grid-cols-4">
                {categories.map(category => {
                  const Icon = category.icon
                  return (
                    <TabsTrigger key={category.id} value={category.id} className="flex items-center gap-2">
                      <Icon className="h-4 w-4" />
                      {category.name}
                    </TabsTrigger>
                  )
                })}
              </TabsList>

              {categories.map(category => (
                <TabsContent key={category.id} value={category.id} className="space-y-2">
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                    {filteredItems.map(item => (
                      <Card key={item.id} className="cursor-pointer hover:border-primary/50 transition-colors">
                        <CardContent className="p-3">
                          <div className="flex items-center justify-between">
                            <div className="flex-1">
                              <div className="font-medium">{item.name}</div>
                              <div className="text-sm text-muted-foreground">{item.description}</div>
                              <div className="text-sm font-medium text-primary">${item.price.toFixed(2)}</div>
                            </div>
                            <Button
                              size="sm"
                              onClick={() => addToOrder(item)}
                              disabled={!item.available}
                            >
                              <Plus className="h-4 w-4" />
                            </Button>
                          </div>
                        </CardContent>
                      </Card>
                    ))}
                  </div>
                </TabsContent>
              ))}
            </Tabs>
          </div>

          {/* Order Summary */}
          <div className="space-y-4 border-l pl-4">
            <div className="flex items-center gap-2">
              <ShoppingCart className="h-5 w-5" />
              <h3 className="font-semibold">Order Summary</h3>
            </div>

            {orderItems.length === 0 ? (
              <div className="text-center text-muted-foreground py-8">
                No items in order
              </div>
            ) : (
              <div className="space-y-3">
                {orderItems.map(item => (
                  <div key={item.menuItem.id} className="flex items-center justify-between p-2 border rounded">
                    <div className="flex-1">
                      <div className="font-medium">{item.menuItem.name}</div>
                      <div className="text-sm text-muted-foreground">
                        ${item.menuItem.price.toFixed(2)} × {item.quantity}
                      </div>
                    </div>
                    <div className="flex items-center gap-2">
                      <span className="font-medium">
                        ${(item.menuItem.price * item.quantity).toFixed(2)}
                      </span>
                      <Button
                        size="sm"
                        variant="outline"
                        onClick={() => removeFromOrder(item.menuItem.id)}
                      >
                        <Minus className="h-4 w-4" />
                      </Button>
                    </div>
                  </div>
                ))}

                <div className="border-t pt-3 space-y-2">
                  <div className="flex justify-between">
                    <span>Subtotal:</span>
                    <span>${getTotalAmount().subtotal.toFixed(2)}</span>
                  </div>
                  {customer?.membershipPlan && getDiscountRate(customer.membershipPlan) > 0 && (
                    <div className="flex justify-between text-green-600">
                      <span>Discount ({getDiscountRate(customer.membershipPlan)}%):</span>
                      <span>-${getTotalAmount().discount.toFixed(2)}</span>
                    </div>
                  )}
                  <div className="flex justify-between font-bold text-lg">
                    <span>Total:</span>
                    <span>${getTotalAmount().total.toFixed(2)}</span>
                  </div>
                </div>

                <Button 
                  onClick={handlePlaceOrder}
                  className="w-full"
                  disabled={orderItems.length === 0 || submitting}
                >
                  {submitting ? "Placing..." : "Place Order"}
                </Button>
              </div>
            )}
          </div>
        </div>
      </DialogContent>
    </Dialog>
  )
}
