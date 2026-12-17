import { Button } from "@/components/ui/button";

// one pick out of a few: buttons as a radio group, the picked one in the main look; label is read by screen readers and shown small
export function ChoiceRow<T extends string>({ label, values, value, onPick, titles }: { label: string; values: readonly T[]; value: T; onPick: (v: T) => void; titles?: Record<string, string> }) {
  return (
    <div role="radiogroup" aria-label={label} className="flex flex-wrap items-center gap-2">
      <span aria-hidden className="w-12 text-xs text-muted">
        {label}
      </span>
      {values.map((v) => (
        <Button key={v} role="radio" aria-checked={value === v} kind={value === v ? "main" : "normal"} title={titles?.[v]} className="px-2 capitalize sm:px-3" onClick={() => onPick(v)}>
          {v === "cli" ? "CLI" : v}
        </Button>
      ))}
    </div>
  );
}
