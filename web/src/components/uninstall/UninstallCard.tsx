import { Trash2 } from "lucide-react";
import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { useAuth } from "@/lib/auth";
import { endUninstall, goneText, running, uninstallStatus, type Uninstall } from "@/lib/uninstall";

import { UninstallDialog } from "./UninstallDialog";

// red area at the bottom of the McWOD page: starts the uninstall, shows its progress, the end page takes over when McWOD is gone
export function UninstallCard() {
  const hasPassword = !!useAuth()?.has_password;
  const [asking, setAsking] = useState(false);
  const [run, setRun] = useState<Uninstall | null>(null);

  const take = (u: Uninstall) => {
    setRun(u);
    if (u.phase === "device" || u.phase === "manual") endUninstall(u);
  };

  // an uninstall that started before this page was opened
  useEffect(() => {
    uninstallStatus().then(take, () => {});
  }, []);

  useEffect(() => {
    if (!run || !running(run)) return;
    const t = setInterval(() => uninstallStatus().then(take, () => {}), 2000);
    return () => clearInterval(t);
  }, [run]);

  const busy = !!run && running(run);
  return (
    <Card title="Uninstall" className="[&>h2]:text-blood">
      <p className="mb-4 text-sm text-muted">Removes McWOD from the server PC and from this device. Backups stay on the server PC.</p>
      <Button kind="danger" disabled={busy} onClick={() => setAsking(true)}>
        <Trash2 className="size-4" /> Uninstall McWOD...
      </Button>
      {run && run.phase !== "idle" && (
        <div role="status" className="mt-4 text-sm">
          <ul className="flex flex-col gap-1">
            {run.steps.map((s, i) => (
              <li key={i}>{s}</li>
            ))}
          </ul>
          {busy && <p className="mt-2 font-bold text-orange">Working, keep this page open...</p>}
          {run.phase === "failed" && (
            <p className="mt-2 font-bold text-blood [overflow-wrap:anywhere]">
              Stopped: {run.reason}. {goneText(run)} Start it again to go on from here.
            </p>
          )}
        </div>
      )}
      {asking && (
        <UninstallDialog
          hasPassword={hasPassword}
          onClose={() => setAsking(false)}
          onStarted={(u) => {
            setAsking(false);
            take(u);
          }}
        />
      )}
    </Card>
  );
}
