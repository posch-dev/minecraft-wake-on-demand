import { useEffect, useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { DialogActions } from "@/components/ui/dialog-actions";
import { Modal } from "@/components/ui/modal";
import { TextField } from "@/components/ui/text-field";
import { ApiError } from "@/lib/api";
import { lineText, splitPlan, uninstallPlan, uninstallStart, type Uninstall } from "@/lib/uninstall";

function Lines({ title, lines, bad }: { title: string; lines: string[]; bad?: boolean }) {
  if (lines.length === 0) return null;
  return (
    <>
      <h3 className="mt-3 text-sm font-bold">{title}</h3>
      <ul className={"mt-1 flex flex-col gap-1 font-mono text-sm [overflow-wrap:anywhere] " + (bad ? "text-blood" : "text-grass-hi")}>
        {lines.map((l) => (
          <li key={l}>{lineText(l)}</li>
        ))}
      </ul>
    </>
  );
}

// what goes and what stays on both devices, then the word (and the web password, when one is set)
export function UninstallDialog({ hasPassword, onClose, onStarted }: { hasPassword: boolean; onClose: () => void; onStarted: (u: Uninstall) => void }) {
  const [plan, setPlan] = useState<Uninstall | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [word, setWord] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState<{ word?: string; password?: string }>({});
  // everything that belongs to no field
  const [failure, setFailure] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const cancel = useRef<HTMLButtonElement>(null);

  // mounted only while it is asked, so a page visit never wakes the server PC
  useEffect(() => {
    uninstallPlan().then(
      (p) => (p.ok ? setPlan(p) : setProblem(p.error ?? "No plan.")),
      (e) => setProblem(e instanceof ApiError ? e.message : "McWOD does not answer."),
    );
  }, []);

  async function start() {
    setBusy(true);
    try {
      const r = await uninstallStart(word, password);
      if (r.ok) onStarted(r);
      else if (r.error?.startsWith("type ")) setErrors({ word: r.error });
      else setFailure(r.error ?? "McWOD did not start it.");
    } catch (e) {
      const text = e instanceof ApiError ? e.message : "McWOD does not answer.";
      // only a refused password belongs to its field (a 403 can also be the CSRF token)
      if (hasPassword && e instanceof ApiError && (e.status === 429 || text === "Wrong password.")) setErrors({ password: text });
      else setFailure(text);
    } finally {
      setBusy(false);
    }
  }

  const server = splitPlan(plan?.server_plan);
  const device = splitPlan(plan?.device_plan);
  const ready = !!plan && word === plan.word && (!hasPassword || password.length > 0) && !busy;
  return (
    <Modal
      open
      title="Uninstall McWOD"
      onClose={onClose}
      initialFocus={cancel}
      actions={
        <DialogActions onCancel={onClose} cancelRef={cancel}>
          <Button kind="danger" disabled={!ready} onClick={() => void start()}>
            Uninstall
          </Button>
        </DialogActions>
      }
    >
      {problem && (
        <p role="alert" className="text-sm font-bold text-blood">
          {problem}
        </p>
      )}
      {!plan && !problem && <p className="text-sm text-muted">Asking the server PC, this can take a moment...</p>}
      {plan && (
        <>
          <p className="text-sm text-muted">Every world of McWOD gets a fresh backup before anything is deleted, that can take a while. The server PC is cleaned first, then this device. This cannot be undone.</p>
          <h3 className="mt-4 text-sm font-bold">Server PC</h3>
          {plan.server_done && server.goes.length + server.stays.length === 0 ? <p className="mt-1 text-sm text-grass-hi">Already clean.</p> : <Lines title="Will be deleted" lines={server.goes} bad />}
          <Lines title="Stays" lines={server.stays} />
          <h3 className="mt-4 text-sm font-bold">This device</h3>
          <Lines title="Will be deleted" lines={device.goes} bad />
          <Lines title="Stays" lines={device.stays} />
          {plan.manual && (
            <div className="edge mt-4 bg-ground p-3">
              <p className="text-sm font-bold text-orange">McWOD cannot remove itself from this device.</p>
              <p className="mt-1 font-mono text-sm [overflow-wrap:anywhere]">{plan.manual}</p>
              <p className="mt-1 text-sm text-muted">The server PC is cleaned anyway, this one is yours to finish.</p>
            </div>
          )}
          <div className="mt-5 flex flex-col gap-4">
            <TextField label={`Type ${plan.word} to confirm`} autoComplete="off" autoCapitalize="off" spellCheck={false} value={word} error={errors.word} onChange={(e) => (setWord(e.target.value), setErrors({}), setFailure(null))} />
            {failure && (
              <p role="alert" className="text-sm font-bold text-blood [overflow-wrap:anywhere]">
                {failure}
              </p>
            )}
            {hasPassword && <TextField label="Web password" type="password" autoComplete="current-password" value={password} error={errors.password} onChange={(e) => (setPassword(e.target.value), setErrors({}), setFailure(null))} />}
          </div>
        </>
      )}
    </Modal>
  );
}
