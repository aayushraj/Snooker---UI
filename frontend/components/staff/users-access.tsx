"use client"

import * as React from "react"
import { Plus } from "lucide-react"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { Checkbox } from "@/components/ui/checkbox"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { PageHeader } from "@/components/staff/page-header"
import { selectClass } from "@/components/table-management"
import { useAction } from "@/hooks/use-action"
import { api, post } from "@/lib/api"
import { dateTime } from "@/lib/format"

interface UserRow {
  userId: number
  username: string
  fullName: string
  mobile: string | null
  lastLoginDate: string | null
  status: number
  roleId: number
  roleName: string
  canManage: boolean
}
interface Role {
  roleId: number
  roleName: string
  fullAccess: boolean
  canManage: boolean
  permissions: string[]
}
interface Permission {
  permissionCode: string
  module: string
  description: string
}

const statuses: Record<number, string> = { 1: "Active", 2: "Inactive", 3: "Suspended" }

export function UsersAccess() {
  const { can } = useStaff()
  const { run } = useAction()
  const [users, setUsers] = React.useState<UserRow[] | null>(null)
  const [roles, setRoles] = React.useState<Role[]>([])
  const [permissions, setPermissions] = React.useState<Permission[]>([])
  const [editUser, setEditUser] = React.useState<Partial<UserRow> | null>(null)
  const [resetUser, setResetUser] = React.useState<UserRow | null>(null)
  const [editRole, setEditRole] = React.useState<Role | null>(null)

  const load = React.useCallback(async () => {
    const [u, r] = await Promise.all([api<UserRow[]>("/users"), api<{ roles: Role[]; permissions: Permission[] }>("/roles")])
    setUsers(u)
    setRoles(r.roles)
    setPermissions(r.permissions)
  }, [])
  React.useEffect(() => {
    void run(load)
  }, [load, run])

  if (!users) return <p className="text-muted-foreground">Loading…</p>
  const manageable = roles.filter((r) => r.canManage)
  return (
    <>
      <PageHeader title="Users & access" description="You can manage users and roles ranked below your own" />
      <div className="grid items-start gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader className="flex flex-row items-center justify-between space-y-0">
            <CardTitle>Users</CardTitle>
            <Button size="sm" disabled={manageable.length === 0} onClick={() => setEditUser({ status: 1, roleId: manageable.at(-1)?.roleId })}>
              <Plus className="size-4" /> Add user
            </Button>
          </CardHeader>
          <CardContent className="divide-y">
            {users.map((u) => (
              <div key={u.userId} className="flex flex-wrap items-center justify-between gap-3 py-3">
                <div>
                  <p className="font-medium">
                    {u.fullName} <Badge variant="secondary">{u.roleName}</Badge> {u.status !== 1 && <Badge variant="outline">{statuses[u.status]}</Badge>}
                  </p>
                  <p className="text-sm text-muted-foreground">
                    {u.username} · {u.lastLoginDate ? `last login ${dateTime(u.lastLoginDate)}` : "never logged in"}
                  </p>
                </div>
                {u.canManage && (
                  <div className="flex gap-2">
                    <Button size="sm" variant="outline" onClick={() => setResetUser(u)}>
                      Reset password
                    </Button>
                    <Button size="sm" variant="outline" onClick={() => setEditUser(u)}>
                      Edit
                    </Button>
                  </div>
                )}
              </div>
            ))}
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle>Roles</CardTitle>
          </CardHeader>
          <CardContent className="divide-y">
            {roles.map((r) => (
              <div key={r.roleId} className="flex items-center justify-between gap-3 py-3">
                <div>
                  <p className="font-medium">{r.roleName}</p>
                  <p className="text-sm text-muted-foreground">{r.fullAccess ? "Can do everything" : `${r.permissions.length} of ${permissions.length} permissions`}</p>
                </div>
                {r.canManage && !r.fullAccess && can("ROLE.MANAGE") && (
                  <Button size="sm" variant="outline" onClick={() => setEditRole(r)}>
                    Permissions
                  </Button>
                )}
              </div>
            ))}
          </CardContent>
        </Card>
      </div>
      {editUser && <UserDialog user={editUser} roles={manageable} onClose={() => setEditUser(null)} onSaved={load} />}
      {resetUser && <ResetDialog user={resetUser} onClose={() => setResetUser(null)} />}
      {editRole && <RoleDialog role={editRole} permissions={permissions} onClose={() => setEditRole(null)} onSaved={load} />}
    </>
  )
}

