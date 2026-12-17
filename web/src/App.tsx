import { useEffect, useRef, useState, type ReactNode } from "react";

import { AppShell } from "@/layout/AppShell";
import { nav } from "@/layout/nav";
import { loadAuth, useAuth } from "@/lib/auth";
import { mayLeave } from "@/lib/leaveGuard";
import { useUninstallEnd } from "@/lib/uninstall";
import { UninstallEnd } from "@/components/uninstall/UninstallEnd";
import { Backups } from "@/pages/Backups";
import { Console } from "@/pages/Console";
import { Dashboard } from "@/pages/Dashboard";
import { GameSettings } from "@/pages/GameSettings";
import { History } from "@/pages/History";
import { Log } from "@/pages/Log";
import { Look } from "@/pages/Look";
import { Login } from "@/pages/Login";
import { McWod } from "@/pages/McWod";
import { Players } from "@/pages/Players";
import { Server } from "@/pages/Server";
import { Webhooks } from "@/pages/Webhooks";
import { Addons } from "@/pages/Addons";
import { Datapacks } from "@/pages/Datapacks";
import { Worlds } from "@/pages/Worlds";
import { Setup } from "@/pages/Setup";
import { SetupToken } from "@/pages/SetupToken";

const route = () => {
  const id = location.hash.replace(/^#\//, "").split("?")[0] || "dashboard";
  return id === "worlds" ? "world" : id;
};
// a link that opens over the page instead of being one
const INVITE = "invite";

// hash routing, no router lib; login first
export function App() {
  const [page, setPage] = useState(() => (route() === INVITE ? "dashboard" : route()));
  const [inviting, setInviting] = useState(() => route() === INVITE);
  const [down, setDown] = useState(false);
  const auth = useAuth();
  const ended = useUninstallEnd();
  const shown = useRef(page);
  useEffect(() => {
    if (location.hash.startsWith("#/worlds")) history.replaceState(null, "", "#/world");
    const stay = () => history.replaceState(null, "", "#/" + shown.current);
    if (route() === INVITE) stay();
    const on = () => {
      const next = route();
      if (location.hash.startsWith("#/worlds")) history.replaceState(null, "", "#/world");
      if (next === shown.current) return;
      if (next === INVITE) {
        stay();
        return setInviting(true);
      }
      // unsaved work: put the old hash back, the page asks and then sets the new one (a ?field= link survives)
      const target = location.hash;
      if (!mayLeave(() => (location.hash = target))) return stay();
      shown.current = next;
      setPage(next);
    };
    // back from another tab or sleep: the session may have run out meanwhile
    const check = () => document.visibilityState === "visible" && loadAuth().then(() => setDown(false), () => setDown(true));
    check();
    addEventListener("hashchange", on);
    document.addEventListener("visibilitychange", check);
    return () => {
      removeEventListener("hashchange", on);
      document.removeEventListener("visibilitychange", check);
    };
  }, []);

  if (ended) return <UninstallEnd reply={ended} />;
  if (auth?.setup) return auth.logged_in ? <Setup /> : <SetupToken />;
  if (!auth?.logged_in) return auth || down ? <Login hasPassword={auth?.has_password ?? true} down={down && !auth} /> : null;
  const item = nav.find((n) => n.id === page) ?? nav[0];
  const pages: Record<string, ReactNode> = { addons: <Addons />, backups: <Backups />, dashboard: <Dashboard />, datapacks: <Datapacks />, console: <Console />, "game-settings": <GameSettings />, history: <History />, log: <Log />, look: <Look />, mcwod: <McWod />, players: <Players />, server: <Server />, webhooks: <Webhooks />, world: <Worlds /> };
  return <AppShell page={item.id} inviting={inviting} onInvite={setInviting}>{pages[item.id]}</AppShell>;
}
