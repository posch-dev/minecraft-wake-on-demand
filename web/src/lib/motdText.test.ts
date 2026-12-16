import { describe, expect, it } from "vitest";

import { fillVariables, parseMotd, wrapSelection } from "./motdText";

describe("motdText", () => {
  it("parses named and hex colours, formats and lines", () => {
    const [a, b] = parseMotd("§6Hi §l§#ff8800there\\n§rnext");
    expect(a).toEqual([
      { text: "Hi ", color: "#ffaa00", format: "" },
      { text: "there", color: "#ff8800", format: "" },
    ]);
    expect(parseMotd("§6a§lb")[0][1]).toEqual({ text: "b", color: "#ffaa00", format: "l" });
    expect(b).toEqual([{ text: "next", color: "#ffffff", format: "" }]);
  });

  it("wraps a selection and resets after it", () => {
    expect(wrapSelection("hello world", 0, 5, "c")).toEqual({ text: "§chello§r world", cursor: 9 });
    expect(wrapSelection("ab", 1, 1, "l")).toEqual({ text: "a§lb", cursor: 3 });
  });

  it("fills known variables only", () => {
    expect(fillVariables("{players} {x}", { players: "2" })).toBe("2 {x}");
  });
});
