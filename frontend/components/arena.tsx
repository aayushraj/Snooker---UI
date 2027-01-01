"use client"

import * as React from "react"
import { FlatTable } from "@/components/flat-table"
import type { Table3D, TableView } from "@/lib/table-3d"

const views: { id: TableView; label: string }[] = [
  { id: "side", label: "Side" },
  { id: "corner", label: "Corner" },
  { id: "player", label: "Player" },
  { id: "above", label: "Above" },
]

/**
 * The 3D table behind the customer's screen. It is loaded after the page, so asking to play never waits for it,
 * and a phone that cannot show 3D gets the flat drawing.
 */
export function Arena({ inPlay, controls }: { inPlay: boolean; controls: boolean }) {
  const canvas = React.useRef<HTMLCanvasElement>(null)
  const table = React.useRef<Table3D | null>(null)
  const [state, setState] = React.useState<"loading" | "ready" | "flat">("loading")
  const [view, setView] = React.useState<TableView | null>("side")
  const balls = React.useRef(inPlay)

  React.useEffect(() => {
    const el = canvas.current!
    let closed = false
    // The phone took the 3D memory back, for example after a long time in the background.
    const lost = () => setState("flat")
    el.addEventListener("webglcontextlost", lost)
    void import("@/lib/table-3d")
      .then(({ createTable3D }) => {
        if (closed) return
        table.current = createTable3D(el, { view: "side", inPlay: balls.current, onTurned: () => setView(null) })
        setState("ready")
      })
      .catch(() => !closed && setState("flat"))
    return () => {
      closed = true
      el.removeEventListener("webglcontextlost", lost)
      table.current?.destroy()
      table.current = null
    }
  }, [])

  React.useEffect(() => {
    if (balls.current === inPlay) return
    balls.current = inPlay
    table.current?.setBalls(inPlay)
  }, [inPlay])

  return (
    <div className="absolute inset-0 overflow-hidden">
      <canvas
        ref={canvas}
        role="img"
        aria-label="Snooker table in 3D with two players standing beside it"
        className={`absolute inset-0 size-full cursor-grab touch-pan-y transition-opacity duration-500 active:cursor-grabbing ${state === "ready" ? "" : "opacity-0"}`}
      />
      {state === "flat" && <FlatTable look={inPlay ? "playing" : "free"} className="absolute inset-x-6 top-1/2 w-[calc(100%-3rem)] -translate-y-1/2" />}
      {state === "ready" && controls && (
        <div className="absolute inset-x-4 bottom-16 flex flex-col items-center gap-2.5">
          <button type="button" className="glass-dark h-11 rounded-full px-5 text-[15px] font-semibold" onClick={() => table.current?.practiceShot()}>
            Practice shot
          </button>
          <div role="group" aria-label="Choose a view" className="glass-dark grid w-full grid-cols-4 gap-1 rounded-full p-1">
            {views.map((v) => (
              <button
                key={v.id}
                type="button"
                aria-pressed={view === v.id}
                className={`h-11 rounded-full text-[15px] font-semibold ${view === v.id ? "bg-foreground text-background" : ""}`}
                onClick={() => {
                  setView(v.id)
                  table.current?.view(v.id)
                }}
              >
                {v.label}
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  )
}
