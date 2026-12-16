import { useEffect, useRef, useState } from "react";

import type { Line, Status } from "./dashboard";

interface BackupInfo {
  file: string;
  world: string;
  size_bytes: number;
  created: string;
}

// one archive one can restore from; auto = whole server folder, the target world is picked
export interface RestoreChoice {
  backup: BackupInfo;
  auto: boolean;
}

export interface BackupsList {
  status: Line[];
  status_at: (string | null)[];
  backups: RestoreChoice[];
  worlds: string[];
  locks: Record<string, string>;
  error?: string;
  pc_asleep: boolean;
}

export interface RestoreDone {
  ok: boolean;
  text: string;
}

export const downloadUrl = (c: RestoreChoice) => `/api/backups/download?kind=${c.auto ? "auto" : "world"}&file=${encodeURIComponent(c.backup.file)}`;

const GRACE_MS = 15_000;

// after Backup now: the end comes from the live status; a run too quick to show up counts as ended after a while
export function useBackupEnd(status: Status | undefined, now: number, onEnd: (problem?: string) => void) {
  const [since, setSince] = useState<number | null>(null);
  const seen = useRef(false);
  const end = useRef(onEnd);
  useEffect(() => {
    end.current = onEnd;
  });
  useEffect(() => {
    if (since === null || !status) return;
    seen.current ||= !!status.backup_running;
    if (status.backup_running || (!seen.current && now - since < GRACE_MS)) return;
    setSince(null);
    end.current(status.backup_problem);
  }, [since, status, now]);
  return () => {
    seen.current = false;
    setSince(Date.now());
  };
}
