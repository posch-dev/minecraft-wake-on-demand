import { api, ApiError } from "./api";
import type { Status } from "./dashboard";
import { dayTime } from "./format";
import type { Question } from "./question";

interface Reply {
  ok: boolean;
  error?: string;
}

// what a button or the palette says after it ran
export interface Note {
  text: string;
  bad?: boolean;
}

const texts: Record<string, [string, string]> = {
  wake: ["Waking the server...", "Server is up."],
  "wake-force": ["Waking the server...", "Server is up."],
  stop: ["Stopping the server...", "Server stopped."],
  sleep: ["Putting the PC to sleep...", "Server is asleep."],
  restart: ["Restarting the server...", "Server restarted."],
  "backup-now": ["Starting the backup...", "Backup started, this might take a while."],
  "wake-resume": ["Resuming wake...", "Wake resumed."],
  "wake-suspend": ["Suspending wake...", "Wake suspended."],
  "update-now": ["Updating McWOD...", "McWOD is updating, this page reloads when the new version is up."],
  "restart-mcwod": ["Restarting McWOD...", "McWOD is restarting, this page reconnects in a few seconds."],
};

const base = (action: string) => action.split("/")[0];

// the line shown while the action runs
export const busyText = (action: string) => texts[base(action)][0];

export async function perform(action: string): Promise<Note> {
  try {
    const r = await api.post<Reply>("/actions/" + action);
    return r.ok ? { text: texts[base(action)][1] } : { text: `${base(action)}: ${r.error}`, bad: true };
  } catch (e) {
    return { text: e instanceof ApiError ? e.message : "McWOD does not answer.", bad: true };
  }
}

// the question before an action and the action to run when it is yes; players on or a forced-off window ask first
export function plan(action: string, status?: Status): { action: string; ask?: Question } {
  const players = status?.players?.length ?? 0;
  const kicked = players === 1 ? "1 player is online and gets disconnected." : `${players} players are online and get disconnected.`;
  if (action === "wake" && status?.forced_off_until) return { action: "wake-force", ask: { title: "Start anyway?", text: `The schedule keeps the server off until ${dayTime(status.forced_off_until)}.`, yes: "Start" } };
  if (action === "stop" && players > 0) return { action, ask: { title: "Stop the server?", text: kicked, yes: "Stop", danger: true } };
  if (action === "sleep" && players > 0) return { action, ask: { title: "Sleep now?", text: kicked + "\nThe server stops and the PC goes to sleep.", yes: "Sleep", danger: true } };
  if (action === "update-now" && status?.update_major) return { action, ask: { title: "Update to a new major version?", text: `McWOD ${status.update_version} is a new major version and may change how things work. McWOD restarts and goes back to the old version if the new one does not start.\nRead the changes first.`, yes: "Update", danger: true } };
  if (action === "update-now") return { action, ask: { title: "Update McWOD?", text: "Joins are not answered for a minute.\nThe server keeps running. McWOD goes back to the old version if the new one does not start.", yes: "Update" } };
  if (action === "restart-mcwod") return { action, ask: { title: "Restart McWOD?", text: "Joins are not answered for a few seconds.\nThe server keeps running.", yes: "Restart", danger: true } };
  return { action };
}
