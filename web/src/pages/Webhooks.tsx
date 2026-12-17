import { Eye, Plus } from "lucide-react";
import { useCallback, useEffect, useState } from "react";

import { FailureModal } from "@/components/settings/FailureModal";
import { HookCard } from "@/components/webhooks/HookCard";
import { PreviewDialog } from "@/components/webhooks/PreviewDialog";
import { SaveDialog, type SaveAnswer } from "@/components/settings/SaveDialog";
import { SettingsBar } from "@/components/settings/SettingsBar";
import { Button } from "@/components/ui/button";
import { Column } from "@/components/ui/column";
import { Confirm } from "@/components/ui/confirm";
import { useFlash } from "@/lib/useFlash";
import { api, ApiError } from "@/lib/api";
import { plainCheck, useLeaveGuard } from "@/lib/settingsForm";
import { sentence } from "@/lib/format";
import type { Ask } from "@/lib/question";
import { describeChanges, hostOf, newDraft, toDraft, toEdits, toHook, type Draft, type HookEdit, type WebhooksView } from "@/lib/webhooks";

const SAVED_MS = 3000;

// webhook targets: list, editor, preview, test; Save writes config.yml, the running McWOD picks it up at once
export function Webhooks() {
  const [view, setView] = useState<WebhooksView | null>(null);
  const [hooks, setHooks] = useState<HookEdit[]>([]);
  const [open, setOpen] = useState<number | null>(null);
  const [previewing, setPreviewing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, flash] = useFlash<string>(SAVED_MS);
  const [asking, setAsking] = useState<Ask | null>(null);
  const [leave, setLeave] = useState<(() => void) | null>(null);

  const load = useCallback(
    () =>
      api.get<WebhooksView>("/webhooks").then(
        (v) => {
          setView(v);
          setHooks(toEdits(v.hooks));
          setOpen((o) => (o !== null && o < v.hooks.length ? o : null));
        },
        (e: unknown) => setError(e instanceof Error ? e.message : String(e)),
      ),
    [],
  );
  useEffect(() => {
    void load();
  }, [load]);

  const changes = describeChanges(view?.hooks ?? [], hooks);
  const dirty = changes.length > 0;
  useLeaveGuard(dirty, (proceed) => setLeave(() => proceed));

  const save = async (): Promise<boolean> => {
    setBusy(true);
    try {
      const edits = hooks.map((h) => ({ was: h.was, now: toHook(h.now) }));
      await api.put("/webhooks", { opened: view?.hooks, edits });
      // counts as loaded even if the reload fails, a second Save must not add a new one twice
      const now = edits.map((e) => e.now);
      setView((v) => v && { ...v, hooks: now });
      setHooks(toEdits(now));
      await load();
      flash("Saved.");
      return true;
    } catch (e) {
      setFailure(e instanceof ApiError && e.message ? e.message : "Could not save.");
      return false;
    } finally {
      setBusy(false);
    }
  };

  if (!view) return <p className="text-center text-sm text-muted">{error ?? "Loading..."}</p>;
  // reads again too: after "changed elsewhere" the page must not stay on the old list
  const cancel = async () => {
    setHooks(toEdits(view.hooks));
    setBusy(true);
    await load();
    setBusy(false);
  };
  const answerLeave = async (a: SaveAnswer, go: () => void) => {
    setLeave(null);
    if (a.kind === "discard") setHooks(toEdits(view.hooks));
    if (a.kind === "discard" || (a.kind === "save" && (await save()))) go();
  };
  const edit = (at: number, d: Draft) => setHooks(hooks.map((h, i) => (i === at ? { ...h, now: d } : h)));
  const add = () => {
    setHooks([...hooks, { was: null, now: newDraft(view.fields) }]);
    setOpen(hooks.length);
  };
  const remove = (at: number) => {
    setHooks(hooks.filter((_, i) => i !== at));
    setOpen(null);
  };
  const ask = (at: number): Ask => {
    const h = hooks[at]!.now;
    return { title: "Delete webhook?", subject: `${sentence(h.format)} ${hostOf(h.url)}`, text: "It sends nothing any more once you save.", yes: "Delete", danger: true, run: () => remove(at) };
  };

  return (
    <>
      <SettingsBar count={changes.length} changes={changes} notice={notice} busy={busy} onCancel={() => void cancel()} onSave={() => void save()} />
      {/* locked while saving or reloading: the fresh list replaces this one */}
      <div inert={busy}>
        <Column>
          <div className="flex flex-wrap gap-3">
            <Button onClick={add}>
              <Plus className="size-4" /> Add webhook
            </Button>
            {hooks.length > 0 && (
              <Button onClick={() => setPreviewing(true)}>
                <Eye className="size-4" /> Preview webhooks
              </Button>
            )}
          </div>
          {hooks.length === 0 && <p className="text-sm text-muted">No webhooks yet. Add one to get messages in Discord, ntfy or your own receiver.</p>}
          {hooks.map((h, i) => {
            const was = h.was === null ? undefined : toDraft(view.hooks[h.was]!);
            return <HookCard key={i} draft={h.now} was={was} view={view} open={open === i} onOpen={(o) => setOpen(o ? i : null)} onChange={(d) => edit(i, d)} onDelete={() => setAsking(ask(i))} />;
          })}
        </Column>
      </div>
      <PreviewDialog open={previewing} hooks={hooks.map((h) => h.now)} onClose={() => setPreviewing(false)} />
      <Confirm ask={asking} onClose={() => setAsking(null)} />
      <FailureModal text={failure} onClose={() => setFailure(null)} />
      {leave && <SaveDialog check={plainCheck(changes)} running={false} leaving onAnswer={(a) => void answerLeave(a, leave)} />}
    </>
  );
}
