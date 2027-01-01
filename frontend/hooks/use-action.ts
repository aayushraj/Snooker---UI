"use client"

import * as React from "react"
import { toast } from "sonner"

/** Runs one server action at a time, so a double click cannot send it twice, and shows any error. */
export function useAction() {
  const [busy, setBusy] = React.useState(false)
  const running = React.useRef(false)
  const run = React.useCallback(async (work: () => Promise<unknown>, success?: string) => {
    if (running.current) return false
    running.current = true
    setBusy(true)
    try {
      await work()
      if (success) toast.success(success)
      return true
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Something went wrong.")
      return false
    } finally {
      running.current = false
      setBusy(false)
    }
  }, [])
  return { busy, run }
}
