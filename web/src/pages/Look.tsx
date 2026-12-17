import { useState } from "react";

import { CropDialog } from "@/components/look/CropDialog";
import { IconPopup } from "@/components/look/IconPopup";
import { ListPreview } from "@/components/look/ListPreview";
import { MotdEditor } from "@/components/look/MotdEditor";
import { SettingField } from "@/components/settings/SettingField";
import { SettingsView } from "@/components/settings/SettingsView";
import { Card } from "@/components/ui/card";
import { useLookPreview, useStagedIcons, type LookState } from "@/lib/look";
import { useSettingsForm } from "@/lib/settingsForm";
import { look, lookTarget } from "@/lib/lookTarget";
import { useWorldState } from "@/lib/worldSettings";
import { shownName } from "@/lib/worldName";

// both are edited through the pencils on the preview
const popups = new Set(["icon-source", "motd-online", "motd-asleep", "motd-waking"]);
// icon and MOTD of the server list per state, edited through the preview; the rest of the look below
export function Look() {
  const state = useWorldState();
  const { world, worlds } = state;
  // one world has nothing to tell apart; the server takes the playing one then
  const target = worlds.length > 1 ? world.id : undefined;
  const { icons, put, staged } = useStagedIcons(target);
  const form = useSettingsForm("/look", target, staged);
  const { preview } = useLookPreview(form.values, false, target);
  const [icon, setIcon] = useState<LookState | null>(null);
  const [dropped, setDropped] = useState<{ state: LookState; file: File } | null>(null);
  const [motd, setMotd] = useState<LookState | null>(null);
  // same MOTD in every state: one text, the online one
  const motdId = motd && (form.values["motd-mode"] === "per-state" ? `motd-${motd}` : "motd-online");
  const label = !target ? "MOTD" : `MOTD of ${shownName(world.name)}`;
  const field = (id: string, compact?: boolean) => {
    const f = form.page?.fields.find((x) => x.id === id);
    return f && <SettingField compact={compact} field={{ ...f, dropdown: true }} value={form.values[id] ?? f.value} locked={(form.check ? form.check.locks[id] : f.lock) ?? null} unsaved={form.edited.includes(id)} warning={form.check?.field_warnings[id]} error={form.check?.errors[id]} onChange={(v) => form.set(id, v)} />;
  };
  const top = (
    <>
      <ListPreview preview={preview} values={form.values} title="Server list" edit={{ icon: setIcon, drop: (state, file) => setDropped({ state, file }), motd: setMotd, staged: icons, world: target }} />
      <CropDialog file={dropped?.file ?? null} onClose={() => setDropped(null)} onSave={async (png) => (dropped && (dropped.state === "online" && form.set("icon-source", "custom"), put(dropped.state, png)), null)} />
      <IconPopup key={icon} state={icon} values={form.values} preview={preview} world={target} staged={icons} onSource={(v) => form.set("icon-source", v)} onPut={put} onClose={() => setIcon(null)} />
      {motdId && <MotdEditor open title={label} value={form.values[motdId] ?? ""} onClose={() => setMotd(null)} onApply={(v) => form.set(motdId, v)} />}
      {form.page?.ready && (
        <Card title="Server look">
          <div className="grid gap-x-3 sm:grid-cols-[1fr_1fr_1.6fr]">{look.slice(0, 3).map((id) => <div key={id} className="min-w-0">{field(id, id === "badge-dot")}</div>)}</div>
          {field("motd-mode")}
        </Card>
      )}
    </>
  );
  return <SettingsView form={form} fields={(form.page?.fields ?? []).filter((f) => !popups.has(f.id) && !look.includes(f.id))} running={false} top={top} target={lookTarget(state, form.edited)} />;
}
