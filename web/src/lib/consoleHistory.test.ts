import { describe, expect, it } from "vitest";

import { createHistory } from "./consoleHistory";

const memory = () => {
  const data: Record<string, string> = {};
  return { getItem: (k: string) => data[k] ?? null, setItem: (k: string, v: string) => void (data[k] = v) };
};

describe("console history", () => {
  it("walks up and down, empty after the newest", () => {
    const h = createHistory(memory());
    h.remember("list");
    h.remember("tps");
    expect(h.older("")).toBe("tps");
    expect(h.older("")).toBe("list");
    expect(h.older("")).toBe("list");
    expect(h.newer("")).toBe("tps");
    expect(h.newer("")).toBe("");
  });

  it("skips empties and a repeat of the last command", () => {
    const h = createHistory(memory());
    h.remember("list");
    h.remember("list");
    h.remember("");
    expect(h.older("")).toBe("list");
    expect(h.older("")).toBe("list");
  });

  it("is still there after a reload and keeps the newest 200", () => {
    const store = memory();
    const h = createHistory(store);
    for (let i = 0; i < 250; i++) h.remember("say " + i);
    const again = createHistory(store);
    expect(again.older("")).toBe("say 249");
    for (let i = 0; i < 300; i++) again.older("");
    expect(again.older("")).toBe("say 50");
  });

  it("copes with broken storage", () => {
    const h = createHistory({ getItem: () => "{nope", setItem: () => { throw new Error("full"); } });
    h.remember("list");
    expect(h.older("")).toBe("list");
  });
});
