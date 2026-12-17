import { useEffect } from "react";

import { SettingsView } from "@/components/settings/SettingsView";
import { useDashboard, useOnServerChange } from "@/lib/live";
import { useSettingsForm } from "@/lib/settingsForm";
import { wantedField } from "@/lib/fieldFocus";
import { movedField } from "@/lib/worldSettings";
import type { Layout } from "@/lib/settingsLayout";

const LAYOUT: Layout = {
  first: ["server", "admin", "security"],
  advanced: ["technical"],
};

// the server settings: RAM, properties groups, gameplay per world; layout and saving come from SettingsView
export function Server() {
  const form = useSettingsForm("/server");
  const { view } = useDashboard();
  // reload when the server changes state, but never over unsaved edits
  useOnServerChange(view, () => {
    if (!form.dirty) void form.reload();
  });

  // an old #/server?field= link to a field that moved to Game settings (the server says which)
  const moved = movedField(form.page?.fields, wantedField());
  const asked = wantedField();
  useEffect(() => {
    if (moved) location.replace("#/game-settings?field=" + encodeURIComponent(moved.id));
    else if (asked === "white-list" || asked === "enforce-whitelist") location.replace("#/players?field=" + asked);
  }, [moved, asked]);

  const fields = (form.page?.fields ?? []).filter((f) => !f.game && f.id !== "white-list" && f.id !== "enforce-whitelist").map((f) => {
    if (f.id === "enable-query") return { ...f, note: "Lets tools ask the server for its player list and MOTD." };
    return f;
  });
  const running = view ? view.layout === "Online" : !!form.page?.running;
  return <SettingsView form={form} fields={fields} layout={LAYOUT} running={running} />;
}
