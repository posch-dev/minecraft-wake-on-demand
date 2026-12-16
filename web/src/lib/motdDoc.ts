import { motdColors, parseMotd } from "./motdText";

export interface DocNode {
  type: string;
  text?: string;
  attrs?: Record<string, string>;
  marks?: { type: string; attrs?: Record<string, string> }[];
  content?: DocNode[];
}

export const MAX_LINES = 2;
const FORMAT_MARKS: Record<string, string> = { l: "bold", o: "italic", n: "underline", m: "strike", k: "obfuscated" };
const VARIABLE = /\{([^{}]+)\}/g;

// why the rich view can not show this text, null when it can: a code it does not know would be lost, a third line does not exist in the game
export function richBlocker(text: string): string | null {
  if (/§(?![0-9a-fA-Fk-oK-OrR]|#[0-9a-fA-F]{6})/.test(text)) return "The text has a code the rich view cannot show. Use Raw.";
  if (text.replaceAll("\\n", "\n").split("\n").length > MAX_LINES) return "The text has more than two lines. Use Raw.";
  return null;
}

// codes to editor document: variables become chips, a colour that was never set stays unset
export function motdToDoc(text: string): DocNode {
  const lines = parseMotd(text, "");
  return {
    type: "doc",
    content: lines.slice(0, MAX_LINES).map((line) => ({
      type: "paragraph",
      content: line.flatMap((r) => {
        const marks: NonNullable<DocNode["marks"]> = [...r.format].map((f) => ({ type: FORMAT_MARKS[f] }));
        if (r.color) marks.push({ type: "textStyle", attrs: { color: r.color } });
        return r.text.split(VARIABLE).map((part, i): DocNode => (i % 2 ? { type: "variable", attrs: { name: part }, marks } : { type: "text", text: part, marks }));
      }).filter((n) => n.type !== "text" || n.text),
    })),
  };
}

const colorCode = (c: string) => {
  const i = motdColors.indexOf(c.toLowerCase());
  return "§" + (i >= 0 ? "0123456789abcdef"[i] : c.toLowerCase());
};

// editor document to codes: every run says its colour and formats, a reset comes only where a style ends
export function docToMotd(doc: DocNode): string {
  let styled = false;
  return (doc.content ?? [])
    .map((p) => {
      styled = false;
      return (p.content ?? [])
        .map((n) => {
          const text = n.type === "variable" ? "{" + n.attrs?.name + "}" : (n.text ?? "");
          const color = n.marks?.find((m) => m.type === "textStyle")?.attrs?.color;
          const formats = Object.entries(FORMAT_MARKS).filter(([, m]) => n.marks?.some((x) => x.type === m)).map(([l]) => l).join("");
          const head = (color ? colorCode(color) : styled ? "§r" : "") + [...formats].map((f) => "§" + f).join("");
          styled = !!(color || formats);
          return head + text;
        })
        .join("");
    })
    .join("\\n");
}
