import { useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { DialogActions } from "@/components/ui/dialog-actions";
import { Modal } from "@/components/ui/modal";
import { ActionButton } from "@/components/ui/action-button";
import { perform, type Note } from "@/lib/actions";
import { useDashboard } from "@/lib/live";
import type { Check } from "@/lib/settingsForm";
import { folderName, shownName } from "@/lib/worldName";
import { ChangeList } from "./ChangeList";

export type SaveAnswer = { kind: "save"; restart: boolean } | { kind: "discard" } | { kind: "cancel" };

const plural = (n: number, target?: string) => `Save ${n} change${n === 1 ? "" : "s"}${target ? " for " + target : ""}?`;

// the second question for a risky change: warnings, backup hint + Backup now, the world name to type when asked for
function RiskStep({ check, onAnswer }: { check: Check; onAnswer: (yes: boolean) => void }) {
  const no = useRef<HTMLButtonElement>(null);
  const { view } = useDashboard();
  const [typed, setTyped] = useState("");
  const [backup, setBackup] = useState<Note | null>(null);
  const [busy, setBusy] = useState(false);
  const backupNow = async () => {
    setBusy(true);
    setBackup(await perform("backup-now"));
    setBusy(false);
  };
  return (
    <Modal
      open
      title="Are you sure?"
      onClose={() => onAnswer(false)}
      initialFocus={no}
      className="w-[min(32rem,calc(100vw-2rem))]"
      actions={
        <DialogActions onCancel={() => onAnswer(false)} cancelRef={no} cancelLabel="No">
          <ActionButton kind="danger" hint="Saves the changes" locked={check.backup_note && view?.status?.backup_running ? "wait for the backup" : undefined} disabled={!!check.typed && folderName(typed) !== check.typed} onClick={() => onAnswer(true)}>
            {check.typed ? "Yes, change" : "Yes"}
          </ActionButton>
        </DialogActions>
      }
    >
      <ul className="mb-4 flex flex-col gap-1 text-sm font-bold text-amber">
        {check.warnings.map((w, i) => (
          <li key={i}>{w}</li>
        ))}
      </ul>
      {check.backup_note && (
        <div className="mb-4 flex flex-col items-start gap-2">
          <p className="whitespace-pre-line text-sm text-muted">{check.backup_note}</p>
          <ActionButton hint="Back up the world first" locked={view?.locked["backup-now"]} busy={busy} onClick={() => void backupNow()}>
            Backup now
          </ActionButton>
          {backup && (
            <p role="status" className={backup.bad ? "text-sm font-bold text-blood" : "text-sm text-grass-hi"}>
              {backup.text}
            </p>
          )}
        </div>
      )}
      {check.typed && (
        <label className="mb-4 flex flex-col gap-2 text-sm font-bold">
          Type the world name ({shownName(check.typed)}):
          <input value={typed} onChange={(e) => setTyped(e.target.value)} autoComplete="off" spellCheck={false} className="edge h-12 bg-ground px-3 font-mono text-base text-ink focus-visible:outline-sky" />
        </label>
      )}
    </Modal>
  );
}

// the save questions in order: the changes (restart variant while the server runs), then the risk step
export function SaveDialog({ check, running, leaving, restartName = "server", target, onAnswer }: { check: Check; running: boolean; leaving: boolean; restartName?: string; target?: string; onAnswer: (a: SaveAnswer) => void }) {
  const cancel = useRef<HTMLButtonElement>(null);
  const [pending, setPending] = useState<boolean | null>(null);
  const restartAsk = running && check.restart;
  const finish = (restart: boolean) => (check.warnings.length > 0 ? setPending(restart) : onAnswer({ kind: "save", restart }));

  if (pending !== null) return <RiskStep check={check} onAnswer={(yes) => (yes ? onAnswer({ kind: "save", restart: pending }) : onAnswer({ kind: "cancel" }))} />;
  return (
    <Modal
      open
      title={plural(check.changes.length, target)}
      onClose={() => onAnswer({ kind: "cancel" })}
      initialFocus={cancel}
      className="w-[min(40rem,calc(100vw-2rem))]"
      actions={
        <DialogActions onCancel={() => onAnswer({ kind: "cancel" })} cancelRef={cancel} cancelLabel={restartAsk || leaving ? "Cancel" : "No"}>
          {restartAsk ? (
            <>
              <Button kind="danger" onClick={() => finish(true)}>Restart now</Button>
              <Button onClick={() => finish(false)}>At next restart</Button>
            </>
          ) : (
            <Button kind="main" onClick={() => finish(false)}>Yes</Button>
          )}
          {leaving && <Button onClick={() => onAnswer({ kind: "discard" })}>{restartAsk ? "Discard" : "No, discard"}</Button>}
        </DialogActions>
      }
    >
      <ChangeList changes={check.changes} />
      {!running && check.restart && restartName === "server" && <p>Applies at the next start.</p>}
      {restartAsk && <p>{restartName === "server" ? "The server" : restartName} must restart for this.</p>}
    </Modal>
  );
}
