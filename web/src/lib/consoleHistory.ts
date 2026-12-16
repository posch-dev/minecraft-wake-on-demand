const KEY = "mcwod-console-history";
const MAX = 200;

type Store = Pick<Storage, "getItem" | "setItem">;

// sent commands, oldest first, kept per device in the browser storage; arrow keys walk them
export function createHistory(store: Store | undefined) {
  const read = (): string[] => {
    try {
      const list: unknown = JSON.parse(store?.getItem(KEY) ?? "[]");
      return Array.isArray(list) ? list.filter((c): c is string => typeof c === "string") : [];
    } catch {
      return [];
    }
  };
  const commands = read();
  let pos = commands.length;

  return {
    // puts a sent command in, no empties, no repeat of the last one
    remember(cmd: string) {
      if (cmd && commands[commands.length - 1] !== cmd) commands.push(cmd);
      commands.splice(0, commands.length - MAX);
      pos = commands.length;
      try {
        store?.setItem(KEY, JSON.stringify(commands));
      } catch {
        // storage full or blocked: the history still works until the page closes
      }
    },
    // arrow up: older command, stays on the oldest
    older(current: string): string {
      if (commands.length === 0) return current;
      pos = Math.max(pos - 1, 0);
      return commands[pos];
    },
    // arrow down: newer command, empty after the newest
    newer(current: string): string {
      if (pos >= commands.length) return current;
      pos++;
      return commands[pos] ?? "";
    },
  };
}

const history = createHistory(typeof window === "undefined" ? undefined : localStorage);
export const { remember, older, newer } = history;
