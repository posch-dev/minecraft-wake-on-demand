export type ServerState = "asleep" | "waking" | "starting" | "online" | "stopping";

export const stateInfo: Record<ServerState, { short: string; detail: string }> = {
  asleep: { short: "Minecraft is not running", detail: "The PC may still be on. A join wakes it." },
  waking: { short: "Waking the PC", detail: "Wake-on-LAN sent, waiting for SSH." },
  starting: { short: "Starting Minecraft", detail: "Container is up, waiting for the first status answer." },
  online: { short: "Players can join", detail: "Minecraft answers status pings." },
  stopping: { short: "Stopping Minecraft", detail: "The container is shutting down." },
};
