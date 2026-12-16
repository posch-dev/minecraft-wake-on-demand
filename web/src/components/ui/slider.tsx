import { Slider as BaseSlider } from "@base-ui/react/slider";

// one value on a track: drag, tap on the track or arrow keys; same look everywhere
export function Slider({ label, value, onChange, min = 0, max = 1, step = 0.01, disabled }: { label: string; value: number; onChange: (v: number) => void; min?: number; max?: number; step?: number; disabled?: boolean }) {
  return (
    <BaseSlider.Root value={value} onValueChange={(v) => onChange(Array.isArray(v) ? v[0] : v)} min={min} max={max} step={step} disabled={disabled}>
      <BaseSlider.Control className="flex h-11 w-full touch-none items-center">
        <BaseSlider.Track className="edge h-4 w-full bg-ground">
          <BaseSlider.Indicator className="h-full! bg-(--on)" />
          <BaseSlider.Thumb aria-label={label} className="edge size-7 bg-raised hover:bg-line focus-visible:outline-sky" />
        </BaseSlider.Track>
      </BaseSlider.Control>
    </BaseSlider.Root>
  );
}
