export class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
  ) {
    super(message)
  }
}

/** Calls the backend; a Blob is sent as it is, anything else as JSON. Throws ApiError with a message that can be shown to the user. */
export async function api<T = void>(path: string, method: "GET" | "POST" | "PUT" | "DELETE" = "GET", body?: unknown): Promise<T> {
  const file = body instanceof Blob
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      credentials: "same-origin",
      headers: body === undefined ? undefined : { "Content-Type": file ? "application/octet-stream" : "application/json" },
      body: body === undefined ? undefined : file ? body : JSON.stringify(body),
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

export const byMinute = 1
export const byFrame = 2

export interface RateTerms {
  chargeBy: number // 1 = minute, 2 = frame
  ratePerFrame: number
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

/** What was played before the game moved to a table with another rate. */
export interface SessionPart {
  sessionPartId: number
  tableLabel: string
  chargeBy: number
  ratePerMinute: number
  ratePerFrame: number
  frames: number
  playedMinutes: number
  amount: number
  endTime: string
}

/** What a membership plan takes off a bill. */
export interface DiscountTerms {
  discountType: number // 1 = percent, 2 = amount
  discountValue: number
  discountScope: number // 1 = table time, 2 = and food, 3 = and goods
}

export interface Member extends DiscountTerms {
  customerId: number
  customerCode: string
  fullName: string
  planName: string | null
}

export interface CustomerRow {
  customerId: number
  customerCode: string
  fullName: string
  mobile: string | null
  kycStatus: number // 1 = not submitted, 2 = waiting for a check, 3 = approved, 4 = refused
  planName: string | null
  endDate: string | null
  feeUnpaid: boolean
}

export interface Address {
  province: string | null
  district: string | null
  municipality: string | null
  wardNo: number | null
  street: string | null
}

export interface IdDocument {
  documentId: number
  documentType: number
  documentNumber: string
  issuedPlace: string | null
  issuedDate: string | null
  expiryDate: string | null
  fileCount: number
  /** empty for people who may not see them */
  files: { documentFileId: number; contentType: string }[]
}

export interface CustomerDetails {
  customerId: number
  customerCode: string
  fullName: string
  mobile: string | null
  email: string | null
  dateOfBirth: string | null
  gender: number | null
  occupation: string | null
  emergencyContactName: string | null
  emergencyContactMobile: string | null
  notes: string | null
  kycStatus: number
  kycRejectReason: string | null
  kycVerifiedDate: string | null
  createdDate: string
  currentAddress: Address | null
  permanentAddress: Address | null
  documents: IdDocument[]
  /** with the plan that gives a discount right now */
  member: Member | null
  memberships: {
    customerMembershipId: number
    planId: number
    planName: string
    startDate: string
    endDate: string | null
    feeCharged: number
    unpaidInvoiceId: number | null
    status: number // 1 = active, 2 = over, 3 = ended by staff, 4 = replaced by another
  }[]
  games: number
  bills: { invoiceId: number; invoiceNumber: string; invoiceDate: string; totalAmount: number; discountTotal: number; status: number }[]
}

export interface Plan extends DiscountTerms {
  planId: number
  planName: string
  membershipGroupId: number // 1 = customers, 2 = employees
  validityDays: number | null
  fee: number
  requiresKyc: boolean
  members: number
}

export interface StockItem {
  itemId: number
  itemName: string
  categoryName: string
  itemType: number
  inStock: number
  reorderLevel: number
  lastCost: number | null
  isLow: boolean
}

export interface StockOverview {
  items: StockItem[]
  suppliers: string[]
  purchases: { purchaseOrderId: number; purchaseOrderNumber: string; orderDate: string; supplierName: string; notes: string | null; totalAmount: number; lines: { itemName: string; quantity: number; unitCost: number }[] }[]
}

export interface MenuItem {
  itemId: number
  categoryId: number
  itemName: string
  description: string | null
  sellingPrice: number
  isAvailable: boolean
  /** only in the setup */
  isStockTracked?: boolean
  reorderLevel?: number
  /** only for staff; null = not counted */
  inStock?: number | null
}

export interface MenuCategory {
  categoryId: number
  /** 1 = food and drinks, 2 = goods for sale, 3 = the club's own things; not sent to customers */
  itemType?: number
  categoryName: string
  items: MenuItem[]
}

interface Order {
  orderId: number
  orderNumber: string
  status: number // 1 = new, 2 = preparing, 3 = ready, 4 = served, 5 = cancelled
  createdDate: string
  notes: string | null
  total: number
  billed: boolean
  lines: { itemName: string; quantity: number; unitPrice: number; total: number }[]
}

export interface BoardOrder extends Order {
  sessionId: number | null
  tableLabel: string | null
  guestName: string | null
}

export interface GuestOrder extends Order {
  paid: boolean
  cancelReason: string | null
}

export interface BoardSession extends RateTerms {
  tableRateId: number | null
  frames: number
  parts: SessionPart[]
  ordersTotal: number
  sessionId: number
  sessionCode: string
  guestName: string | null
  startTime: string
  stopRequestedAt: string | null
  estimatedCharge: number
  estimatedDiscount: number
  member: Member | null
  /** the number a customer typed to say they are a member */
  memberClaim: string | null
  hasPhone: boolean
}

export interface BoardTable extends RateTerms {
  tableId: number
  tableNumber: string
  label: string
  status: number // 1 = in service, 2 = maintenance, 3 = out of order
  rateName: string
  tableRateId: number
  session: BoardSession | null
  requests: { requestId: number; guestName: string | null; createdDate: string; expiresAt: string; reservationId: number | null }[]
  /** the next one within 12 hours; isDue = the table is kept free for it now */
  reservation: { reservationId: number; guestName: string | null; startTime: string; endTime: string; isDue: boolean; isLate: boolean } | null
  help: { helpRequestId: number; createdDate: string } | null
}

export interface BoardWaiting {
  waitingId: number
  guestName: string
  createdDate: string
  /** waits only for this table, null = any */
  tableId: number | null
  tableLabel: string | null
  invitedTableId: number | null
  invitedTableLabel: string | null
  expiresAt: string | null
  accepted: boolean
  hasPhone: boolean
}

export interface Reservation {
  reservationId: number
  reservationCode: string
  tableId: number
  tableLabel: string
  guestName: string | null
  member: Member | null
  mobile: string | null
  notes: string | null
  startTime: string
  endTime: string
  status: number // 1 = reserved, 2 = arrived, 3 = cancelled, 4 = did not come
  cancelReason: string | null
}

export interface Board {
  serverTime: string
  tables: BoardTable[]
  /** still to be served or billed; empty for people who may not see orders */
  orders: BoardOrder[]
  /** the waiting list, the next person first */
  waiting: BoardWaiting[]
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
  discounts: { label: string; amount: number }[]
  isMembershipFee: boolean
  /** only for staff */
  member: Member | null
  extraDiscount: { type: number; value: number; reason: string } | null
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
  frames: number
  parts: SessionPart[]
  ordersTotal: number
  chargeBlockMinutes: number
  estimatedCharge: number | null
  estimatedDiscount: number
  member: Omit<Member, "customerId" | "customerCode"> | null
  claimedMember: boolean
  tableLabel: string | null
  reservedFrom: string | null
}

export interface GuestWaiting {
  waitingId: number
  status: number // 1 = waiting, 2 = invited, 5 = removed by staff, 6 = did not come in time
  guestName: string
  ahead: number
  expiresAt: string | null
  tableLabel: string | null
  invitedTableLabel: string | null
}

export interface GuestView {
  serverTime: string
  club: { name: string | null; currency: string | null; timeZone: string | null }
  table: RateTerms & { label: string; state: "available" | "occupied" | "held" | "reserved" | "waitingList" | "outOfService"; reservedFrom: string | null }
  waitingCount: number
  waiting: GuestWaiting | null
  request: { requestId: number; status: number; decisionReason: string | null; expiresAt: string; reservationId: number | null; tableLabel: string | null } | null
  session: GuestSession | null
  invoice: InvoiceDetails | null
  orders: GuestOrder[]
  hasMenu: boolean
}

export const paymentMethods: Record<number, string> = { 1: "Cash", 2: "Card", 3: "Wallet / QR", 4: "Bank transfer" }
export const invoiceStatuses: Record<number, string> = { 1: "Unpaid", 2: "Partly paid", 3: "Paid", 4: "Cancelled" }
