"use client"

import * as React from "react"
import { ArrowLeft, Camera, FileText, Plus } from "lucide-react"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { Confirm } from "@/components/staff/confirm"
import { useStaff } from "@/components/staff/context"
import { useCustomers } from "@/components/staff/find-customer"
import { PageHeader } from "@/components/staff/page-header"
import { selectClass } from "@/components/table-management"
import { useAction } from "@/hooks/use-action"
import { type Address, api, type CustomerDetails, type IdDocument, invoiceStatuses, type Plan, post } from "@/lib/api"
import { discountText, money, shortDay } from "@/lib/format"
import { shrinkPhoto } from "@/lib/photo"

const identity: Record<number, { text: string; color: string }> = {
  1: { text: "Identity not checked", color: "bg-white/10 text-muted-foreground hover:bg-white/10" },
  2: { text: "To be checked", color: "bg-wait/15 text-wait hover:bg-wait/15" },
  3: { text: "Identity approved", color: "bg-free/15 text-free hover:bg-free/15" },
  4: { text: "Identity refused", color: "bg-stop/15 text-stop hover:bg-stop/15" },
}
const IdentityBadge = ({ status }: { status: number }) => <Badge className={identity[status].color}>{identity[status].text}</Badge>

const documentTypes: Record<number, string> = { 1: "Citizenship", 2: "Passport", 3: "Driving licence", 4: "National ID", 5: "Other" }
const membershipStates: Record<number, string> = { 1: "Active", 2: "Over", 3: "Ended", 4: "Replaced" }
const genders: Record<number, string> = { 1: "Male", 2: "Female", 3: "Other" }

export function MembersSection() {
  const { version, can } = useStaff()
  const [openId, setOpenId] = React.useState<number | null>(null)
  const [text, setText] = React.useState("")
  const [tab, setTab] = React.useState("all")
  const [adding, setAdding] = React.useState(false)
  const found = useCustomers(text, tab === "check", version)
  if (openId) return <CustomerPage key={openId} id={openId} onBack={() => setOpenId(null)} />
  return (
    <>
      <PageHeader title="Members" description="Nobody has to register to play. Walk-in customers stay without a name here.">
        <Button className="h-11" onClick={() => setAdding(true)}>
          <Plus className="size-4" /> Register a customer
        </Button>
      </PageHeader>
      <div className="mb-5 flex flex-wrap items-end gap-3">
        <div className="min-w-0 flex-1 basis-64 space-y-2">
          <Label htmlFor="member-search">Name, phone or member number</Label>
          <Input id="member-search" type="search" className="h-11" autoComplete="off" value={text} onChange={(e) => setText(e.target.value)} />
        </div>
        {can("KYC.VERIFY") && (
          <Tabs value={tab} onValueChange={setTab}>
            <TabsList>
              <TabsTrigger value="all">Everybody</TabsTrigger>
              <TabsTrigger value="check">Identity to check</TabsTrigger>
            </TabsList>
          </Tabs>
        )}
      </div>
      {!found ? (
        <p className="text-muted-foreground">Loading customers…</p>
      ) : found.length === 0 ? (
        <p className="rounded-2xl border border-dashed p-8 text-center text-muted-foreground">{tab === "check" ? "No identity is waiting for a check." : text ? "Nobody found." : "No registered customers yet."}</p>
      ) : (
        <ul className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
          {found.map((c) => (
            <li key={c.customerId}>
              <button type="button" onClick={() => setOpenId(c.customerId)} className="glass block h-full w-full space-y-1.5 rounded-2xl p-4 text-left hover:bg-white/15">
                <span className="block break-words text-lg font-semibold">{c.fullName}</span>
                <span className="block text-sm text-muted-foreground">{c.mobile}, {c.customerCode}</span>
                <span className="block text-[15px]">
                  {c.planName ?? "No plan"}
                  {c.feeUnpaid ? <span className="text-stop">, fee not paid</span> : c.endDate && <span className="text-muted-foreground"> until {shortDay(c.endDate)}</span>}
                </span>
                <IdentityBadge status={c.kycStatus} />
              </button>
            </li>
          ))}
        </ul>
      )}
      {found?.length === 50 && <p className="mt-4 text-muted-foreground">Only the first 50 are shown. Search to find others.</p>}
      {adding && <DetailsDialog onClose={() => setAdding(false)} onSaved={async (id) => setOpenId(id)} />}
    </>
  )
}

