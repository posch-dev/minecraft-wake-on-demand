import { Checkbox } from "@base-ui/react/checkbox";
import { Check } from "lucide-react";

// one tick of a multiple choice; on/off settings take the Switch
export function CheckBox({ id, label, checked, onChange }: { id?: string; label: string; checked: boolean; onChange: (on: boolean) => void }) {
  return (
    <Checkbox.Root id={id} aria-label={label} checked={checked} onCheckedChange={onChange} className="edge flex size-7 shrink-0 cursor-pointer items-center justify-center bg-ground data-checked:bg-(--on)">
      <Checkbox.Indicator>
        <Check className="size-5 text-on-solid" strokeWidth={4} />
      </Checkbox.Indicator>
    </Checkbox.Root>
  );
}