function Field({ id, label, ...props }: { id: string; label: string } & React.ComponentProps<typeof Input>) {
  return (
    <div className="space-y-2">
      <Label htmlFor={id}>{label}</Label>
      <Input id={id} {...props} />
    </div>
  )
}

function UserDialog({ user, roles, onClose, onSaved }: { user: Partial<UserRow>; roles: Role[]; onClose: () => void; onSaved: () => Promise<void> }) {
  const [form, setForm] = React.useState({
    username: user.username ?? "",
    fullName: user.fullName ?? "",
    mobile: user.mobile ?? "",
    roleId: user.roleId ?? 0,
    status: user.status ?? 1,
    password: "",
  })
  const set = (key: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value })
  const id = user.userId
  return (
    <Confirm title={id ? `Edit ${user.fullName}` : "Add user"} action="Save" success="User saved" onClose={onClose}
      onConfirm={async () => { await api(id ? `/users/${id}` : "/users", id ? "PUT" : "POST", form); await onSaved() }}>
      <Field id="user-fullName" label="Full name" required maxLength={100} value={form.fullName} onChange={set("fullName")} />
      <Field id="user-mobile" label="Mobile (optional)" maxLength={20} value={form.mobile} onChange={set("mobile")} />
      {!id && (
        <>
          <Field id="user-username" label="Username" required maxLength={50} autoComplete="off" value={form.username} onChange={set("username")} />
          <Field id="user-password" label="Temporary password (they must change it at first login)" required minLength={8} autoComplete="off" value={form.password} onChange={set("password")} />
        </>
      )}
      <div className="grid grid-cols-2 gap-3">
        <div className="space-y-2">
          <Label htmlFor="user-role">Role</Label>
          <select id="user-role" className={selectClass} value={form.roleId} onChange={(e) => setForm({ ...form, roleId: Number(e.target.value) })}>
            {roles.map((r) => (
              <option key={r.roleId} value={r.roleId}>{r.roleName}</option>
            ))}
          </select>
        </div>
        {id && (
          <div className="space-y-2">
            <Label htmlFor="user-status">Status</Label>
            <select id="user-status" className={selectClass} value={form.status} onChange={(e) => setForm({ ...form, status: Number(e.target.value) })}>
              {Object.entries(statuses).map(([value, label]) => (
                <option key={value} value={value}>{label}</option>
              ))}
            </select>
          </div>
        )}
      </div>
    </Confirm>
  )
}

function ResetDialog({ user, onClose }: { user: UserRow; onClose: () => void }) {
  const [password, setPassword] = React.useState("")
  return (
    <Confirm title={`Reset password for ${user.fullName}`} description="They are signed out everywhere and must choose a new password at the next login." action="Reset password" success="Password reset" onClose={onClose} onConfirm={() => post(`/users/${user.userId}/password`, { password })}>
      <Field id="reset-password" label="Temporary password" required minLength={8} autoComplete="off" value={password} onChange={(e) => setPassword(e.target.value)} />
    </Confirm>
  )
}

function RoleDialog({ role, permissions, onClose, onSaved }: { role: Role; permissions: Permission[]; onClose: () => void; onSaved: () => Promise<void> }) {
  const [chosen, setChosen] = React.useState(new Set(role.permissions))
  const toggle = (code: string, on: boolean) => {
    const next = new Set(chosen)
    if (on) next.add(code)
    else next.delete(code)
    setChosen(next)
  }
  return (
    <Confirm title={`What ${role.roleName} may do`} description="Changes apply at once to everyone with this role." action="Save" success="Permissions saved" onClose={onClose}
      onConfirm={async () => { await api(`/roles/${role.roleId}/permissions`, "PUT", { permissions: [...chosen] }); await onSaved() }}>
      <div className="max-h-[50svh] space-y-3 overflow-y-auto">
        {permissions.map((p) => (
          <div key={p.permissionCode} className="flex items-center gap-3">
            <Checkbox id={p.permissionCode} checked={chosen.has(p.permissionCode)} onCheckedChange={(on) => toggle(p.permissionCode, on === true)} />
            <Label htmlFor={p.permissionCode} className="font-normal">{p.description}</Label>
          </div>
        ))}
      </div>
    </Confirm>
  )
}
