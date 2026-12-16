import { api } from "./api";

export interface Draft {
  ip: string;
  mac: string;
  ssh_user: string;
  ssh_port: number;
  sleep_enabled: boolean;
  sleep_idle_minutes: number;
  update_auto: boolean;
  duck_dns_enabled: boolean;
  duck_dns_domain: string;
  duck_dns_token: string;
}

export const emptyDraft: Draft = {
  ip: "",
  mac: "",
  ssh_user: "",
  ssh_port: 22,
  sleep_enabled: true,
  sleep_idle_minutes: 10,
  update_auto: true,
  duck_dns_enabled: false,
  duck_dns_domain: "",
  duck_dns_token: "",
};

// what the server keeps of the setup: where it is + the answers, no passwords
export interface Progress {
  step: number;
  signed_in?: string | null;
  draft: Draft;
}

// field key (ip, mac, user, minutes, domain, token) to short text, empty = all fine
export type Problems = Record<string, string>;

export interface Hit {
  name: string;
  ip: string;
  mac: string;
}

export interface Job {
  id: number;
  kind: "scan" | "detect" | "ssh" | "mojang";
  running: boolean;
  text: string;
  error?: string;
  hits?: Hit[];
  mac?: string;
  host_key?: { type: string; fingerprint: string };
}

export interface CheckLine {
  level: "Section" | "Ok" | "Fail" | "Warn" | "Info" | "Hint";
  text: string;
}

export interface CheckReply {
  summary: string[];
  problem?: string;
  lines: CheckLine[];
}

const POLL_MS = 500;

// starts a job and follows it until it ends, every state goes to onState
export async function runJob(path: string, body: unknown, onState: (j: Job) => void, poll = "/setup/job"): Promise<Job> {
  let job = await api.post<Job>(path, body);
  onState(job);
  while (job.running) {
    await new Promise((r) => setTimeout(r, POLL_MS));
    job = await api.get<Job>(poll);
    onState(job);
  }
  return job;
}
