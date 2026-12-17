import { useEffect, useState } from "react";

import { FailureModal } from "@/components/settings/FailureModal";
import { AdvancedCard } from "@/components/settings/AdvancedCard";
import { RestartNote } from "@/components/settings/RestartNote";
import { SaveDialog } from "@/components/settings/SaveDialog";
import { SettingsBar } from "@/components/settings/SettingsBar";
import { WorldSettingList } from "@/components/settings/WorldSettingList";
import { Card } from "@/components/ui/card";
import { Column } from "@/components/ui/column";
import { advanced, groups, type Setting } from "@/data/gameSettings";
import { useDashboard, useOnServerChange } from "@/lib/live";
import { useVersions, withVersions } from "@/lib/versions";
import type { Check } from "@/lib/settingsForm";
import { changesOf, checkEdits, dropEdits, reloadFields, saveEdits, saveTarget, unlisted, useWorldState, visible, type Edits } from "@/lib/worldSettings";
import { useSaveQuestions } from "@/lib/useSaveQuestions";

const CHECK_DELAY_MS = 250;

export function GameSettings() {
  const state = useWorldState();
  const [checked, setChecked] = useState<Check["errors"]>({});
  const { view } = useDashboard();
  const { edits } = state;
  const changes = changesOf(state);
  const type = state.fields?.type ? (state.edits.type ?? state.fields.type.value) : undefined;
  const versions = useVersions(type);
  const withVer = (s: Setting) => (state.fields?.version ? withVersions(s, versions, [state.fields.version.value, state.edits.version]) : s);
  const seldom = [...advanced.settings, ...unlisted(state)];
  const rare = seldom.map((s) => s.id);
  // reload when the server changes state; edits stay, the store only swaps the saved values
  useOnServerChange(view, () => void reloadFields());
  const target = saveTarget(state);
  // the server marks what a restart would apply, for a world nobody plays that is nothing
  const waits = (ids: string[]) => ids.some((id) => state.fields?.[id]?.restart);

  const errors = Object.fromEntries(Object.entries(checked).filter(([id]) => id in edits));
  useEffect(() => {
    if (Object.keys(edits).length === 0) return;
    let stale = false;
    const id = setTimeout(() => void checkEdits(edits).then((c) => !stale && setChecked(c.errors), () => {}), CHECK_DELAY_MS);
    return () => {
      stale = true;
      clearTimeout(id);
    };
  }, [edits]);

  const q = useSaveQuestions<Edits>({
    dirty: changes.length > 0,
    prepare: async (leave) => {
      const check = await checkEdits(edits);
      setChecked(check.errors);
      // a bad value shows at its field; leaving still asks, for Discard
      return leave || Object.keys(check.errors).length === 0 ? { check: { ...check, changes }, edits } : null;
    },
    save: (e, restart, check) => saveEdits(e, restart, !!check.addons),
    discard: dropEdits,
  });

  if (!state.fields) return <p className="text-center text-sm text-muted">{state.error ?? "Loading..."}</p>;

  return (
    <>
      <SettingsBar count={changes.length} changes={changes} notice={q.checking ? "Checking..." : null} busy={q.saving} invalid={Object.keys(errors).length} target={target} onCancel={q.cancel} onSave={() => void q.ask()} />
      <Column>
        {groups.map((g) => {
          const settings = visible(state, g.settings.map(withVer));
          return (
            settings.length > 0 && (
              <Card key={g.id} title={g.title}>
                {waits(settings.map((s) => s.id)) && <RestartNote />}
                <WorldSettingList settings={settings} errors={errors} />
              </Card>
            )
          );
        })}
        <AdvancedCard ids={rare} unsaved={rare.filter((id) => id in state.edits).length}>
          {waits(rare) && <RestartNote />}
          <WorldSettingList settings={visible(state, seldom)} errors={errors} />
        </AdvancedCard>
      </Column>
      {q.asking && <SaveDialog key={q.asking.id} check={q.asking.check} running={view?.layout === "Online"} leaving={!!q.asking.leave} target={target} onAnswer={(a) => void q.answer(a)} />}
      <FailureModal text={q.failure} onClose={q.closeFailure} />
    </>
  );
}
