import type { Field } from "@/lib/settingsForm";

interface Choice {
  value: string;
  label: string;
}

export interface Setting extends Pick<Field, "id" | "label" | "min" | "max"> {
  kind: "switch" | "number" | "cards" | "dropdown" | "text";
  info?: string;
  // end of the slider when the allowed range is far bigger, typing goes up to max
  slideTo?: number;
  unit?: string;
  // stored value = shown value * scale (the watchdog is stored in ms, shown in s)
  scale?: number;
  choices?: Choice[];
  under?: string;
  // dropdown: show only the label, the value is not meant to be read
  plain?: boolean;
  placeholder?: string;
  // greyed out with the reason while the parent switch is off
  needsParent?: boolean;
}

export interface Group {
  id: string;
  title: string;
  settings: Setting[];
}

export const groups: Group[] = [
  {
    id: "version",
    title: "Version",
    settings: [
      // the version list is filled in by the page, it follows the type
      { id: "version", label: "Minecraft version", kind: "dropdown", plain: true, placeholder: "1.21.4 or LATEST", info: "Changing it can break chunks. Back up first; going back to an older version is risky." },
      {
        id: "type",
        label: "Server type",
        kind: "dropdown",
        plain: true,
        info: "Changing the type may break the world.",
        choices: ["Vanilla", "Paper", "Fabric", "Forge"].map((t) => ({ value: t, label: t })),
      },
      {
        id: "accepts-transfers",
        label: "Connection",
        kind: "dropdown",
        plain: true,
        info: "Transfer: players join McWOD, then connect straight to the server (the host is set on the McWOD page). Proxy: all traffic goes through McWOD; Paper gets the real player IPs, Vanilla and Fabric only see McWOD's (real IPs need Transfer).",
        choices: [
          { value: "true", label: "Transfer" },
          { value: "false", label: "Proxy" },
        ],
      },
    ],
  },
  {
    id: "gameplay",
    title: "Gameplay",
    settings: [
      {
        id: "difficulty",
        label: "Difficulty",
        kind: "cards",
        choices: [
          { value: "peaceful", label: "Peaceful" },
          { value: "easy", label: "Easy" },
          { value: "normal", label: "Normal" },
          { value: "hard", label: "Hard" },
        ],
      },
      {
        id: "gamemode",
        label: "Game mode",
        kind: "cards",
        info: "What new players start in.",
        choices: [
          { value: "survival", label: "Survival" },
          { value: "creative", label: "Creative" },
          { value: "adventure", label: "Adventure" },
          { value: "spectator", label: "Spectator" },
        ],
      },
      { id: "force-gamemode", label: "Force game mode", kind: "switch", under: "gamemode", info: "Everyone joins in this game mode, also players who had another one." },
    ],
  },
  {
    id: "players",
    title: "Joining",
    settings: [
      { id: "max-players", label: "Slots", kind: "number", min: 1, max: 1000, slideTo: 100, info: "How many players fit on the server at once." },
      { id: "player-idle-timeout:on", label: "Kick when idle", kind: "switch" },
      { id: "player-idle-timeout", label: "Idle time", kind: "number", min: 1, max: 1440, slideTo: 120, unit: "min", under: "player-idle-timeout:on", needsParent: true },
    ],
  },
  {
    id: "rules",
    title: "World rules",
    settings: [
      { id: "gameplay:pvp", label: "PvP", kind: "switch", info: "Players can hurt each other." },
      { id: "gameplay:spawn-monsters", label: "Monsters", kind: "switch", info: "Zombies, skeletons and other hostile mobs appear on their own." },
      { id: "gameplay:keep-inventory", label: "Keep inventory", kind: "switch", info: "Players keep items and XP when they die." },
      { id: "gameplay:players-sleeping-percentage", label: "Sleep percentage", kind: "number", min: 0, max: 100, unit: "%", info: "How many players must be in bed to skip the night." },
      { id: "gameplay:mob-griefing", label: "Mob griefing", kind: "switch", info: "Creepers and other mobs can change blocks. Villagers need it to farm." },
      { id: "gameplay:fire-tick", label: "Fire spreads", kind: "switch" },
      { id: "gameplay:spawn-phantoms", label: "Phantoms", kind: "switch", info: "They come for players who have not slept for three nights." },
      { id: "spawn-animals", label: "Spawn animals", kind: "switch", info: "Cows, sheep and other animals appear on their own." },
      { id: "spawn-npcs", label: "Spawn villagers", kind: "switch", info: "Villagers appear on their own." },
      { id: "gameplay:enable-command-block", label: "Command blocks", kind: "switch", info: "Command blocks run their commands." },
      { id: "gameplay:allow-flight", label: "Fly without elytra", kind: "switch", info: "Off kicks players who stay in the air. On lets fly hacks hover." },
    ],
  },
  {
    id: "performance",
    title: "Performance",
    settings: [
      { id: "view-distance", label: "View distance", kind: "number", min: 3, max: 32, unit: "chunks", info: "How far players can see. Less is faster." },
      { id: "simulation-distance", label: "Simulation distance", kind: "number", min: 3, max: 32, unit: "chunks", info: "How far around players mobs move and crops grow. Less is faster." },
      { id: "pause-when-empty-seconds:on", label: "Pause when empty", kind: "switch", info: "The world stands still while nobody is online." },
      { id: "pause-when-empty-seconds", label: "Pause after", kind: "number", min: 1, max: 86400, slideTo: 600, unit: "s", under: "pause-when-empty-seconds:on", needsParent: true },
    ],
  },
];

export const advanced: Group = {
  id: "advanced",
  title: "Advanced",
  settings: [
    { id: "spawn-protection", label: "Spawn protection", kind: "number", min: 0, max: 999, slideTo: 64, unit: "blocks", info: "Only OPs can build this close to the spawn. 0 turns it off." },
    {
      id: "op-permission-level",
      label: "OP permission level",
      kind: "dropdown",
      info: "Only Vanilla and Fabric use this. On Paper every OP has all rights.",
      choices: [
        { value: "0", label: "Nothing extra" },
        { value: "1", label: "Build at the spawn" },
        { value: "2", label: "Cheats and command blocks" },
        { value: "3", label: "Kick, ban and OP players" },
        { value: "4", label: "Everything, also stop" },
      ],
    },
    { id: "gameplay:fire-spread-radius", label: "Fire spread radius", kind: "number", min: -1, max: 99999, slideTo: 256, unit: "blocks", under: "gameplay:fire-tick", needsParent: true, info: "How far from players fire spreads. -1 = also far from players." },
    { id: "prevent-proxy-connections", label: "Block proxy connections", kind: "switch", info: "Players come through McWOD, this can block every join." },
    { id: "resource-pack", label: "Resource pack URL", kind: "text", info: "Players are offered this pack when they join. Empty = no pack." },
    { id: "require-resource-pack", label: "Require resource pack", kind: "switch", info: "Players who decline the pack are kicked." },
    { id: "resource-pack-sha1", label: "Resource pack SHA-1", kind: "text", placeholder: "auto", info: "Filled in when the URL is saved. Overwrite by hand if the pack changes without a new link." },
    { id: "max-tick-time:on", label: "Tick watchdog", kind: "switch", info: "Stops the server when one tick hangs too long." },
    { id: "max-tick-time", label: "Watchdog limit", kind: "number", min: 1, max: 3600, slideTo: 120, unit: "s", scale: 1000, under: "max-tick-time:on", needsParent: true },
  ],
};

export const allSettings = [...groups, advanced].flatMap((g) => g.settings);
