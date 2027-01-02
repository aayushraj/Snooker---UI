import { money, rateText } from "@/lib/format"
import { byFrame, byMinute, type RateTerms } from "@/lib/api"

/** Minute or frame, for a table that offers both. */
export function ChargeChoice({ rate, value, onChange }: { rate: RateTerms; value: number; onChange: (value: number) => void }) {
  const options = [
    { by: byMinute, title: "By the minute", price: rateText({ ...rate, chargeBy: byMinute }) },
    { by: byFrame, title: "By the frame", price: `${money(rate.ratePerFrame)} per frame` },
  ]
  return (
    <fieldset>
      <legend className="mb-2 text-sm font-medium">How to charge</legend>
      <div className="grid grid-cols-2 gap-2">
        {options.map((o) => (
          <label key={o.by} className="flex cursor-pointer items-start gap-2.5 rounded-xl border border-white/20 bg-white/8 p-3 has-checked:border-ring has-checked:bg-ring/20 has-focus-visible:outline-2 has-focus-visible:outline-ring">
            <input type="radio" name="charge-by" className="mt-1 size-4 accent-[#74c5ff]" checked={value === o.by} onChange={() => onChange(o.by)} />
            <span>
              <span className="block font-semibold">{o.title}</span>
              <span className="block text-sm text-muted-foreground">{o.price}</span>
            </span>
          </label>
        ))}
      </div>
    </fieldset>
  )
}
