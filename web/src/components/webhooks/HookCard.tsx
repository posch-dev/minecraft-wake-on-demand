import { Collapsible } from "@base-ui/react/collapsible";
import { ChevronRight, Trash2 } from "lucide-react";

import { SettingField } from "@/components/settings/SettingField";
import { SettingRow } from "@/components/settings/SettingRow";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Switch } from "@/components/ui/switch";
import { FORMATS, TOPICS, changedKeys, field, title, topicOn, where, withTopic, type Draft, type WebhooksView } from "@/lib/webhooks";

import { HookAdvanced } from "./HookAdvanced";
import { HookTest } from "./HookTest";

const FIELDS = {
  format: field("format", "Format", "choice", { options: FORMATS, note: "Discord = a channel webhook. Ntfy = a topic URL. JSON = your own receiver." }),
  url: field("url", "URL", "text", { secret: true, note: "Where the messages go. Looks like a secret, so it stays hidden." }),
  token: field("token", "Token", "text", { secret: true, note: "Only if your ntfy topic needs a login." }),
};
const PENDING = "[--off:var(--color-amber)] [--on:var(--color-amber)] [--value:var(--color-amber)]";

// one target as a box that opens: closed it shows name, where it goes and the switch, open it holds its settings; orange = not saved yet
export function HookCard({ draft, was, view, open, onOpen, onChange, onDelete }: { draft: Draft; was: Draft | undefined; view: WebhooksView; open: boolean; onOpen: (open: boolean) => void; onChange: (d: Draft) => void; onDelete: () => void }) {
  const set = <K extends keyof Draft>(k: K, v: Draft[K]) => onChange({ ...draft, [k]: v });
  // a new target is marked once on its header, not row by row
  const changed = was ? changedKeys(was, draft) : new Set<keyof Draft>();
  const pending = !was || changed.size > 0;
  return (
    <Collapsible.Root open={open} onOpenChange={onOpen} className={`edge bg-panel ${pending ? PENDING : ""}`}>
      <div className="flex items-center gap-3 px-3 sm:px-4">
        <Collapsible.Trigger className="group flex min-h-16 min-w-0 flex-1 cursor-pointer items-center gap-3 text-left">
          <ChevronRight className="size-5 shrink-0 text-muted transition-transform group-data-panel-open:rotate-90" />
          <span className="min-w-0 flex-1">
            <span className="flex items-center gap-2 font-bold">
              {title(draft)}
              {pending && <Badge tone="waiting">{was ? "Unsaved" : "New"}</Badge>}
            </span>
            <span className="flex flex-wrap gap-x-3 text-xs text-muted">
              <span className="min-w-0 truncate">{where(draft)}</span>
              <span className="tabular-nums">{draft.events.length} {draft.events.length === 1 ? "event" : "events"}</span>
            </span>
          </span>
        </Collapsible.Trigger>
        <Switch label={`${title(draft)} enabled`} checked={draft.enabled} onChange={(on) => set("enabled", on)} />
      </div>
      <Collapsible.Panel>
        <div className="px-3 pb-4 sm:px-4">
          <SettingField field={FIELDS.format} value={draft.format} locked={null} unsaved={changed.has("format")} onChange={(v) => set("format", v)} />
          <SettingField field={FIELDS.url} value={draft.url} locked={null} unsaved={changed.has("url")} onChange={(v) => set("url", v)} />
          {draft.format === "ntfy" && <SettingField field={FIELDS.token} value={draft.token} locked={null} unsaved={changed.has("token")} onChange={(v) => set("token", v)} />}
          {TOPICS.map((t) => (
            <SettingRow key={t.id} id={t.id} label={t.label} info={t.info} fit="inline" unsaved={!!was && topicOn(was.events, t) !== topicOn(draft.events, t)}>
              <Switch label={t.label} checked={topicOn(draft.events, t)} onChange={(on) => set("events", withTopic(draft.events, t, on))} />
            </SettingRow>
          ))}
          <HookTest draft={draft} />
          <HookAdvanced draft={draft} changed={changed} view={view} set={set} />
          <div className="mt-4 flex justify-end">
            <Button kind="danger" onClick={onDelete}>
              <Trash2 className="size-4" /> Delete
            </Button>
          </div>
        </div>
      </Collapsible.Panel>
    </Collapsible.Root>
  );
}
