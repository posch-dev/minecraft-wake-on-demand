import type { Field } from "./settingsForm";

export interface Hook {
  enabled: boolean;
  url: string;
  format: string;
  style: string;
  token: string;
  fields: string[];
  events: string[];
  players: string[];
}

// a target while editing: players as the typed text
export type Draft = Omit<Hook, "players"> & { players: string };

// a target on the page: was = its index in the loaded list, null = new
export interface HookEdit {
  was: number | null;
  now: Draft;
}

export interface WebhooksView {
  hooks: Hook[];
  groups: { name: string; events: string[] }[];
  fields: string[];
}

export const FORMATS = ["discord", "ntfy", "json"];
export const STYLES = ["text", "unicode", "emoji"];

export const toDraft = (h: Hook): Draft => ({ ...h, players: h.players.join(", ") });
export const toHook = (d: Draft): Hook => ({ ...d, players: d.players.split(/[,\s]+/).filter(Boolean) });
export const toEdits = (hooks: Hook[]): HookEdit[] => hooks.map((h, i) => ({ was: i, now: toDraft(h) }));
// what the Basic part offers: a few topics instead of 31 events, each one switches a set of events
export const TOPICS = [
  { id: "wake", label: "Server wakes up", info: "Someone woke it, it is online, or waking failed.", events: ["wake_started", "server_online", "wake_failed"] },
  { id: "sleep", label: "Server goes to sleep", info: "Warning before auto sleep, asleep, stopped.", events: ["sleep_soon", "server_sleeping", "server_stopped"] },
  { id: "players", label: "Players join and leave", info: "Joins, leaves and first-time players. Narrow it to some players under Advanced.", events: ["player_join", "player_leave", "player_first_join"] },
  { id: "problems", label: "Problems", info: "Crashes, failed backups or changes, low disk space, DynDNS errors.", events: ["server_crashed", "backup_failed", "change_failed", "disk_low", "dyndns_failed"] },
] as const;

// a new target starts with these: the news that matters, no sleep chatter and nothing from the security or schedule groups
const DEFAULT_TOPICS = ["wake", "players", "problems"];

export const topicOn = (events: string[], t: (typeof TOPICS)[number]) => t.events.every((e) => events.includes(e));

// a topic on or off, other events stay as they are
export const withTopic = (events: string[], t: (typeof TOPICS)[number], on: boolean) => (on ? [...new Set([...events, ...t.events])] : events.filter((e) => !(t.events as readonly string[]).includes(e)));

export const newDraft = (fields: string[]): Draft => ({
  enabled: true,
  url: "",
  format: "discord",
  style: "emoji",
  token: "",
  fields: fields.filter((f) => !["version", "ip"].includes(f)),
  events: TOPICS.filter((t) => DEFAULT_TOPICS.includes(t.id)).flatMap((t) => t.events),
  players: "",
});

export const changedKeys = (was: Draft | undefined, now: Draft) => new Set((Object.keys(now) as (keyof Draft)[]).filter((k) => !was || JSON.stringify(was[k]) !== JSON.stringify(now[k])));

const FAILURES: Record<string, string> = {
  NameResolutionError: "The address was not found. Check the spelling of the host.",
  ConnectionError: "Could not connect. The host is down, or the port is wrong.",
  SecureConnectionError: "The secure connection failed. Try http:// or check the certificate.",
  timeout: "No answer within 10 seconds. The host is slow or not reachable.",
};

export function plainFailure(error: string): string {
  const code = /^HTTP (\d{3})$/.exec(error)?.[1];
  if (code) {
    const n = Number(code);
    const why = n === 401 || n === 403 ? "The receiver refused it. Check the token or the secret in the URL." : n === 404 ? "The receiver does not know this address. Check the URL, the webhook may have been deleted." : n === 429 ? "The receiver says too many messages. Try again in a minute." : n >= 500 ? "The receiver has a problem on its side. Try again later." : "The receiver did not accept the message. Check the URL and the format.";
    return `${why} (HTTP ${code})`;
  }
  return FAILURES[error] ?? `Could not send it (${error}).`;
}

export const field = (id: string, label: string, kind: Field["kind"], extra: Partial<Field> = {}): Field => ({ id, group: "", kind, label, value: "", restart: false, ...extra });

export const hostOf = (url: string) => {
  try {
    return new URL(url).host;
  } catch {
    return "(no url)";
  }
};

// the events a preview shows for a target: the usual ones it gets, else its first
export const SAMPLE_EVENTS = (events: string[]) => {
  const usual = ["server_online", "player_join", "server_crashed", "server_sleeping"].filter((e) => events.includes(e));
  return usual.length > 0 ? usual : events.slice(0, 1);
};

export const validUrl = (url: string) => /^https?:\/\/\S+$/i.test(url);

export const title = (d: Draft) => (d.format === "json" ? "JSON" : d.format.charAt(0).toUpperCase() + d.format.slice(1));

export const where = (d: Draft) => (d.url ? hostOf(d.url) : "No URL yet");

const LABELS: Record<string, string> = { enabled: "Enabled", format: "Format", style: "Style", players: "Players", fields: "Fields", events: "Events", url: "URL", token: "Token" };
const HIDDEN = new Set(["url", "token"]);

// the change list for the unsaved counter and its tooltip; secrets are not spelled out
export function describeChanges(opened: Hook[], edits: HookEdit[]): string[] {
  const out: string[] = [];
  opened.forEach((h, i) => {
    const [a, b] = [toDraft(h), edits.find((e) => e.was === i)?.now];
    if (!b) out.push(`Webhook ${i + 1}: deleted`);
    else
      for (const k of Object.keys(LABELS) as (keyof Draft)[]) {
        if (JSON.stringify(a[k]) === JSON.stringify(b[k])) continue;
        const plain = typeof b[k] !== "object" && !HIDDEN.has(k);
        out.push(`Webhook ${i + 1}: ${LABELS[k]}${plain ? `: ${String(a[k])} -> ${String(b[k])}` : " changed"}`);
      }
  });
  edits.filter((e) => e.was === null).forEach((_, i) => out.push(`Webhook ${opened.length + i + 1}: added`));
  return out;
}