function Panel({ title, children, action }: { title: string; children: React.ReactNode; action?: React.ReactNode }) {
  return (
    <section aria-label={title} className="glass space-y-4 rounded-2xl p-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="font-display text-xl font-semibold">{title}</h2>
        {action}
      </div>
      {children}
    </section>
  )
}

const addressText = (a: Address | null) => a && [a.street, a.municipality && `${a.municipality}${a.wardNo ? `-${a.wardNo}` : ""}`, a.district, a.province].filter(Boolean).join(", ")

type Open = "edit" | "document" | "approve" | "refuse" | "plan" | "end" | "remove" | null

function CustomerPage({ id, onBack }: { id: number; onBack: () => void }) {
  const { can, version, openInvoice } = useStaff()
  const { busy, run } = useAction()
  const [c, setCustomer] = React.useState<CustomerDetails | null>(null)
  const [open, setOpen] = React.useState<Open>(null)
  const [removing, setRemoving] = React.useState<IdDocument | null>(null)
  const load = React.useCallback(async () => setCustomer(await api(`/customers/${id}`)), [id])
  const { run: runLoad } = useAction()
  React.useEffect(() => {
    void runLoad(load)
  }, [load, runLoad, version])
  const close = () => setOpen(null)
  const back = (
    <Button variant="ghost" className="mb-3 h-11 px-3" onClick={onBack}>
      <ArrowLeft className="size-4" /> All customers
    </Button>
  )
  if (!c)
    return (
      <>
        {back}
        <p className="text-muted-foreground">Loading…</p>
      </>
    )
  const path = `/customers/${id}`
  const plan = c.memberships.find((m) => m.status === 1)
  const mayCheck = can("KYC.VERIFY")
  const facts: [string, string | null | undefined][] = [
    ["Phone", c.mobile], ["Email", c.email], ["Date of birth", c.dateOfBirth && shortDay(c.dateOfBirth + "T12:00:00Z")], ["Gender", c.gender && genders[c.gender]], ["Occupation", c.occupation],
    ["Current address", addressText(c.currentAddress)], ["Permanent address", addressText(c.permanentAddress)],
    ["Emergency contact", [c.emergencyContactName, c.emergencyContactMobile].filter(Boolean).join(", ")], ["Note", c.notes],
  ] as [string, string | null | undefined][]
  const upload = (documentId: number, file: File) =>
    void run(async () => {
      await api(`${path}/documents/${documentId}/files`, "POST", await shrinkPhoto(file))
      await load()
    }, "Picture added")
  return (
    <>
      {back}
      <PageHeader title={c.fullName} description={`${c.customerCode}, registered on ${shortDay(c.createdDate)}`}>
        <IdentityBadge status={c.kycStatus} />
      </PageHeader>
      <div className="grid items-start gap-6 lg:grid-cols-2">
        <Panel title="Plan" action={
          <div className="flex gap-2">
            {plan && <Button variant="ghost" className="h-11" onClick={() => setOpen("end")}>End plan</Button>}
            {!plan?.unpaidInvoiceId && <Button className="h-11" onClick={() => setOpen("plan")}>{plan ? "Renew or change" : "Give a plan"}</Button>}
          </div>
        }>
          {plan ? (
            <div>
              <p className="break-words text-lg font-semibold">{plan.planName}</p>
              <p className="text-muted-foreground">{plan.endDate ? `Until ${shortDay(plan.endDate)}` : "Never ends"}</p>
              {c.member?.planName && <p className="text-free">{discountText(c.member)}</p>}
            </div>
          ) : (
            <p className="text-muted-foreground">No plan now, so the normal prices.</p>
          )}
          {plan?.unpaidInvoiceId && (
            <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl bg-wait/15 p-3 text-wait">
              <span>The fee is not paid. The discount starts when it is.</span>
              {can("BILLING.VIEW") && (
                <Button variant="outline" className="h-11" onClick={() => openInvoice(plan.unpaidInvoiceId!)}>
                  Open the bill
                </Button>
              )}
            </div>
          )}
          {plan && !plan.unpaidInvoiceId && c.kycStatus === 4 && !c.member?.planName && <p className="rounded-xl bg-stop/15 p-3 text-stop">No discount while the identity is refused.</p>}
          {c.memberships.some((m) => m.status !== 1) && (
            <details>
              <summary className="flex h-11 cursor-pointer items-center text-muted-foreground hover:text-foreground">Earlier plans</summary>
              <ul className="divide-y">
                {c.memberships.filter((m) => m.status !== 1).map((m) => (
                  <li key={m.customerMembershipId} className="flex justify-between gap-3 py-2 text-[15px]">
                    <span className="min-w-0 break-words">{m.planName}</span>
                    <span className="text-right text-muted-foreground">from {shortDay(m.startDate)}, {membershipStates[m.status]}</span>
                  </li>
                ))}
              </ul>
            </details>
          )}
        </Panel>

        <Panel title="Identity" action={c.documents.length < 5 && <Button variant="outline" className="h-11" onClick={() => setOpen("document")}><Plus className="size-4" /> Add document</Button>}>
          {c.kycStatus === 4 && <p className="break-words rounded-xl bg-stop/15 p-3 text-stop">Refused: {c.kycRejectReason}</p>}
          {c.documents.length === 0 && <p className="text-muted-foreground">No documents. They are needed only for plans that ask for an identity check.</p>}
          <ul className="divide-y">
            {c.documents.map((d) => (
              <li key={d.documentId} aria-label={documentTypes[d.documentType]} className="space-y-3 py-3">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="break-words font-medium">{documentTypes[d.documentType]} {d.documentNumber}</p>
                    <p className="text-sm text-muted-foreground">
                      {[d.issuedPlace && `from ${d.issuedPlace}`, d.issuedDate && `issued ${shortDay(d.issuedDate + "T12:00:00Z")}`, d.expiryDate && `valid until ${shortDay(d.expiryDate + "T12:00:00Z")}`, `${d.fileCount} ${d.fileCount === 1 ? "picture" : "pictures"}`].filter(Boolean).join(", ")}
                    </p>
                  </div>
                  <div className="flex gap-2">
                    {d.fileCount < 4 && (
                      <label className={`inline-flex h-11 cursor-pointer items-center gap-2 rounded-md border px-3 text-sm font-medium hover:bg-white/10 focus-within:ring-2 focus-within:ring-ring ${busy ? "pointer-events-none opacity-50" : ""}`}>
                        <Camera className="size-4" /> Add picture
                        <input type="file" className="sr-only" accept="image/*,application/pdf" disabled={busy} onChange={(e) => {
                          const file = e.target.files?.[0]
                          e.target.value = "" // so the same file can be chosen again
                          if (file) upload(d.documentId, file)
                        }} />
                      </label>
                    )}
                    <Button variant="ghost" className="h-11 px-3" aria-label={`Remove ${documentTypes[d.documentType]}`} onClick={() => setRemoving(d)}>
                      Remove
                    </Button>
                  </div>
                </div>
                {d.files.length > 0 && (
                  <div className="flex flex-wrap gap-2">
                    {d.files.map((f, i) => (
                      <a key={f.documentFileId} href={`/api/customers/files/${f.documentFileId}`} target="_blank" rel="noreferrer" aria-label={`Open picture ${i + 1}`} className="grid size-24 place-items-center overflow-hidden rounded-lg border bg-white/8">
                        {f.contentType === "application/pdf" ? <FileText className="size-8" /> : <img src={`/api/customers/files/${f.documentFileId}`} alt="" className="size-full object-cover" />}
                      </a>
                    ))}
                  </div>
                )}
              </li>
            ))}
          </ul>
          {(c.kycStatus === 1 || c.kycStatus === 4) && c.documents.length > 0 && (
            <Button className="h-11 w-full" disabled={busy} onClick={() => void run(async () => { await post(`${path}/submit`); await load() }, "Sent for checking")}>
              Send for checking
            </Button>
          )}
          {c.kycStatus === 2 &&
            (mayCheck ? (
              <div className="space-y-3 rounded-xl bg-wait/12 p-3">
                <p>Compare the pictures with the details on this page.</p>
                <div className="grid grid-cols-2 gap-2">
                  <Button variant="outline" className="h-12" onClick={() => setOpen("refuse")}>Refuse</Button>
                  <Button className="h-12" onClick={() => setOpen("approve")}>Approve</Button>
                </div>
              </div>
            ) : (
              <p className="text-wait">A manager has to check this.</p>
            ))}
          {c.kycVerifiedDate && <p className="text-sm text-muted-foreground">Approved on {shortDay(c.kycVerifiedDate)}</p>}
        </Panel>

        <Panel title="Details" action={<Button variant="outline" className="h-11" onClick={() => setOpen("edit")}>Edit</Button>}>
          <dl className="space-y-1.5">
            {facts.filter(([, value]) => value).map(([label, value]) => (
              <div key={label} className="flex justify-between gap-4">
                <dt className="shrink-0 text-muted-foreground">{label}</dt>
                <dd className="min-w-0 break-words text-right font-medium">{value}</dd>
              </div>
            ))}
          </dl>
          {mayCheck && (
            <Button variant="ghost" className="h-11 px-3 text-stop hover:text-stop" onClick={() => setOpen("remove")}>
              Remove this customer
            </Button>
          )}
        </Panel>

        <Panel title="Visits">
          <p>{c.games === 0 ? "No games yet." : c.games === 1 ? "1 game played." : `${c.games} games played.`}</p>
          <ul className="divide-y">
            {c.bills.map((b) => (
              <li key={b.invoiceId} className="flex items-center justify-between gap-3 py-2">
                <div className="min-w-0 text-[15px]">
                  <p className="tabular-nums">{money(b.totalAmount)}{b.discountTotal > 0 && <span className="text-free"> after {money(b.discountTotal)} off</span>}</p>
                  <p className="text-sm text-muted-foreground">{b.invoiceNumber}, {shortDay(b.invoiceDate)}, {invoiceStatuses[b.status]}</p>
                </div>
                <Button variant="outline" className="h-11" aria-label={`Open ${b.invoiceNumber}`} onClick={() => openInvoice(b.invoiceId)}>Open</Button>
              </li>
            ))}
          </ul>
        </Panel>
      </div>

      {open === "edit" && <DetailsDialog customer={c} onClose={close} onSaved={load} />}
      {open === "document" && <DocumentDialog path={path} onClose={close} onSaved={load} />}
      {open === "plan" && <PlanDialog customer={c} path={path} onClose={close} onSaved={load} />}
      {open === "approve" && (
        <Confirm title={`Approve the identity of ${c.fullName}?`} description="You compared the document with the details." action="Approve" success="Identity approved" onClose={close}
          onConfirm={async () => { await post(`${path}/decide`, { approve: true }); await load() }} />
      )}
      {open === "refuse" && <ReasonDialog title="Refuse this identity?" description="The reason is shown here, so it can be corrected and sent again." action="Refuse" success="Identity refused" onClose={close} onSend={async (reason) => { await post(`${path}/decide`, { approve: false, reason }); await load() }} />}
      {open === "end" && <ReasonDialog title={`End ${plan?.planName ?? "this plan"} now?`} description={plan?.unpaidInvoiceId ? "The unpaid bill for the fee is cancelled." : "The fee is not paid back by this. New bills have the normal prices."} action="End plan" success="Plan ended" onClose={close} onSend={async (reason) => { await post(`${path}/plan/end`, { reason }); await load() }} />}
      {open === "remove" && (
        <Confirm title={`Remove ${c.fullName}?`} description="The phone number, addresses, documents and pictures are erased and cannot be brought back. Old bills stay, with the name." action="Remove and erase" destructive success="Customer removed" onClose={close}
          onConfirm={async () => { await api(path, "DELETE"); onBack() }} />
      )}
      {removing && (
        <Confirm title={`Remove the ${documentTypes[removing.documentType].toLowerCase()}?`} description="Its pictures are erased too." action="Remove" destructive success="Document removed" onClose={() => setRemoving(null)}
          onConfirm={async () => { await api(`${path}/documents/${removing.documentId}`, "DELETE"); await load() }} />
      )}
    </>
  )
}

