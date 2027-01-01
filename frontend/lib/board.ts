import type { Board } from "@/lib/api"

/** Things waiting for a staff member, oldest first. The key is unique, so each is announced once. */
export const waiting = (board: Board | null) =>
  (board?.tables ?? [])
    .flatMap((t) => [
      ...t.requests.map((r) => ({ key: `r${r.requestId}`, tableId: t.tableId, at: r.createdDate, text: `${r.guestName || "A customer"} wants to play at ${t.label}` })),
      ...(t.session?.stopRequestedAt
        ? [{ key: `s${t.session.sessionId}-${t.session.stopRequestedAt}`, tableId: t.tableId, at: t.session.stopRequestedAt, text: `${t.label} wants to stop` }]
        : []),
      ...(t.help ? [{ key: `h${t.help.helpRequestId}`, tableId: t.tableId, at: t.help.createdDate, text: `${t.label} needs help` }] : []),
    ])
    .sort((a, b) => Date.parse(a.at) - Date.parse(b.at))
