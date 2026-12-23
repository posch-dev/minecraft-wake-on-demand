import { Activity, Archive, Gamepad2, Globe, History, Image, LayoutDashboard, Package, Puzzle, UserPlus, Server, Settings, Terminal, Users, Webhook, type LucideIcon } from "lucide-react";

export interface NavItem {
  id: string;
  label: string;
  icon: LucideIcon;
  // where it stands and what it changes: the picked world, the whole server, "popup" = no page, opens over the current one; none = alone on top of the menu
  scope?: "world" | "server" | "popup";
}

export const nav: NavItem[] = [
  { id: "dashboard", label: "Dashboard", icon: LayoutDashboard },
  { id: "game-settings", label: "Game settings", icon: Gamepad2, scope: "world" },
  { id: "datapacks", label: "Datapacks", icon: Package, scope: "world" },
  { id: "addons", label: "Plugins & Mods", icon: Puzzle, scope: "world" },
  { id: "look", label: "Look", icon: Image, scope: "world" },
  { id: "world", label: "World", icon: Globe, scope: "world" },
  { id: "players", label: "Players", icon: Users, scope: "server" },
  { id: "server", label: "Server", icon: Server, scope: "server" },
  { id: "backups", label: "Backups", icon: Archive, scope: "server" },
  { id: "console", label: "Console", icon: Terminal, scope: "server" },
  { id: "log", label: "Log", icon: Activity, scope: "server" },
  { id: "history", label: "History", icon: History, scope: "server" },
  { id: "webhooks", label: "Webhooks", icon: Webhook, scope: "server" },
  { id: "mcwod", label: "McWOD", icon: Settings, scope: "server" },
  { id: "invite", label: "Invite", icon: UserPlus, scope: "popup" },
];