function ReasonDialog({ onSend, ...props }: { title: string; description: string; action: string; success: string; onClose: () => void; onSend: (reason: string) => Promise<void> }) {
  const [reason, setReason] = React.useState("")
  return (
    <Confirm {...props} destructive disabled={!reason.trim()} onConfirm={() => onSend(reason)}>
      <div className="space-y-2">
        <Label htmlFor="reason">Reason</Label>
        <Input id="reason" required autoFocus maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} />
      </div>
    </Confirm>
  )
}

function Field({ id, label, wide, ...input }: { id: string; label: string; wide?: boolean } & React.ComponentProps<typeof Input>) {
  return (
    <div className={`min-w-0 space-y-2 ${wide ? "sm:col-span-2" : ""}`}>
      <Label htmlFor={id}>{label}</Label>
      <Input id={id} {...input} />
    </div>
  )
}

const noAddress = { province: "", district: "", municipality: "", wardNo: "", street: "" }
type AddressForm = typeof noAddress
const toForm = (a: Address | null | undefined): AddressForm => ({ province: a?.province ?? "", district: a?.district ?? "", municipality: a?.municipality ?? "", wardNo: a?.wardNo?.toString() ?? "", street: a?.street ?? "" })
const toAddress = (a: AddressForm) => ({ ...a, wardNo: a.wardNo ? Number(a.wardNo) : null })

