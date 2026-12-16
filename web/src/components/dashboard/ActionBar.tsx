import { Archive, Moon, Pause, Play, Power, RotateCw, Square } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { ActionButton } from "@/components/ui/action-button";
import { Button } from "@/components/ui/button";
import { Confirm } from "@/components/ui/confirm";
import { Modal } from "@/components/ui/modal";
import { busyText, perform, plan, type Note } from "@/lib/actions";
import type { Dashboard } from "@/lib/dashboard";
import { cn } from "@/lib/cn";
import type { Ask } from "@/lib/question";

const NOTE_MS = 8000;

export function ActionBar({ view, now }: { view: Dashboard; now: number }) {
  const [busy, setBusy] = useState<string>();
  const [note, setNote] = useState<Note>();
  const [ask, setAsk] = useState<Ask | null>(null);
  const [hold, setHold] = useState(false);
  const cancel = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    if (!note || busy) return;
    const id = setTimeout(() => setNote(undefined), NOTE_MS);
    return () => clearTimeout(id);
  }, [note, busy]);

  const status = view.status;
  const holding = !!status?.wake_suspended_until && Date.parse(status.wake_suspended_until) > now;
  const online = view.layout === "Online";
  const locked = view.locked;

  async function run(action: string) {
    setBusy(action);
    setNote({ text: busyText(action) });
    setNote(await perform(action));
    setBusy(undefined);
  }

  // players on or a forced-off window: ask first
  const start = (action: string) => {
    const p = plan(action, status);
    if (p.ask) setAsk({ ...p.ask, run: () => void run(p.action) });
    else void run(p.action);
  };

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap gap-3">
        {!online && (
          <ActionButton kind="main" hint="Wakes the PC and starts Minecraft" locked={locked.wake} busy={busy === "wake" || busy === "wake-force"} onClick={() => start("wake")}>
            <Power className="size-4" /> Wake now
          </ActionButton>
        )}
        {(online || status?.state === "starting") && (
          <ActionButton kind="danger" hint="Stops Minecraft, the PC stays on" locked={locked.stop} busy={!!busy} onClick={() => start("stop")}>
            <Square className="size-4" /> Stop
          </ActionButton>
        )}
        {online && (
          <>
            {view.auto_sleep && (
              <ActionButton kind="danger" hint="Stops Minecraft, the PC goes to sleep" detail="Players on the server are kicked first." locked={locked.sleep} busy={!!busy} onClick={() => start("sleep")}>
                <Moon className="size-4" /> Sleep
              </ActionButton>
            )}
            <ActionButton hint="Stops and starts Minecraft" detail="With players on, they get a countdown in chat first." locked={locked.restart} busy={!!busy} onClick={() => void run("restart")}>
              <RotateCw className="size-4" /> Restart
            </ActionButton>
            <ActionButton hint="Backs up the world now" detail="Runs in the background, can take a while." locked={locked["backup-now"]} busy={!!busy || !!status?.backup_running} onClick={() => void run("backup-now")}>
              <Archive className="size-4" /> Backup now
            </ActionButton>
          </>
        )}
        <ActionButton
          hint={holding ? "Joins wake the server again" : "Joins stop waking the server for a while"}
          busy={!!busy}
          onClick={() => (holding ? void run("wake-resume") : setHold(true))}
        >
          {holding ? <Play className="size-4" /> : <Pause className="size-4" />} {holding ? "Resume wake" : "Suspend wake"}
        </ActionButton>
      </div>
      {note && (
        <p role="status" className={cn("text-sm font-bold", note.bad ? "text-blood" : "text-muted")}>
          {note.text}
        </p>
      )}

      <Confirm ask={ask} onClose={() => setAsk(null)} />
      <Modal open={hold} title="Suspend wake" onClose={() => setHold(false)} initialFocus={cancel} actions={<Button ref={cancel} onClick={() => setHold(false)}>Cancel</Button>}>
        <p className="mb-4">Joins won't wake the server for:</p>
        <div className="grid grid-cols-3 gap-2">
          {Object.entries(view.hold_choices).map(([label, minutes]) => (
            <Button
              key={minutes}
              onClick={() => {
                setHold(false);
                void run("wake-suspend/" + minutes);
              }}
            >
              {label}
            </Button>
          ))}
        </div>
      </Modal>
    </div>
  );
}
