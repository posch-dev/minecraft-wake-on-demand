import { useCallback, useEffect, useState } from "react";

import { api } from "./api";
import { useDashboard } from "./live";

// one right as the page edits it: on the list, saved but not in the server's file before the next start
export interface PlayerRight {
  on: boolean;
  waiting: boolean;
}

// one name from GET /api/players, snake_case as the server writes it; wake: true = wake list, false = blacklist, null = neither
export interface PlayerRow {
  name: string;
  online: boolean;
  whitelist: PlayerRight;
  op: PlayerRight;
  ban: PlayerRight;
  wake: boolean | null;
  reason?: string;
  uuid?: string;
  color?: string;
  last_seen?: string;
  seconds: number;
  sessions: number;
}

export interface PlayersView {
  players: PlayerRow[];
  whitelist_on?: boolean;
  wake_listed: boolean;
  rcon_lock?: string;
  read_error?: string;
}

export type PlayerAction = "whitelist-add" | "whitelist-remove" | "op" | "deop" | "ban" | "pardon" | "kick" | "wake-yes" | "wake-no" | "wake-default";

// the switch of "Can wake" shows the default for a name on no list; the action that gives the wanted state, default whenever it already is the default
export const wakeAction = (on: boolean, wakeListed: boolean): PlayerAction => (on === !wakeListed ? "wake-default" : on ? "wake-yes" : "wake-no");

export const validName = (s: string) => /^[A-Za-z0-9_]{1,16}$/.test(s);

// ban reason rule of the wrapper, empty = none
export const validReason = (s: string) => s === "" || /^[A-Za-z0-9 .,_-]{1,100}$/.test(s);

export const playerAction = (action: PlayerAction, name = "", reason = "") => api.post<{ message?: string }>("/players/action", { action, name, reason });

// the roster; read again when who is on or the server state changes, and after every change
export function usePlayers() {
  const { view: dash } = useDashboard();
  const [view, setView] = useState<PlayersView | null>(null);
  const [error, setError] = useState<string | null>(null);
  const reload = useCallback(
    () =>
      api.get<PlayersView>("/players").then(
        (v) => (setView(v), setError(null)),
        (e: unknown) => setError(e instanceof Error ? e.message : String(e)),
      ),
    [],
  );
  const key = dash ? (dash.status?.state ?? "") + "|" + dash.players.map((p) => p.name).join(",") : "";
  useEffect(() => {
    void reload();
  }, [reload, key]);
  return { view, error, reload };
}
