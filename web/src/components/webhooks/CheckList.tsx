import { useId } from "react";

import { CheckBox } from "@/components/ui/check-box";

export function CheckList({ items, on, onToggle, label }: { items: { id: string; text: string }[]; on: (id: string) => boolean; onToggle: (id: string, value: boolean) => void; label: string }) {
  const base = useId();
  return (
    <div role="group" aria-label={label} className="grid gap-x-4 sm:grid-cols-2">
      {items.map((it) => {
        const id = base + it.id;
        return (
          <label key={it.id} htmlFor={id} className="flex min-h-11 cursor-pointer items-center gap-3 text-sm">
            <CheckBox id={id} label={it.text} checked={on(it.id)} onChange={(v) => onToggle(it.id, v)} />
            <span className="min-w-0 break-words">{it.text}</span>
          </label>
        );
      })}
    </div>
  );
}
