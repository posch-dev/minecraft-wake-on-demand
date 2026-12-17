import { LogOut, RotateCw } from "lucide-react";
import { useState } from "react";

import { UpdateCard } from "@/components/UpdateCard";
import { PasswordCard } from "@/components/PasswordCard";
import { UninstallCard } from "@/components/uninstall/UninstallCard";
import { SettingsView } from "@/components/settings/SettingsView";
import { ActionButton } from "@/components/ui/action-button";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Column } from "@/components/ui/column";
import { Confirm } from "@/components/ui/confirm";
import { perform, plan, type Note } from "@/lib/actions";
import { logout, useAuth } from "@/lib/auth";
import { useDashboard } from "@/lib/live";
import type { Ask } from "@/lib/question";
import { useSettingsForm } from "@/lib/settingsForm";
import type { Layout } from "@/lib/settingsLayout";

const LAYOUT: Layout = { first: ["sleep", "schedule", "web", "domain", "updates"], advanced: ["transfer", "server-pc", "wake", "proxy", "log", "repo"] };

// "Wait for backup first" lives on the Backups page, one place for it (the palette skips it here too)
const DAYS_NOTE = "The days are the ones it starts on.";
const WINDOWS: Record<string, { window: string; note: string }> = {
  "forced-off": { window: "23:00-07:00", note: "In this window the server stops and nobody can wake it by joining. " + DAYS_NOTE },
  "forced-on": { window: "18:00-23:00", note: "In this window McWOD wakes the server and keeps it awake. " + DAYS_NOTE },
};

export function McWod() {
  const form = useSettingsForm("/mcwod");
  const open = !!useAuth()?.open;
  const [ask, setAsk] = useState<Ask | null>(null);
  const [state, setState] = useState<Note | null>(null);
  const supervised = !!form.page?.running;
  const { view, live } = useDashboard();
  // the "restarting" line ends when the stream is back
  const [wasLive, setWasLive] = useState(live);
  if (wasLive !== live) {
    setWasLive(live);
    if (live) setState(null);
  }

  const restart = async () => setState(await perform("restart-mcwod"));

  const top = (
    <>
    <Card title="McWOD">
      <ActionButton kind="danger" hint="Restarts McWOD, the server keeps running" locked={view?.locked["restart-mcwod"]} onClick={() => setAsk({ ...plan("restart-mcwod").ask!, run: () => void restart() })}>
        <RotateCw className="size-4" /> Restart McWOD
      </ActionButton>
      {state && (
        <p role="status" className={state.bad ? "mt-3 text-sm font-bold text-blood" : "mt-3 text-sm text-grass-hi"}>
          {state.text}
        </p>
      )}
    </Card>
    <UpdateCard />
    </>
  );

  return (
    <>
      <SettingsView form={form} fields={(form.page?.fields ?? []).filter((f) => f.id !== "sleep-backup").map((f) => ({ ...f, ...WINDOWS[f.id] }))} layout={LAYOUT} running={supervised} restartName="McWOD" top={top} />
      <Column className="mt-4 sm:mt-6">
        <PasswordCard />
        {!open && (
          <Card title="This device">
            <p className="mb-4 text-sm text-muted">Stays logged in for 30 days. Log out ends the login here only.</p>
            <Button onClick={() => void logout()}>
              <LogOut className="size-4" /> Log out
            </Button>
          </Card>
        )}
        <UninstallCard />
      </Column>
      <Confirm ask={ask} onClose={() => setAsk(null)} />
    </>
  );
}
