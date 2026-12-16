import type { MotdRun } from "./look";

const NAMED = ["#000000", "#0000aa", "#00aa00", "#00aaaa", "#aa0000", "#aa00aa", "#ffaa00", "#aaaaaa", "#555555", "#5555ff", "#55ff55", "#55ffff", "#ff5555", "#ff55ff", "#ffff55", "#ffffff"];
const FORMATS = "klmno";
const HEX = /^#[0-9a-fA-F]{6}$/;

// the 16 chat colours, index = code digit
export const motdColors = NAMED;

// cuts typed text (§ codes, §#rrggbb, \n) into lines of runs like the server does; a colour code resets the formats
export function parseMotd(text: string, fallback = "#ffffff"): MotdRun[][] {
  const lines: MotdRun[][] = [[]];
  let color = fallback;
  let format = "";
  let buf = "";
  const flush = () => {
    if (buf) lines[lines.length - 1].push({ text: buf, color, format });
    buf = "";
  };
  const s = text.replaceAll("\\n", "\n");
  for (let i = 0; i < s.length; i++) {
    const ch = s[i];
    if (ch === "\n") {
      flush();
      lines.push([]);
    } else if (ch !== "§" || i + 1 >= s.length) buf += ch;
    else {
      const code = s[++i].toLowerCase();
      const hex = code === "#" ? s.substring(i, i + 7) : "";
      const digit = "0123456789abcdef".indexOf(code);
      if (HEX.test(hex)) {
        flush();
        [color, format] = [hex.toLowerCase(), ""];
        i += 6;
      } else if (digit >= 0 || code === "r") {
        flush();
        [color, format] = [digit >= 0 ? NAMED[digit] : fallback, ""];
      } else if (FORMATS.includes(code)) {
        flush();
        if (!format.includes(code)) format += code;
      }
    }
  }
  flush();
  return lines;
}

// puts {name} to its value, unknown names stay
export const fillVariables = (text: string, values: Record<string, string>) => text.replace(/\{([^{}]+)\}/g, (m, n: string) => values[n] ?? m);

// wraps the selection in a code and resets after it; nothing selected = the code goes at the cursor
export function wrapSelection(text: string, start: number, end: number, code: string) {
  const open = "§" + code;
  if (start === end) return { text: text.slice(0, start) + open + text.slice(end), cursor: start + open.length };
  const after = text.slice(end);
  const close = after.startsWith("§r") ? "" : "§r";
  return { text: text.slice(0, start) + open + text.slice(start, end) + close + after, cursor: end + open.length + close.length };
}
