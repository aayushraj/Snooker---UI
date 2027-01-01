export class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
  ) {
    super(message)
  }
}

/** Calls the backend. Throws ApiError with a message that can be shown to the user. */
export async function api<T = void>(path: string, method: "GET" | "POST" | "PUT" | "DELETE" = "GET", body?: unknown): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      credentials: "same-origin",
      headers: body === undefined ? undefined : { "Content-Type": "application/json" },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, "No connection. Check the network and try again.")
  }
  const text = await response.text()
  let data: unknown
  try {
    data = text ? JSON.parse(text) : undefined
  } catch {
    data = undefined
  }
  if (!response.ok) {
    const fallback = response.status === 401 ? "Please log in." : response.status === 403 ? "You are not allowed to do this." : "Something went wrong. Please try again."
    throw new ApiError(response.status, (data as { message?: string })?.message ?? fallback)
  }
  return data as T
}

export const post = <T = void>(path: string, body: unknown = {}) => api<T>(path, "POST", body)

export interface RateTerms {
  ratePerMinute: number
  minimumType: number // 1 = time, 2 = amount
  minimumMinutes: number
  minimumAmount: number
}

export interface Me {
  username: string
  fullName: string
  roles: string[]
  mustChangePassword: boolean
  permissions: string[]
}

export interface ClubInfo {
  name: string | null
  currency: string | null
  timeZone: string | null
  publicUrl: string | null
}

export interface BoardSession {
  sessionId: number
  sessionCode: string
  guestName: string | null
  startTime: string
  stopRequestedAt: string | null
  ratePerMinute: number
  estimatedCharge: number
  hasPhone: boolean
}

export interface BoardTable extends RateTerms {
  tableId: number
  tableNumber: string
  label: string
  status: number // 1 = in service, 2 = maintenance, 3 = out of order
  rateName: string
  session: BoardSession | null
  requests: { requestId: number; guestName: string | null; createdDate: string; expiresAt: string }[]
  help: { helpRequestId: number; createdDate: string } | null
}

export interface Board {
  serverTime: string
  tables: BoardTable[]
}

export interface InvoiceSummary {
  invoiceId: number
  invoiceNumber: string
  invoiceDate: string
  customerName: string
  tableLabel: string | null
  status: number // 1 = unpaid, 2 = partly paid, 3 = paid, 4 = cancelled
  totalAmount: number
  paidAmount: number
  due: number
}

export interface InvoiceDetails extends InvoiceSummary {
  subTotal: number
  discountTotal: number
  taxRate: number
  taxAmount: number
  roundOff: number
  lines: { description: string; quantity: number; unitPrice: number; lineTotal: number; discountAmount: number }[]
  payments: { paymentMethod: number; amount: number; referenceNumber: string | null; paidAt: string }[]
  club: { name: string | null; address: string | null; panVat: string | null }
}

export interface GuestSession extends RateTerms {
  sessionId: number
  status: number // 1 = running, 2 = stopped, 3 = completed, 4 = cancelled
  startTime: string
  endTime: string | null
  stopRequestedAt: string | null
  guestName: string | null
  chargeBlockMinutes: number
  estimatedCharge: number | null
  tableLabel: string | null
}

export interface GuestView {
  serverTime: string
  club: { name: string | null; currency: string | null; timeZone: string | null }
  table: RateTerms & { label: string; state: "available" | "occupied" | "outOfService" }
  request: { requestId: number; status: number; decisionReason: string | null; expiresAt: string; tableLabel: string | null } | null
  session: GuestSession | null
  invoice: InvoiceDetails | null
}

export const paymentMethods: Record<number, string> = { 1: "Cash", 2: "Card", 3: "Wallet / QR", 4: "Bank transfer" }
export const invoiceStatuses: Record<number, string> = { 1: "Unpaid", 2: "Partly paid", 3: "Paid", 4: "Cancelled" }
