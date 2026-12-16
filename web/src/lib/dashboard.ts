export type Tone = "Normal" | "Good" | "Warn" | "Bad" | "Muted";

export interface Line {
  text: string;
  tone: Tone;
}

export interface Status {
  state?: string;
  server?: string;
  version?: string;
  players?: string[];
  failures?: number;
  cooldown_seconds?: number;
  wake_suspended_until?: string;
  forced_off_until?: string;
  backup_problem?: string;
  backup_running?: boolean;
  restoring?: boolean;
  // true = the server has no world yet; missing = it has one or it is not known
  no_world?: boolean;
  disk_problem?: string;
  mcwod_version?: string;
  update_version?: string;
  update_url?: string;
  update_major?: boolean;
  // what to do by hand when no helper is there
  update_manual?: string;
  update_result?: string;
  update_failed?: boolean;  busy?: string;
  change_at?: string;
  change_result?: string;
  change_failed?: boolean;
}

interface Session {
  start: string;
  end?: string;
  by?: string;
  boot_seconds?: number;
  players?: Record<string, number>;
}

interface Window {
  online_seconds: number;
  wakes: number;
  denied: number;
  failed: number;
  peak: number;
  online_buckets: number[];
  peak_buckets: number[];
}

interface Stats {
  cpu_percent?: number;
  mem_used_bytes?: number;
  mem_limit_bytes?: number;
  disk_used_bytes?: number;
  disk_free_bytes?: number;
  tps?: number;
  mspt?: number;
}

interface OnlinePlayer {
  name: string;
  since?: string;
  new: boolean;
  uuid?: string;
  color?: string;
}

interface RecentEvent {
  time: string;
  event: string;
  text: string;
  tone: Tone;
}

export interface Dashboard {
  layout: "Down" | "Idle" | "Online";
  head: Line;
  sub?: Line;
  warnings: Line[];
  status?: Status;
  history?: { last_session?: Session; week: Window };
  stats?: Stats;
  last_backup?: string;
  tps_history: number[];
  mspt_history: number[];
  max_players?: number;
  players: OnlinePlayer[];
  recent: RecentEvent[];
  auto_sleep: boolean;
  // players are sent on to the server instead of going through the proxy
  transfer: boolean;
  locked: Record<string, string>;
  hold_choices: Record<string, number>;
}

// colour class for a tone, Normal keeps the text colour
export const toneText: Record<Tone, string> = {
  Normal: "",
  Good: "text-grass-hi",
  Warn: "text-amber",
  Bad: "text-blood",
  Muted: "text-muted",
};
