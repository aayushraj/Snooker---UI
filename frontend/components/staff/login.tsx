"use client"

import * as React from "react"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { useAction } from "@/hooks/use-action"
import { api, post } from "@/lib/api"

interface FieldSpec {
  name: string
  label: string
  type?: string
  autoComplete?: string
}

function FormCard({ title, description, fields, submit, onSubmit, children }: {
  title: string
  description: string
  fields: FieldSpec[]
  submit: string
  onSubmit: (values: Record<string, string>) => Promise<unknown>
  children?: React.ReactNode
}) {
  const { busy, run } = useAction()
  return (
    <main className="flex min-h-svh items-center justify-center bg-muted p-4">
      <Card className="w-full max-w-sm">
        <CardHeader>
          <CardTitle className="text-xl">{title}</CardTitle>
          <CardDescription>{description}</CardDescription>
        </CardHeader>
        <CardContent>
          <form
            className="space-y-4"
            onSubmit={(e) => {
              e.preventDefault()
              const values = Object.fromEntries(new FormData(e.currentTarget)) as Record<string, string>
              void run(() => onSubmit(values))
            }}
          >
            {fields.map((f, i) => (
              <div key={f.name} className="space-y-2">
                <Label htmlFor={f.name}>{f.label}</Label>
                <Input id={f.name} name={f.name} type={f.type} autoComplete={f.autoComplete} required autoFocus={i === 0} />
              </div>
            ))}
            <Button type="submit" className="w-full" disabled={busy}>
              {submit}
            </Button>
          </form>
          {children}
        </CardContent>
      </Card>
    </main>
  )
}

export function Login({ onDone }: { onDone: () => void }) {
  const [setup, setSetup] = React.useState<{ needed: boolean; allowedHere: boolean } | null>(null)
  const { run } = useAction()
  React.useEffect(() => {
    void run(async () => setSetup(await api("/setup")))
  }, [run])

  if (!setup) return null
  if (setup.needed && !setup.allowedHere)
    return (
      <main className="flex min-h-svh items-center justify-center p-6 text-center">
        <p>This system is not set up yet. Open http://localhost:5000 on the club PC to begin.</p>
      </main>
    )
  if (setup.needed)
    return (
      <FormCard
        title="Set up your club"
        description="Create the first SuperAdmin. This account can do everything, so keep the password safe."
        submit="Create account"
        fields={[
          { name: "fullName", label: "Your name", autoComplete: "name" },
          { name: "username", label: "Username", autoComplete: "username" },
          { name: "password", label: "Password (8 characters or more)", type: "password", autoComplete: "new-password" },
        ]}
        onSubmit={async (v) => {
          await post("/setup", v)
          onDone()
        }}
      />
    )
  return (
    <FormCard
      title="Staff login"
      description="Sign in to manage the club."
      submit="Log in"
      fields={[
        { name: "username", label: "Username", autoComplete: "username" },
        { name: "password", label: "Password", type: "password", autoComplete: "current-password" },
      ]}
      onSubmit={async (v) => {
        await post("/login", v)
        onDone()
      }}
    />
  )
}

export function ChangePassword({ onDone, onLogout }: { onDone: () => void; onLogout: () => void }) {
  return (
    <FormCard
      title="Choose your password"
      description="Your account has a temporary password. Choose your own to continue."
      submit="Save password"
      fields={[
        { name: "currentPassword", label: "Temporary password", type: "password", autoComplete: "current-password" },
        { name: "newPassword", label: "New password (8 characters or more)", type: "password", autoComplete: "new-password" },
      ]}
      onSubmit={async (v) => {
        await post("/me/password", v)
        onDone()
      }}
    >
      <Button variant="link" className="mt-2 w-full" onClick={onLogout}>
        Log out
      </Button>
    </FormCard>
  )
}