function AddressFields({ id, title, value, onChange }: { id: string; title: string; value: AddressForm; onChange: (a: AddressForm) => void }) {
  const field = (key: keyof AddressForm, label: string, more: React.ComponentProps<typeof Input> = { maxLength: 50 }) => (
    <Field id={`${id}-${key}`} label={label} value={value[key]} onChange={(e) => onChange({ ...value, [key]: e.target.value })} {...more} />
  )
  return (
    <fieldset className="grid gap-3 sm:grid-cols-2">
      <legend className="mb-2 font-semibold">{title}</legend>
      {field("province", "Province")}
      {field("district", "District")}
      {field("municipality", "Municipality", { maxLength: 100 })}
      {field("wardNo", "Ward", { type: "number", min: 1, max: 99 })}
      {field("street", "Street or place", { maxLength: 150 })}
    </fieldset>
  )
}

function DetailsDialog({ customer: c, onClose, onSaved }: { customer?: CustomerDetails; onClose: () => void; onSaved: (id: number) => Promise<void> }) {
  const [form, setForm] = React.useState({
    fullName: c?.fullName ?? "", mobile: c?.mobile ?? "", email: c?.email ?? "", dateOfBirth: c?.dateOfBirth ?? "", gender: c?.gender ?? 0, occupation: c?.occupation ?? "",
    emergencyContactName: c?.emergencyContactName ?? "", emergencyContactMobile: c?.emergencyContactMobile ?? "", notes: c?.notes ?? "",
  })
  const [current, setCurrent] = React.useState(toForm(c?.currentAddress))
  const [permanent, setPermanent] = React.useState(toForm(c?.permanentAddress))
  const text = (key: Exclude<keyof typeof form, "gender">) => ({ id: `c-${key}`, value: form[key], onChange: (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value }) })
  const save = async () => {
    const body = { ...form, gender: form.gender || null, currentAddress: toAddress(current), permanentAddress: toAddress(permanent) }
    await onSaved(await api<number>(c ? `/customers/${c.customerId}` : "/customers", c ? "PUT" : "POST", body))
  }
  return (
    <Confirm title={c ? "Edit details" : "Register a customer"} description={c?.kycStatus === 3 ? "A new name or date of birth has to be checked again." : "Only the name and phone number are needed now. The rest is for plans with an identity check."} action="Save" success="Customer saved" onClose={onClose} onConfirm={save}>
      <div className="-mx-1 max-h-[55svh] space-y-5 overflow-y-auto px-1 pb-1">
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Full name" required autoFocus maxLength={100} wide {...text("fullName")} />
          <Field label="Phone number" required type="tel" maxLength={20} {...text("mobile")} />
          <Field label="Email" type="email" maxLength={100} {...text("email")} />
          <Field label="Date of birth" type="date" {...text("dateOfBirth")} />
          <div className="space-y-2">
            <Label htmlFor="c-gender">Gender</Label>
            <select id="c-gender" className={selectClass} value={form.gender} onChange={(e) => setForm({ ...form, gender: Number(e.target.value) })}>
              <option value={0}>Not given</option>
              {Object.entries(genders).map(([id, label]) => (
                <option key={id} value={id}>{label}</option>
              ))}
            </select>
          </div>
          <Field label="Occupation" maxLength={100} wide {...text("occupation")} />
        </div>
        <AddressFields id="current" title="Current address" value={current} onChange={setCurrent} />
        <div className="space-y-3">
          <AddressFields id="permanent" title="Permanent address" value={permanent} onChange={setPermanent} />
          <Button type="button" variant="outline" className="h-11" onClick={() => setPermanent(current)}>
            Same as the current address
          </Button>
        </div>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Emergency contact" maxLength={100} {...text("emergencyContactName")} />
          <Field label="Their phone number" type="tel" maxLength={20} {...text("emergencyContactMobile")} />
          <Field label="Note" maxLength={500} wide {...text("notes")} />
        </div>
      </div>
    </Confirm>
  )
}

