import { describe, expect, it } from "vitest";

import { docToMotd, motdToDoc, richBlocker } from "./motdDoc";
import { parseMotd } from "./motdText";

const same = (a: string, b: string) => {
  const flat = (s: string) => parseMotd(s, "").map((l) => l.reduce<typeof l>((o, r) => (o.at(-1)?.color === r.color && o.at(-1)?.format === r.format ? [...o.slice(0, -1), { ...r, text: o.at(-1)!.text + r.text }] : [...o, r]), []));
  return expect(flat(a)).toEqual(flat(b));
};
const trip = (s: string) => docToMotd(motdToDoc(s));

describe("motdDoc", () => {
  it.each([
    "plain",
    "§6gold §#ff8800hex",
    "§l§obold italic§r plain",
    "§c§lred §nand underlined§mand struck",
    "§kfuzz§r after",
    "hi {world}, {players} here\\n§aline two {random:a|b|c}",
    "§e{player_names}",
    "§fwhite stays",
  ])("keeps %s", (s) => same(trip(s), s));

  it("writes canonical codes", () => {
    expect(trip("§l§6a§rb")).toBe("§6a§rb");
    expect(trip("a\\n§#FF0000b")).toBe("a\\n§#ff0000b");
  });

  it("makes variables chips and no empty text nodes", () => {
    expect(motdToDoc("{world}").content![0].content).toEqual([{ type: "variable", attrs: { name: "world" }, marks: [] }]);
  });

  it("blocks what rich would lose", () => {
    expect(richBlocker("§6ok §#ff8800x\\nline")).toBeNull();
    expect(richBlocker("§zbad")).toMatch(/Raw/);
    expect(richBlocker("a\\nb\\nc")).toMatch(/two lines/);
  });
});
