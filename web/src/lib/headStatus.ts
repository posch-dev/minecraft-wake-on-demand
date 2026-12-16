import type { Dashboard, Tone } from "./dashboard";
import { whenText } from "./format";

export interface HeadStatus {
  tone: Tone;
  word: string;
  parts: string[];
}

// a lost stream, or none yet: no values, old ones are not current
export const LOST = "Connection lost, reconnecting";

// from the live frame only; null until the first frame or while the stream is down
export function headStatus(view: Dashboard | null, live: boolean, now: number): HeadStatus | null {
  if (!view || !live) return null;
  if (view.layout === "Down") {
    const word = view.head.text.replace(/^[^\p{L}]+/u, "");
    return { tone: view.head.tone, word, parts: [] };
  }
  const s = view.status;
  const players = s?.players?.length ?? 0;
  const count = view.max_players ? `${players}/${view.max_players}` : String(players);
  if (s?.restoring) return { tone: "Warn", word: "Restoring", parts: [] };
  if (s?.backup_running) return { tone: "Warn", word: "Backing up", parts: [count] };
  if (s?.state === "online") {
    const parts = [count, view.stats?.tps === undefined ? "" : `${view.stats.tps.toFixed(1)} TPS`].filter(Boolean);
    return { tone: "Good", word: "Online", parts };
  }
  if (s?.state === "waking" || s?.state === "starting" || s?.state === "stopping") {
    const word = s.state[0].toUpperCase() + s.state.slice(1);
    return { tone: "Warn", word, parts: [] };
  }
  return { tone: "Muted", word: "Asleep", parts: view.last_backup ? ["Last backup " + whenText(view.last_backup, now)] : [] };
}
