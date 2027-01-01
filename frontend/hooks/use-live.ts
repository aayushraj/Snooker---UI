"use client"

import * as React from "react"
import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr"

const POLL_MS = 15_000

/**
 * Keeps a screen up to date. The server only says "something changed"; `reload` then fetches the real state.
 * Also reloads after a reconnect, when a phone screen is switched back on, and every 15 seconds as a safety net.
 * @returns false while the live connection is down
 */
export function useLive(hub: "staff" | "table", reload: () => void) {
  const [connected, setConnected] = React.useState(true)
  const latest = React.useRef(reload)
  React.useEffect(() => {
    latest.current = reload
  })

  React.useEffect(() => {
    let closed = false
    let retry: ReturnType<typeof setTimeout> | undefined
    const run = () => latest.current()
    const connection = new HubConnectionBuilder()
      .withUrl(`/hubs/${hub}`)
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (c) => Math.min(1000 * 2 ** c.previousRetryCount, 10_000) })
      .configureLogging(LogLevel.None)
      .build()

    const ready = () => {
      setConnected(true)
      run()
    }
    const start = async () => {
      try {
        await connection.start()
        if (!closed) ready()
      } catch {
        if (closed) return
        setConnected(false)
        retry = setTimeout(start, 5000)
      }
    }
    connection.on("changed", run)
    connection.onreconnecting(() => setConnected(false))
    connection.onreconnected(ready)
    void start()

    const poll = setInterval(run, POLL_MS)
    const onVisible = () => document.visibilityState === "visible" && run()
    document.addEventListener("visibilitychange", onVisible)
    return () => {
      closed = true
      clearTimeout(retry)
      clearInterval(poll)
      document.removeEventListener("visibilitychange", onVisible)
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop().catch(() => {})
    }
  }, [hub])

  return connected
}

/** The server's clock in milliseconds, ticking every second, so a wrong phone clock does not matter. */
export function useServerClock(serverTime: string | undefined) {
  const [now, setNow] = React.useState(0)
  const offset = React.useRef(0)
  React.useEffect(() => {
    if (serverTime) {
      offset.current = new Date(serverTime).getTime() - Date.now()
      setNow(Date.now() + offset.current)
    }
  }, [serverTime])
  React.useEffect(() => {
    const timer = setInterval(() => setNow(Date.now() + offset.current), 1000)
    return () => clearInterval(timer)
  }, [])
  return now
}
