"use client"

import * as React from "react"
import { ChangePassword, Login } from "@/components/staff/login"
import { SnookerClubLayout } from "@/components/snooker-club-layout"
import { api, ApiError, type ClubInfo, type Me, post } from "@/lib/api"
import { setFormats } from "@/lib/format"

export default function Home() {
  const [me, setMe] = React.useState<Me | null>()
  const [club, setClub] = React.useState<ClubInfo | null>(null)
  const [error, setError] = React.useState("")

  const loadClub = React.useCallback(async () => {
    const info = await api<ClubInfo>("/club")
    setFormats(info)
    setClub(info)
  }, [])

  const load = React.useCallback(async () => {
    try {
      setError("")
      const user = await api<Me>("/me")
      await loadClub()
      setMe(user)
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) setMe(null)
      else setError(e instanceof Error ? e.message : "Something went wrong.")
    }
  }, [loadClub])

  React.useEffect(() => {
    void load()
  }, [load])

  const logout = React.useCallback(async () => {
    await post("/logout").catch(() => {})
    setMe(null)
  }, [])

  if (error)
    return (
      <main className="flex min-h-svh flex-col items-center justify-center gap-4 p-6 text-center">
        <p>{error}</p>
        <button className="underline" onClick={() => void load()}>
          Try again
        </button>
      </main>
    )
  if (me === undefined) return <p className="p-8 text-center text-muted-foreground">Loading…</p>
  if (!me || !club) return <Login onDone={load} />
  if (me.mustChangePassword) return <ChangePassword onDone={load} onLogout={logout} />
  return <SnookerClubLayout me={me} club={club} reloadClub={loadClub} onLogout={logout} onLoginExpired={() => setMe(null)} />
}
