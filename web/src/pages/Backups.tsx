import { useEffect, useRef, useState } from "react";

import { BackupListCard } from "@/components/backups/BackupListCard";
import { BackupStatusCard } from "@/components/backups/BackupStatusCard";
import { RestoreTargetDialog } from "@/components/backups/RestoreTargetDialog";
import { SettingsView } from "@/components/settings/SettingsView";
import { Button } from "@/components/ui/button";
import { Confirm } from "@/components/ui/confirm";
import { Modal } from "@/components/ui/modal";
import { api } from "@/lib/api";
import { useBackupEnd, type BackupsList, type RestoreChoice } from "@/lib/backups";
import { onRestoreDone, useDashboard } from "@/lib/live";
import type { Ask } from "@/lib/question";
import { useSettingsForm } from "@/lib/settingsForm";
import type { Layout } from "@/lib/settingsLayout";
import { useNow } from "@/lib/useNow";
import { errorText, useLoaded } from "@/lib/worlds";

const LAYOUT: Layout = {
  first: ["enabled", "interval-hours", "keep-days", "only-if-played", "on-sleep"],
  advanced: ["keep-count", "exclude", "sleep-backup"],
  titles: { auto: "Backup plan" },
};

interface Info {
  title: string;
  text: string;
}

// latest state + Backup now, then every backup with Restore and Download, then the plan; ends come in over the live stream
export function Backups() {
  const form = useSettingsForm("/backups");
  const list = useLoaded<BackupsList>("/backups/list");
  const { view } = useDashboard();
  const now = useNow();
  const [info, setInfo] = useState<Info | null>(null);
  const [ask, setAsk] = useState<Ask | null>(null);
  const [picking, setPicking] = useState<RestoreChoice | null>(null);
  const ok = useRef<HTMLButtonElement>(null);
  const status = view?.status;
  const { reload } = list;

  // server state or a backup changed: fresh list, the form only without unsaved edits
  const key = status ? [status.state, status.busy, status.backup_running, status.restoring].join("|") : "";
  const last = useRef(key);
  useEffect(() => {
    if (key === last.current) return;
    last.current = key;
    reload();
    if (!form.dirty) void form.reload();
  }, [key, form, reload]);

  useEffect(
    () =>
      onRestoreDone((d) => {
        setInfo({ title: d.ok ? "Restored" : "Not restored", text: d.text });
        reload();
      }),
    [reload],
  );

  const followBackup = useBackupEnd(status, now, (problem) => setInfo(problem ? { title: "Backup failed", text: problem } : { title: "Backup finished", text: "Backup done." }));

  const backupNow = async () => {
    try {
      const r = await api.post<{ ok: boolean; error?: string }>("/actions/backup-now");
      if (!r.ok) return setInfo({ title: "Backup failed", text: r.error ?? "Backup failed." });
      followBackup();
      setInfo({ title: "Backup", text: "Backup started, this might take a while." });
    } catch (e) {
      setInfo({ title: "Backup failed", text: errorText(e, "Backup failed.") });
    }
  };

  const restore = (c: RestoreChoice, world: string) =>
    setAsk({
      title: "Restore this world?",
      subject: world,
      text: `From ${c.backup.file}\nThe world as it is now is backed up first.`,
      yes: "Restore",
      danger: true,
      run: () =>
        void api.post("/backups/restore", { file: c.backup.file, auto: c.auto, world: c.auto ? world : null }).then(
          () => (setInfo({ title: "Restore", text: "Restore started, this might take a while." }), reload()),
          (e) => setInfo({ title: "Not restored", text: errorText(e) }),
        ),
    });

  const top = (
    <>
      <BackupStatusCard list={list.data} view={view} onBackupNow={() => void backupNow()} />
      {!list.data?.pc_asleep && <BackupListCard list={list.data} error={list.error} now={now} onRestore={(c) => (c.auto ? setPicking(c) : restore(c, c.backup.world))} />}
    </>
  );
  return (
    <>
      <SettingsView form={form} fields={form.page?.fields ?? []} layout={LAYOUT} running={view?.layout === "Online"} top={top} />
      <RestoreTargetDialog
        worlds={list.data?.worlds ?? []}
        open={!!picking}
        onClose={() => setPicking(null)}
        onPick={(w) => {
          if (picking) restore(picking, w);
          setPicking(null);
        }}
      />
      <Confirm ask={ask} onClose={() => setAsk(null)} />
      <Modal open={!!info} title={info?.title ?? ""} onClose={() => setInfo(null)} initialFocus={ok} actions={<Button ref={ok} onClick={() => setInfo(null)}>OK</Button>}>
        <p className="whitespace-pre-line break-words">{info?.text}</p>
      </Modal>
    </>
  );
}