function DocumentDialog({ path, onClose, onSaved }: { path: string; onClose: () => void; onSaved: () => Promise<void> }) {
  const [form, setForm] = React.useState({ documentType: 1, documentNumber: "", issuedPlace: "", issuedDate: "", expiryDate: "" })
  const [file, setFile] = React.useState<File | null>(null)
  const saved = React.useRef<number | null>(null)
  const text = (key: Exclude<keyof typeof form, "documentType">) => ({ id: `d-${key}`, value: form[key], onChange: (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value }) })
  const save = async () => {
    const picture = file && (await shrinkPhoto(file)) // first, so that a broken picture stops before anything is saved
    saved.current ??= await post<number>(`${path}/documents`, form)
    try {
      if (picture) await api(`${path}/documents/${saved.current}/files`, "POST", picture)
    } finally {
      await onSaved()
    }
  }
  return (
    <Confirm title="Add a document" action="Save" success="Document saved" onClose={onClose} onConfirm={save}>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="space-y-2">
          <Label htmlFor="d-type">Document</Label>
          <select id="d-type" className={selectClass} value={form.documentType} onChange={(e) => setForm({ ...form, documentType: Number(e.target.value) })}>
            {Object.entries(documentTypes).map(([id, label]) => (
              <option key={id} value={id}>{label}</option>
            ))}
          </select>
        </div>
        <Field label="Number" required maxLength={50} autoComplete="off" {...text("documentNumber")} />
        <Field label="Issued in" maxLength={100} {...text("issuedPlace")} />
        <Field label="Issued on" type="date" {...text("issuedDate")} />
        <Field label="Valid until" type="date" {...text("expiryDate")} />
        <Field id="d-file" label="Picture or PDF" type="file" accept="image/*,application/pdf" wide onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
      </div>
    </Confirm>
  )
}

