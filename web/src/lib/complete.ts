export interface Cycle {
  head: string;
  options: string[];
  at: number;
}

// what a Tab press does: the new text, the options to show (more than one) after the text `head`, the cycle to pass to the next press
interface TabResult {
  head: string;
  text: string;
  options: string[];
  cycle: Cycle | null;
}

function commonStart(options: string[]): string {
  let end = options[0].length;
  for (const o of options) while (o.slice(0, end).toLowerCase() !== options[0].slice(0, end).toLowerCase()) end--;
  return options[0].slice(0, end);
}

// completes the last word: commands for the first one (a leading slash stays), player names for the rest
export function tab(text: string, commands: string[], players: string[], cycle: Cycle | null): TabResult {
  if (cycle && text === cycle.head + cycle.options[cycle.at]) {
    const at = (cycle.at + 1) % cycle.options.length;
    return { head: cycle.head, text: cycle.head + cycle.options[at], options: cycle.options, cycle: { ...cycle, at } };
  }
  const cut = text.lastIndexOf(" ") + 1;
  const slash = cut === 0 && text.startsWith("/") ? "/" : "";
  const head = text.slice(0, cut) + slash;
  const word = text.slice(head.length).toLowerCase();
  const options = (cut === 0 ? commands : players).filter((n) => n.toLowerCase().startsWith(word));
  if (options.length === 0) return { head, text, options, cycle: null };
  if (options.length === 1) return { head, text: head + options[0] + " ", options: [], cycle: null };
  const common = commonStart(options);
  if (common.length > word.length) return { head, text: head + common, options, cycle: null };
  return { head, text: head + options[0], options, cycle: { head, options, at: 0 } };
}
