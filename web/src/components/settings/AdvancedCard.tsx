import { Collapsible } from "@base-ui/react/collapsible";
import { ChevronDown } from "lucide-react";
import { useEffect, useState, type ReactNode } from "react";

import { wantedField } from "@/lib/fieldFocus";

// folded card for what is seldom changed, always the last one; opens by itself for a link to one of its fields
export function AdvancedCard({ ids, unsaved, children }: { ids: string[]; unsaved: number; children: ReactNode }) {
  const asked = () => ids.includes(wantedField() ?? "");
  const [open, setOpen] = useState(asked);
  useEffect(() => {
    const check = () => asked() && setOpen(true);
    addEventListener("hashchange", check);
    return () => removeEventListener("hashchange", check);
  });
  return (
    <Collapsible.Root open={open} onOpenChange={setOpen} render={<section className="edge bg-panel" />}>
      <Collapsible.Trigger className="group flex w-full cursor-pointer items-center gap-3 p-4 hover:bg-raised sm:px-5">
        <h2 className="heading-pixel text-[0.7rem] text-muted">Advanced</h2>
        <span className="ml-auto text-xs font-bold text-amber tabular-nums">{unsaved > 0 && `${unsaved} unsaved`}</span>
        <ChevronDown className="size-5 text-muted group-data-panel-open:rotate-180" />
      </Collapsible.Trigger>
      <Collapsible.Panel className="px-4 pt-2 pb-4 sm:px-5">{children}</Collapsible.Panel>
    </Collapsible.Root>
  );
}
