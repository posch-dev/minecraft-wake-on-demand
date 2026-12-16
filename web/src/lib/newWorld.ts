// what a setting that is a switch plus a number writes while the switch is off
const OFF: Record<string, string> = { "max-tick-time": "-1", "pause-when-empty-seconds": "-1", "player-idle-timeout": "0" };

// the setting=value pairs of the changed fields, as POST /worlds/new takes them; version, type and hardcore go their own way
export function settingsOf(fields: Record<string, { value: string }>, edits: Record<string, string>) {
  const out: Record<string, string> = {};
  const now = (id: string) => edits[id] ?? fields[id]?.value;
  for (const id of Object.keys(edits)) {
    const base = id.replace(/:on$/, "");
    if (["version", "type", "hardcore"].includes(base)) continue;
    out[base.replace(/^gameplay:/, "")] = base in OFF && now(base + ":on") !== "true" ? OFF[base] : now(base);
  }
  return out;
}

export const fieldOf = (fields: Record<string, unknown>, key: string) => [key, "gameplay:" + key].find((id) => id in fields);
