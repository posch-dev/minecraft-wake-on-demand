import type { ReactNode } from "react";

import { FailureModal } from "@/components/settings/FailureModal";
import { Card } from "@/components/ui/card";
import { Column } from "@/components/ui/column";
import { cn } from "@/lib/cn";
import { type Edits, type Field, type useSettingsForm } from "@/lib/settingsForm";
import { useSaveQuestions } from "@/lib/useSaveQuestions";
import { overlaps, parseWindow } from "@/lib/timeWindow";
import { arrange, restartText, type Layout, type Section } from "@/lib/settingsLayout";
import { AdvancedCard } from "./AdvancedCard";
import { RestartNote } from "./RestartNote";
import { SaveDialog } from "./SaveDialog";
import { SettingField } from "./SettingField";
import { SettingList } from "./SettingList";
import { SettingsBar } from "./SettingsBar";

export function SettingsView({ form, fields, layout = {}, running, restartName, top, target }: { form: ReturnType<typeof useSettingsForm>; fields: Field[]; layout?: Layout; running: boolean; restartName?: string; top?: ReactNode; target?: string }) {
  const { page, values, check } = form;
  const q = useSaveQuestions<Edits>({
    dirty: form.dirty,
    prepare: async () => {
      const fresh = await form.freshCheck();
      if (!fresh) throw new Error("Could not check the changes.");
      return fresh;
    },
    save: form.save,
    discard: form.cancel,
  });

  if (!page) return <p className="text-center text-sm text-muted">{form.loadError ?? "Loading..."}</p>;
  if (!page.ready) return <Card className="mx-auto max-w-xl"><p>{page.note}</p></Card>;

  const { cards, advanced } = arrange(page.groups, fields, layout, page.fields);
  const rareFields = advanced.flatMap((s) => s.fields);
  const rare = rareFields.map((f) => f.id);
  // one line for the whole Advanced card, only with exceptions one per part
  const allWait = rareFields.every((f) => f.restart);
  const rows = (s: Section, note = true) => (
    <>
      {note && <RestartNote text={restartText(s.fields, restartName)} />}
      <SettingList
        items={s.fields}
        row={(f) => <SettingField field={f} other={f.window ? (values[f.id === "forced-on" ? "forced-off" : "forced-on"] ?? "") : undefined} value={values[f.id] ?? f.value} locked={(check ? check.locks[f.id] : f.lock) ?? null} unsaved={form.edited.includes(f.id)} warning={check?.field_warnings[f.id]} error={errors[f.id]} onChange={(v) => form.set(f.id, v)} />}
      />
    </>
  );
  // forced on wins, so both windows may not share time; the server would refuse it too, this shows it before
  const [on, off] = [parseWindow(values["forced-on"] ?? ""), parseWindow(values["forced-off"] ?? "")];
  const clash: Record<string, string> = on && off && overlaps(on, off) ? { "forced-on": "outside the forced off window", "forced-off": "outside the forced on window" } : {};
  const errors = { ...check?.errors, ...clash };
  const labels = [...fields.filter((f) => form.edited.includes(f.id)).map((f) => f.label), ...form.staged];
  // the server check does not know pending images
  const shown = check ? [...check.changes, ...form.staged] : labels;
  return (
    <>
      <SettingsBar count={shown.length} changes={shown} notice={form.notice} busy={form.saving} invalid={Object.keys(errors).length} target={target} onCancel={q.cancel} onSave={() => void q.ask()} />
      <Column>
        {top}
        {cards.map((s) => (
          <Card key={s.id} title={s.title}>
            {s.note && <p className={cn("-mt-2 mb-4 text-xs", s.fields.length ? "text-muted" : "font-bold text-amber")}>{s.note}</p>}
            {rows(s)}
          </Card>
        ))}
        {advanced.length > 0 && (
          <AdvancedCard ids={rare} unsaved={form.edited.filter((id) => rare.includes(id)).length}>
            {allWait && <RestartNote text={restartText(rareFields, restartName)} />}
            <div className={cn("flex flex-col gap-5", allWait && "mt-5")}>
              {advanced.map((s) => (
                <section key={s.id}>
                  {advanced.length > 1 && <h3 className={cn("text-sm font-bold text-muted", allWait ? "mb-1" : "mb-4")}>{s.title}</h3>}
                  {rows(s, !allWait)}
                </section>
              ))}
            </div>
          </AdvancedCard>
        )}
        {page.note && <p className="text-sm text-muted">{page.note}</p>}
      </Column>
      {q.asking && <SaveDialog key={q.asking.id} check={q.asking.check} running={running} restartName={restartName} leaving={!!q.asking.leave} onAnswer={(a) => void q.answer(a)} />}
      <FailureModal text={q.failure} onClose={q.closeFailure} />
    </>
  );
}
