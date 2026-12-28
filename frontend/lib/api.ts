export type SessionPayload = {
  customerId?: number | null
  customerName?: string | null
  customerPhone?: string | null
  membershipPlan?: string | null
}

export type ReservationPayload = {
  customerName: string
  customerPhone: string
  reservationTime: string
  duration: number
}

export type OrderPayload = {
  tableId?: number | null
  customerId?: number | null
  customerName?: string | null
  items: string // JSON string for backward compatibility
  total: number
  status?: string
  orderType?: string
}
export interface CustomerMembership {
  id: number;
  customerId: number;
  membershipPlanId: number;
  startDate: string;
  expiryDate: string;
  isActive: boolean;
  currentTierId?: number;
  gamesPlayed: number;
}

const API_URL = process.env.NEXT_PUBLIC_API_URL?.replace(/\/$/, "") || "http://localhost:5000"

async function http<T>(path: string, options?: RequestInit): Promise<T> {
  const res = await fetch(`${API_URL}${path}`, {
    headers: { "Content-Type": "application/json" },
    ...options,
  })
  if (!res.ok) {
    const text = await res.text().catch(() => "")
    throw new Error(text || `Request failed: ${res.status}`)
  }
  if (res.status === 204) return undefined as unknown as T
  return (await res.json()) as T
}

// Tables
export const getTables = () => http<any[]>("/api/tables")
export const startSession = (tableId: number, payload: SessionPayload) =>
  http(`/api/tables/${tableId}/start-session`, { method: "POST", body: JSON.stringify(payload) })
export const endSession = (tableId: number) =>
  http(`/api/tables/${tableId}/end-session`, { method: "POST" })
export const pauseSession = (tableId: number) =>
  http(`/api/tables/${tableId}/pause-session`, { method: "POST" })
export const resumeSession = (tableId: number) =>
  http(`/api/tables/${tableId}/resume-session`, { method: "POST" })
export const transferSession = (fromTableId: number, toTableId: number) =>
  http(`/api/tables/transfer-session`, {
    method: "POST",
    body: JSON.stringify({ fromTableId, toTableId }),
  })
export const reserveTable = (tableId: number, payload: ReservationPayload) =>
  http(`/api/tables/${tableId}/reserve`, { method: "POST", body: JSON.stringify(payload) })
export const cancelReservation = (tableId: number) =>
  http(`/api/tables/${tableId}/cancel-reservation`, { method: "POST" })

// Orders
export const createOrder = (payload: OrderPayload) =>
  http(`/api/orders`, { method: "POST", body: JSON.stringify({
    status: "pending",
    orderType: "table",
    ...payload,
  }) })

// Billing
export const generateBillForSession = (sessionId: number, paymentMethod: string) =>
  http(`/api/billing/generate/${sessionId}`, { method: "POST", body: JSON.stringify({ paymentMethod }) })
export const getPendingBillForSession = (sessionId: number) =>
  http(`/api/billing/session/${sessionId}/pending`)

//CustomerMembership
   // Add to api.ts
   export const getActiveMembership = (customerId: number) =>
    http<CustomerMembership>(`/api/customer-memberships/${customerId}/active`);

  export const upgradeTier = (customerId: number) =>
    http<CustomerMembership>(`/api/customer-memberships/${customerId}/upgrade`, {
      method: 'POST'
    });