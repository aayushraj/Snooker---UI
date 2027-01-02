"use client"

import * as React from "react"
import { Button } from "@/components/ui/button"
import { Card, CardContent } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { useAction } from "@/hooks/use-action"
import { api } from "@/lib/api"

interface Setting {
  settingKey: string
  settingValue: string | null
}

const fields = [
  { key: "CLUB_NAME", label: "Club name", help: "Shown to customers and printed on bills" },
  { key: "CLUB_ADDRESS", label: "Address", help: "Printed on bills" },
  { key: "CLUB_PAN_VAT", label: "PAN or VAT number", help: "Printed on bills" },
  { key: "PUBLIC_URL", label: "Public web address", help: "The address customers' phones open, for example https://play.yourclub.com. It is inside every QR code" },
  { key: "TAX_RATE", label: "Tax (%)", help: "Added to new bills. Use 0 if the club is not VAT-registered" },
  { key: "CHARGE_BLOCK_MINUTES", label: "Charge time in blocks of (minutes)", help: "1 charges every minute; 15 rounds 16 minutes up to 30. Applies to games started from now on" },
  { key: "REQUEST_EXPIRY_MINUTES", label: "Requests expire after (minutes)", help: "If staff do not answer a request to play" },
  { key: "QUEUE_CLAIM_MINUTES", label: "Keep a table for an invited person (minutes)", help: "Then it is free for the next on the waiting list" },
  { key: "RESERVATION_HOLD_MINUTES", label: "Keep a reserved table free before the start (minutes)", help: "Nobody else can start a game there in this time" },
  { key: "RESERVATION_GRACE_MINUTES", label: "Wait for a late reservation (minutes)", help: "After this the table can be used by others" },
  { key: "RESERVATION_MAX_DAYS", label: "Reserve at most (days ahead)", help: "How far ahead a table can be reserved" },
  { key: "CURRENCY", label: "Currency", help: "NPR is shown as Rs" },
  { key: "TIME_ZONE", label: "Time zone", help: "Decides when a day starts in reports" },
]

export function ClubSettings() {
  const { reloadClub } = useStaff()
  const { busy, run } = useAction()
  const [values, setValues] = React.useState<Record<string, string> | null>(null)

  React.useEffect(() => {
    void run(async () => {
      const list = await api<Setting[]>("/settings")
      setValues(Object.fromEntries(list.map((s) => [s.settingKey, s.settingValue ?? ""])))
    })
  }, [run])

  if (!values) return <p className="text-muted-foreground">Loading…</p>
  return (
    <>
      <PageHeader title="Club settings" />
      <Card className="max-w-2xl">
        <CardContent className="pt-6">
          <form
            className="space-y-5"
            onSubmit={(e) => {
              e.preventDefault()
              void run(async () => {
                await api("/settings", "PUT", Object.fromEntries(fields.map((f) => [f.key, values[f.key]])))
                await reloadClub()
              }, "Settings saved")
            }}
          >
            {fields.map((f) => (
              <div key={f.key} className="space-y-1.5">
                <Label htmlFor={f.key}>{f.label}</Label>
                <Input id={f.key} aria-describedby={`${f.key}-help`} value={values[f.key] ?? ""} onChange={(e) => setValues({ ...values, [f.key]: e.target.value })} />
                <p id={`${f.key}-help`} className="text-xs text-muted-foreground">
                  {f.help}
                </p>
              </div>
            ))}
            <Button type="submit" disabled={busy}>
              Save settings
            </Button>
          </form>
        </CardContent>
      </Card>
    </>
  )
}
