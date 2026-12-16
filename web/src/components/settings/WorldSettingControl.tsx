import { ChoiceCards } from "@/components/ui/choice-cards";
import { Dropdown } from "@/components/ui/dropdown";
import { NumberSlider } from "@/components/ui/number-slider";
import { Switch } from "@/components/ui/switch";
import type { Setting } from "@/data/gameSettings";
import { choiceIcons } from "@/lib/choiceIcons";

export function WorldSettingControl({ setting, id, value, disabled, onChange }: { setting: Setting; id: string; value: string; disabled: boolean; onChange: (v: string) => void }) {
  const { kind, label, choices = [], scale = 1 } = setting;
  if (kind === "switch") return <Switch id={id} label={label} checked={value === "true"} onChange={(on) => onChange(String(on))} disabled={disabled} />;
  if (kind === "number") return <NumberSlider id={id} label={label} value={Number(value) / scale} min={setting.min!} max={setting.max!} slideTo={setting.slideTo} unit={setting.unit} disabled={disabled} onChange={(n) => onChange(String(n * scale))} />;
  if (kind === "cards") return <ChoiceCards label={label} cards={choices.map((c) => ({ ...c, icon: choiceIcons[c.value] }))} value={value} disabled={disabled} onChange={onChange} />;
  if (kind === "text") return <input id={id} value={value} disabled={disabled} onChange={(e) => onChange(e.target.value)} autoComplete="off" spellCheck={false} placeholder={setting.placeholder ?? "https://"} className="edge h-12 w-full bg-ground px-3 font-mono text-base text-(--value) placeholder:text-muted" />;
  const slot = (v: string) => <span className="font-mono text-base">{v}</span>;
  return (
    <Dropdown label={label} items={choices.map((c) => ({ ...c, slot: setting.plain ? undefined : slot(c.value) }))} value={value} onChange={onChange} disabled={disabled} className="bg-ground text-(--value) sm:max-w-96">
      {!setting.plain && <span className="px-1">{slot(value)}</span>}
      <span className="truncate">{choices.find((c) => c.value === value)?.label}</span>
    </Dropdown>
  );
}
