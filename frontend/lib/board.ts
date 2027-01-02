import type { Board } from "@/lib/api"

/** Things waiting for a staff member, oldest first. The key is unique, so each is announced once. Without a table it is an order. */
export const waiting = (board: Board | null) => [...atTables(board), ...newOrders(board)].sort((a, b) => Date.parse(a.at) - Date.parse(b.at))

export const atTables = (board: Board | null) =>
  (board?.tables ?? []).flatMap((t) => [
    ...t.requests.map((r) => ({ key: `r${r.requestId}`, tableId: t.tableId, at: r.createdDate, text: `${r.guestName || "A customer"} wants to play at ${t.label}` })),
    ...(t.session?.stopRequestedAt
      ? [{ key: `s${t.session.sessionId}-${t.session.stopRequestedAt}`, tableId: t.tableId, at: t.session.stopRequestedAt, text: `${t.label} wants to stop` }]
      : []),
    ...(t.help ? [{ key: `h${t.help.helpRequestId}`, tableId: t.tableId, at: t.help.createdDate, text: `${t.label} needs help` }] : []),
  ])

export const newOrders = (board: Board | null) =>
  (board?.orders ?? [])
    .filter((o) => o.status === 1)
    .map((o) => ({ key: `o${o.orderId}`, tableId: null, at: o.createdDate, text: `New order from ${o.sessionId ? o.tableLabel : o.guestName || "a customer"}` }))
