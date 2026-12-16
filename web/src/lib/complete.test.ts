import { describe, expect, it } from "vitest";

import { tab } from "./complete";

const commands = ["say", "save-all", "save-off", "tp", "time"];
const players = ["Gronkh", "GommeHD", "Notch"];

describe("tab completion", () => {
  it("fills in a single command and a space", () => {
    expect(tab("ti", commands, players, null).text).toBe("time ");
  });

  it("keeps the slash", () => {
    expect(tab("/ti", commands, players, null).text).toBe("/time ");
  });

  it("extends to the common start of several", () => {
    expect(tab("sa", commands, players, null).options).toEqual(["say", "save-all", "save-off"]);
    expect(tab("sav", commands, players, null).text).toBe("save-");
  });

  it("walks through the options on every further press", () => {
    const first = tab("sa", commands, players, null);
    const second = tab(first.text, commands, players, first.cycle);
    const third = tab(second.text, commands, players, second.cycle);
    expect([first.text, second.text, third.text]).toEqual(["say", "save-all", "save-off"]);
  });

  it("completes names after the first word, no case", () => {
    expect(tab("tp gr", commands, players, null).text).toBe("tp Gronkh ");
    expect(tab("tp G", commands, players, null).options).toEqual(["Gronkh", "GommeHD"]);
  });

  it("leaves unknown text alone", () => {
    const r = tab("zzz", commands, players, null);
    expect(r).toEqual({ head: "", text: "zzz", options: [], cycle: null });
  });
});
