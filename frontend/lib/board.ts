import type { Board, BoardTable } from "@/lib/api"
import { clockTime } from "@/lib/format"

/** Things waiting for a staff member, oldest first. The key is unique, so each is announced once. Without a table it is an order. */
export const waiting = (board: Board | null) => [...atTables(board), ...nextInLine(board), ...newOrders(board)].sort((a, b) => Date.parse(a.at) - Date.parse(b.at))

export const atTables = (board: Board | null) =>
  (board?.tables ?? []).flatMap((t) => [
    ...t.requests.map((r) => ({ key: `r${r.requestId}`, tableId: t.tableId, at: r.createdDate, text: `${r.guestName || "A customer"} wants to play at ${t.label}` })),
    ...(t.session?.stopRequestedAt
      ? [{ key: `s${t.session.sessionId}-${t.session.stopRequestedAt}`, tableId: t.tableId, at: t.session.stopRequestedAt, text: `${t.label} wants to stop` }]
      : []),
    ...(t.session?.memberClaim
      ? [{ key: `m${t.session.sessionId}-${t.session.memberClaim}`, tableId: t.tableId, at: t.session.startTime, text: `${t.label}: a customer says they are a member` }]
      : []),
    ...(t.reservation?.isDue && t.session
      ? [{ key: `v${t.reservation.reservationId}`, tableId: t.tableId, at: t.reservation.startTime, text: `${t.label} is reserved from ${clockTime(t.reservation.startTime)} and still in use` }]
      : []),
    ...(t.reservation?.isLate
      ? [{ key: `l${t.reservation.reservationId}`, tableId: t.tableId, at: t.reservation.startTime, text: `${t.reservation.guestName} is late for the reservation of ${t.label}` }]
      : []),
    ...(t.help ? [{ key: `h${t.help.helpRequestId}`, tableId: t.tableId, at: t.help.createdDate, text: `${t.label} needs help` }] : []),
  ])

export const newOrders = (board: Board | null) =>
  (board?.orders ?? [])
    .filter((o) => o.status === 1)
    .map((o) => ({ key: `o${o.orderId}`, tableId: null, at: o.createdDate, text: `New order from ${o.sessionId ? o.tableLabel : o.guestName || "a customer"}` }))

/** Whom a table is kept for. */
export const heldFor = (board: Board, t: BoardTable) => board.waiting.find((w) => w.invitedTableId === t.tableId)

/** Tables where a game can start right now. */
export const freeTables = (board: Board) => board.tables.filter((t) => t.status === 1 && !t.session && !t.reservation?.isDue && !heldFor(board, t))

/** Free tables that somebody on the waiting list would take. Each person is offered one. */
export function nextInLine(board: Board | null) {
  if (!board) return []
  const people = board.waiting.filter((w) => !w.invitedTableId)
  return freeTables(board).filter((t) => t.requests.length === 0).flatMap((t) => {
    const i = people.findIndex((w) => w.tableId === null || w.tableId === t.tableId)
    if (i < 0) return []
    const [person] = people.splice(i, 1)
    return [{ key: `q${person.waitingId}-${t.tableId}`, tableId: t.tableId, at: person.createdDate, text: `${t.label} is free, and ${person.guestName} is next`, person }]
  })
}
