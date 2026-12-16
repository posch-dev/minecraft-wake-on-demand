import { useSyncExternalStore } from "react";

import { api, onUnauthorized, setCsrf } from "./api";

export interface AuthState {
  has_password: boolean;
  logged_in: boolean;
  // no login in force (localhost, or LAN with the password off)
  open?: boolean;
  // setup mode: only the setup page, logged_in = setup token entered
  setup?: boolean;
  csrf?: string;
}

export const MIN_PASSWORD = 8;

let state: AuthState | null = null;
const subs = new Set<() => void>();

function set(s: AuthState) {
  state = s;
  setCsrf(s.csrf);
  subs.forEach((f) => f());
}

onUnauthorized(() => state?.logged_in && set({ has_password: true, logged_in: false, setup: state.setup }));

export const loadAuth = () => api.get<AuthState>("/auth").then(set);
export const unlockSetup = (token: string) => api.post<AuthState>("/setup/unlock", { token }).then(set);
export const login = (password: string) => api.post<AuthState>("/auth/login", { password }).then(set);
// shows the login even when the call fails, the server drops the session on its own after 30 days
export const logout = () =>
  api.post("/auth/logout").then(
    () => set({ has_password: true, logged_in: false }),
    () => set({ has_password: true, logged_in: false }),
  );
export const changePassword = (current: string, newPassword: string) => api.post("/auth/password", { current, new_password: newPassword });

// null until the first /api/auth answer
export const useAuth = () => useSyncExternalStore((f) => (subs.add(f), () => subs.delete(f)), () => state);