function PlanDialog({ customer: c, path, onClose, onSaved }: { customer: CustomerDetails; path: string; onClose: () => void; onSaved: () => Promise<void> }) {
  const { can, openInvoice } = useStaff()
  const { run } = useAction()
  const [plans, setPlans] = React.useState<Plan[] | null>(null)
  const [planId, setPlan] = React.useState<number | null>(null)
  React.useEffect(() => {
    void run(async () => setPlans(await api("/customers/plans")))
  }, [run])
  const save = async () => {
    const { invoiceId } = await post<{ invoiceId: number | null }>(`${path}/plan`, { planId })
    await onSaved()
    if (invoiceId && can("BILLING.VIEW")) openInvoice(invoiceId)
  }
  const running = c.memberships.find((m) => m.status === 1)
  return (
    <Confirm title={running ? "Renew or change the plan" : "Give a plan"} description={running ? "The same plan is renewed after its last day. Another plan starts now, and the old one ends." : "A plan with a fee makes a bill. The discount starts when it is paid."} action="Give this plan" disabled={!planId} success="Plan saved" onClose={onClose} onConfirm={save}>
      {plans?.length === 0 && <p>There are no plans yet. {can("PLAN.MANAGE") ? "Add them under Setup, Plans." : "Ask the owner to add them."}</p>}
      <div role="radiogroup" aria-label="Plans" className="max-h-[50svh] space-y-2 overflow-y-auto">
        {plans?.map((p) => {
          const blocked = p.requiresKyc && c.kycStatus !== 3
          return (
            <button key={p.planId} type="button" role="radio" aria-checked={planId === p.planId} disabled={blocked} onClick={() => setPlan(p.planId)}
              className={`block w-full rounded-xl border p-3 text-left disabled:opacity-60 ${planId === p.planId ? "border-ring bg-ring/25" : "border-white/20 bg-white/8 enabled:hover:bg-white/15"}`}>
              <span className="flex justify-between gap-3 font-semibold">
                <span className="min-w-0 break-words">{p.planName}</span> <span className="shrink-0 tabular-nums">{p.fee ? money(p.fee) : "Free"}</span>
              </span>
              <span className="block text-sm text-muted-foreground">{p.validityDays ? `${p.validityDays} days` : "Never ends"}. {discountText(p)}.</span>
              {blocked && <span className="block text-sm text-wait">Needs an approved identity first</span>}
            </button>
          )
        })}
      </div>
    </Confirm>
  )
}
