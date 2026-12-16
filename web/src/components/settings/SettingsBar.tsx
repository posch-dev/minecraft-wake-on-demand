import { ActionButton } from "@/components/ui/action-button";
import { Button } from "@/components/ui/button";
import { Hint } from "@/components/ui/hint";

// sticky top right: N unsaved changes (list on hover or tap), Cancel while dirty, Save (grey without changes); target = for whom it saves
export function SettingsBar({ count, changes, notice, busy, invalid = 0, target, onCancel, onSave }: { count: number; changes: string[]; notice: string | null; busy: boolean; invalid?: number; target?: string; onCancel: () => void; onSave: () => void }) {
  return (
    <div className="sticky -top-4 z-20 -mt-4 -ml-(--ml) -mr-(--mr) mb-4 flex flex-wrap items-center justify-end gap-2 border-b border-line bg-ground pr-(--mr) pl-(--ml) py-3 sm:-top-6 sm:-mt-6 sm:mb-6 sm:gap-x-3">
      {notice && (
        <p role="status" className="mr-auto text-sm font-bold text-grass-hi">
          {notice}
        </p>
      )}
      {count > 0 && (
        <Hint short={`${count} unsaved change${count === 1 ? "" : "s"}`} detail={changes.join("\n")} className="inline-flex min-h-11 items-center text-sm font-bold text-amber tabular-nums">
          {count} unsaved<span className="hidden whitespace-pre sm:inline"> change{count === 1 ? "" : "s"}</span>
        </Hint>
      )}
      {invalid > 0 && (
        <p role="status" className="text-sm font-bold text-blood tabular-nums">
          {invalid} invalid<span className="hidden whitespace-pre sm:inline"> value{invalid === 1 ? "" : "s"}</span>
        </p>
      )}
      {count + invalid > 0 && <Button onClick={onCancel} disabled={busy}>Cancel</Button>}
      <ActionButton kind="main" onClick={onSave} disabled={count === 0 || busy || invalid > 0}>
        {target ? "Save for " + target : "Save"}
      </ActionButton>
    </div>
  );
}
