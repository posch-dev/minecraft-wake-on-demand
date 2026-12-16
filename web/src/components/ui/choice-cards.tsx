import { Radio } from "@base-ui/react/radio";
import { RadioGroup } from "@base-ui/react/radio-group";
import type { LucideIcon } from "lucide-react";

interface ChoiceCard {
  value: string;
  label: string;
  icon: LucideIcon;
}

// pick one of a few, each with a picture; two per row on the phone, four on wide screens
export function ChoiceCards({ label, cards, value, disabled, onChange }: { label: string; cards: ChoiceCard[]; value: string; disabled?: boolean; onChange: (v: string) => void }) {
  return (
    <RadioGroup value={value} onValueChange={(v) => onChange(String(v))} disabled={disabled} aria-label={label} className="grid grid-cols-2 gap-2 lg:grid-cols-4">
      {cards.map(({ value: v, label: name, icon: Icon }) => (
        <Radio.Root key={v} value={v} className="edge flex h-14 cursor-pointer select-none items-center gap-2 bg-raised px-3 text-sm font-bold hover:bg-line data-checked:edge-pressed data-checked:bg-(--on) data-checked:text-on-solid data-disabled:cursor-not-allowed">
          <Icon className="size-5 shrink-0" />
          {name}
        </Radio.Root>
      ))}
    </RadioGroup>
  );
}
