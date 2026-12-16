import { Switch as BaseSwitch } from "@base-ui/react/switch";

// on/off as a block lever; --on is the colour of the row: green = active, orange = not yet
export function Switch({ id, label, checked, onChange, disabled }: { id?: string; label: string; checked: boolean; onChange: (on: boolean) => void; disabled?: boolean }) {
  return (
    <BaseSwitch.Root id={id} aria-label={label} checked={checked} onCheckedChange={onChange} disabled={disabled} className="edge edge-pressed flex h-8 w-16 shrink-0 cursor-pointer items-center bg-ground transition-colors duration-100 data-checked:bg-(--on) data-disabled:cursor-not-allowed">
      <BaseSwitch.Thumb className="edge -ml-[3px] size-8 bg-(--off) transition-transform duration-100 motion-reduce:transition-none data-checked:translate-x-8 data-checked:bg-ink" />
    </BaseSwitch.Root>
  );
}
