import { NumberField } from "@base-ui/react/number-field";
import { useState } from "react";

import { rangeHint } from "@/lib/rangeHint";
import { Slider } from "./slider";

// a number in a range: drag, or type it; slideTo = end of the track when typing may go further
export function NumberSlider({ id, label, value, min, max, slideTo = max, unit, disabled, onChange }: { id?: string; label: string; value: number; min: number; max: number; slideTo?: number; unit?: string; disabled?: boolean; onChange: (v: number) => void }) {
  const [typed, setTyped] = useState("");
  const hint = rangeHint(typed, min, max);
  return (
    <div>
      <div className="flex items-center gap-3 sm:gap-4">
        <div className="min-w-0 flex-1">
          <Slider label={label} value={Math.min(value, slideTo)} onChange={(n) => (setTyped(""), onChange(n))} min={min} max={slideTo} step={1} disabled={disabled} />
        </div>
        <NumberField.Root id={id} value={value} onValueChange={(n) => n !== null && onChange(n)} min={min} max={max} format={{ useGrouping: false }} disabled={disabled} className="relative w-28 shrink-0">
          <NumberField.Input onInput={(e) => setTyped(e.currentTarget.value)} aria-label={unit ? `${label} (${unit})` : label} className="edge h-11 w-full bg-ground px-2.5 font-mono text-base text-(--value) tabular-nums data-disabled:cursor-not-allowed" />
          <span aria-hidden className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-xs text-muted">{unit}</span>
        </NumberField.Root>
      </div>
      {hint && <p role="status" className="mt-1 text-right text-xs font-bold text-amber">{hint}</p>}
    </div>
  );
}
