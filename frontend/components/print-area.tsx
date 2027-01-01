"use client"

import * as React from "react"
import { createPortal } from "react-dom"

/** Prints its children once, then calls onDone. Nothing else on the page is printed. */
export function PrintArea({ children, onDone }: { children: React.ReactNode; onDone: () => void }) {
  const done = React.useRef(onDone)
  React.useEffect(() => {
    done.current = onDone
  })
  React.useEffect(() => {
    const finish = () => done.current()
    window.addEventListener("afterprint", finish)
    const timer = setTimeout(() => window.print(), 100) // let pictures render first
    return () => {
      clearTimeout(timer)
      window.removeEventListener("afterprint", finish)
    }
  }, [])
  return createPortal(<div className="print-only">{children}</div>, document.body)
}
