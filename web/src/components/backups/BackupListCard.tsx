import { Download, History } from "lucide-react";

import { ActionButton } from "@/components/ui/action-button";
import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import { downloadUrl, type BackupsList, type RestoreChoice } from "@/lib/backups";
import { bytes, full, whenText } from "@/lib/format";
import { shownName } from "@/lib/worldName";

// a link with download leaves the page alone (no unsaved-changes question)
function download(c: RestoreChoice) {
  const a = document.createElement("a");
  a.href = downloadUrl(c);
  a.download = c.backup.file;
  a.click();
}

// world and automatic backups, newest first; Download and Restore in the row, locked ones say why
export function BackupListCard({ list, error, now, onRestore }: { list?: BackupsList; error?: string; now: number; onRestore: (c: RestoreChoice) => void }) {
  const problem = error ?? list?.error;
  return (
    <Card title="Backups">
      {problem && <p className="mb-3 text-sm font-bold text-amber">{problem}</p>}
      {!list && !problem && (
        <ul aria-label="Loading" className="flex flex-col gap-3">
          {[0, 1, 2].map((i) => (
            <li key={i} className="h-11 animate-pulse bg-line" />
          ))}
        </ul>
      )}
      {list && !list.pc_asleep && list.backups.length === 0 && <p className="text-sm text-muted">No backup yet.</p>}
      <ul className="flex flex-col">
        {list?.backups.map((c) => (
          <li key={(c.auto ? "a/" : "w/") + c.backup.file} className="flex flex-wrap items-center gap-x-4 gap-y-2 py-2 not-last:border-b not-last:border-line">
            <span className="min-w-0 flex-1 basis-48">
              <span className="block truncate font-bold">{c.auto ? "Automatic" : shownName(c.backup.world)}</span>
              <Hint short={full(c.backup.created)} detail={c.backup.file} className="inline text-sm text-muted tabular-nums">
                {c.auto ? "whole server" : "world"} · {bytes(c.backup.size_bytes)} · {whenText(c.backup.created, now)}
              </Hint>
            </span>
            <span className="flex gap-2">
              <ActionButton kind="ghost" hint="Download this archive" detail="Streamed from the server PC." locked={list.locks.download} onClick={() => download(c)}>
                <Download className="size-4" /> Download
              </ActionButton>
              <ActionButton hint="Restore a world from this backup" detail="The world as it is now is backed up first." locked={list.locks.restore} onClick={() => onRestore(c)}>
                <History className="size-4" /> Restore
              </ActionButton>
            </span>
          </li>
        ))}
      </ul>
    </Card>
  );
}
