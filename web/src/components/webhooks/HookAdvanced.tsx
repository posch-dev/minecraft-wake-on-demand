import { Collapsible } from "@base-ui/react/collapsible";
import { ChevronRight } from "lucide-react";

import { SettingField } from "@/components/settings/SettingField";
import { SettingRow } from "@/components/settings/SettingRow";
import { Button } from "@/components/ui/button";
import { NameChips } from "@/components/ui/name-chips";
import { STYLES, field, toHook, type Draft, type WebhooksView } from "@/lib/webhooks";

import { CheckList } from "./CheckList";

const STYLE = field("style", "Style", "choice", { options: STYLES, note: "How the messages look: plain words, with symbols, or with emoji." });
const label = (event: string) => event.replaceAll("_", " ");
const toggle = (list: string[], id: string, on: boolean) => (on ? [...list.filter((x) => x !== id), id] : list.filter((x) => x !== id));

export function HookAdvanced({ draft, changed, view, set }: { draft: Draft; changed: Set<keyof Draft>; view: WebhooksView; set: <K extends keyof Draft>(k: K, v: Draft[K]) => void }) {
  return (
    <Collapsible.Root className="mt-2 border-t border-line pt-2">
      <Collapsible.Trigger className="group flex min-h-11 w-full cursor-pointer items-center gap-2 text-sm font-bold hover:text-grass-hi">
        <ChevronRight className="size-4 transition-transform group-data-panel-open:rotate-90" />
        Advanced
      </Collapsible.Trigger>
      <Collapsible.Panel>
        {draft.format !== "json" && <SettingField field={STYLE} value={draft.style} locked={null} unsaved={changed.has("style")} onChange={(v) => set("style", v)} />}
        <SettingRow
          id="players"
          label="Only for these players"
          controlId="webhook-players"
          info="Join and leave messages are sent only for the players listed here. Empty = for everyone. All other events are not affected."
          fit="wide"
          unsaved={changed.has("players")}
        >
          <NameChips id="webhook-players" label="Only for these players" names={toHook(draft).players} placeholder="Everyone" onChange={(names) => set("players", names.join(", "))} />
        </SettingRow>
        <h3 className="mt-4 mb-1 text-sm font-bold text-(--value)">Message parts</h3>
        <CheckList
          label="Message parts"
          items={view.fields.map((f) => ({ id: f, text: f }))}
          on={(f) => draft.fields.includes(f)}
          // the last one stays: an empty list in the config would mean the default parts
          onToggle={(f, on) => (on || draft.fields.length > 1) && set("fields", toggle(draft.fields, f, on))}
        />
        {view.groups.map((g) => {
          const count = g.events.filter((e) => draft.events.includes(e)).length;
          const all = (on: boolean) => set("events", on ? [...new Set([...draft.events, ...g.events])] : draft.events.filter((e) => !g.events.includes(e)));
          return (
            <div key={g.name} className="mt-4">
              <div className="mb-1 flex flex-wrap items-center gap-2">
                <h3 className="mr-auto text-sm font-bold">
                  {g.name} events <span className="font-normal text-muted tabular-nums">{count}/{g.events.length}</span>
                </h3>
                <Button onClick={() => all(true)} disabled={count === g.events.length}>
                  All
                </Button>
                <Button onClick={() => all(false)} disabled={count === 0}>
                  None
                </Button>
              </div>
              <CheckList label={g.name} items={g.events.map((e) => ({ id: e, text: label(e) }))} on={(e) => draft.events.includes(e)} onToggle={(e, on) => set("events", toggle(draft.events, e, on))} />
            </div>
          );
        })}
      </Collapsible.Panel>
    </Collapsible.Root>
  );
}
