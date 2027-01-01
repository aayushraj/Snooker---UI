"use client"

import * as React from "react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { useAction } from "@/hooks/use-action"

/** A question before an important action. Closes only when the action worked. */
export function Confirm({ title, description, action, destructive, disabled, onConfirm, onClose, success, children, extra }: {
  title: string
  description?: React.ReactNode
  action: string
  destructive?: boolean
  disabled?: boolean
  onConfirm: () => Promise<unknown>
  onClose: () => void
  success?: string
  children?: React.ReactNode
  extra?: { label: string; onClick: () => Promise<unknown> }
}) {
  const { busy, run } = useAction()
  const go = async (work: () => Promise<unknown>) => (await run(work, success)) && onClose()
  return (
    <Dialog open onOpenChange={(open) => !open && !busy && onClose()}>
      <DialogContent>
        <form
          className="grid gap-4"
          onSubmit={(e) => {
            e.preventDefault()
            if (!disabled) void go(onConfirm)
          }}
        >
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription asChild={typeof description !== "string"}>{description ? typeof description === "string" ? description : <div>{description}</div> : <span />}</DialogDescription>
          </DialogHeader>
          {children}
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose} disabled={busy}>
              Go back
            </Button>
            {extra && (
              <Button type="button" variant="secondary" onClick={() => void go(extra.onClick)} disabled={busy}>
                {extra.label}
              </Button>
            )}
            <Button type="submit" variant={destructive ? "destructive" : "default"} disabled={busy || disabled}>
              {action}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
