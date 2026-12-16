import { SwitchField } from "@/components/ui/switch-field";
import { TextField } from "@/components/ui/text-field";
import type { Setup } from "@/lib/useSetup";

// stop the server and sleep the PC when nobody plays; the minutes are greyed out while it is off
export function SleepStep({ s }: { s: Setup }) {
  const on = s.draft.sleep_enabled;
  return (
    <>
      <SwitchField label="Enable auto-sleep" info="When nobody plays, McWOD stops the server and puts the PC to sleep. It wakes up again as soon as someone joins." checked={on} onChange={(v) => s.setFlag("sleep_enabled", v)} />
      <TextField
        label="Minutes without activity"
        type="number"
        min={1}
        inputMode="numeric"
        hint={on ? "The server goes to sleep after this long" : "Turn on auto-sleep first"}
        disabled={!on}
        value={s.draft.sleep_idle_minutes || ""}
        onChange={(e) => s.setMinutes(e.target.value)}
        error={s.problemOf("minutes")}
      />
      <SwitchField label="Auto Update" info="McWOD installs a new version by itself two days after its release, when nobody plays. A new major version is only reported, you start it yourself." checked={s.draft.update_auto} onChange={(v) => s.setFlag("update_auto", v)} />
    </>
  );
}
