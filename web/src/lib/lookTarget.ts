import { saveTarget } from "@/lib/worldSettings";

// the rest of the look is one tile
export const look = ["badge", "badge-corner", "badge-dot", "motd-mode"];

// the world Save names; none when a badge or MOTD mode edit is there, those hold for every world
export const lookTarget = (state: Parameters<typeof saveTarget>[0], edited: string[]) => (edited.some((id) => look.includes(id)) ? undefined : saveTarget(state));
