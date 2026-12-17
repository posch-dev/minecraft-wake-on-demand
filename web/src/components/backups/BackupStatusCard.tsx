import { Archive } from "lucide-react";

import { ActionButton } from "@/components/ui/action-button";
import { Card } from "@/components/ui/card";
import type { BackupsList } from "@/lib/backups";
import { toneText, type Dashboard } from "@/lib/dashboard";
import { bytes, whenText } from "@/lib/format";

// the latest backup big, check and free space small, Backup now beside it; the server sends check first, last backup second
export function BackupStatusCard({ list, view, onBackupNow }: { list?: BackupsList; view: Dashboard | null; onBackupNow: () => void }) {
  const free = view?.stats?.disk_free_bytes;
  const problem = view?.status?.disk_problem;
  // the server writes its own clock into the text, the device formats the time
  const lines = (list?.status ?? []).map((l, i) => {
    const at = list?.status_at?.[i];
    return at ? { ...l, text: l.text.replace(/^([^:]+: )[^,]+/, (_, head: string) => head + whenText(at, Date.now())) } : l;
  });
  const [last, ...rest] = lines.reverse();
  return (
    <Card title="Latest backup">
      <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-4">
        <ul className="flex min-w-0 flex-col gap-1 tabular-nums">
          {last && <li className={`text-base font-bold ${toneText[last.tone]}`}>{last.text}</li>}
          {rest.map((l) => (
            <li key={l.text} className={`text-sm ${toneText[l.tone] || "text-muted"}`}>
              {l.text}
            </li>
          ))}
          {problem ? <li className="text-sm font-bold text-amber">{problem}</li> : free !== undefined && <li className="text-sm text-muted">Free space: {bytes(free)}</li>}
        </ul>
        <ActionButton kind="main" hint="Backs up the world now" detail="Runs in the background, can take a while." locked={view?.locked["backup-now"]} busy={!!view?.status?.backup_running} onClick={onBackupNow}>
          <Archive className="size-4" /> Backup now
        </ActionButton>
      </div>
    </Card>
  );
}
