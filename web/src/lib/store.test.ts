import { describe, expect, it } from "vitest";

import { CATEGORY_GROUPS, categoryLabel, downloadsText, effectiveSort, projectUrl, storeUrl } from "./store";

describe("store", () => {
  it("asks for popular packs without text and keeps paging and category", () => {
    expect(storeUrl("", "relevance", null, 0)).toBe("/worlds/modrinth?q=&sort=downloads&offset=0");
    expect(storeUrl(" vein miner ", "newest", "magic", 40)).toBe("/worlds/modrinth?q=vein+miner&sort=newest&offset=40&category=magic");
  });

  it("keeps the world of a plugin search in front of the paging", () => {
    expect(storeUrl("vein", "downloads", null, 0, "/worlds/addon-search?world=Notchland")).toBe("/worlds/addon-search?world=Notchland&q=vein&sort=downloads&offset=0");
    expect(projectUrl("veinminer", true)).toBe("https://modrinth.com/project/veinminer");
  });

  it("falls back from best match only without text", () => {
    expect(effectiveSort("relevance", "  ")).toBe("downloads");
    expect(effectiveSort("relevance", "x")).toBe("relevance");
    expect(effectiveSort("updated", "")).toBe("updated");
  });

  it("writes labels, counts and links", () => {
    const all = CATEGORY_GROUPS.flatMap((g) => g.items);
    expect(all).toHaveLength(19);
    expect(new Set(all).size).toBe(19);
    expect(CATEGORY_GROUPS.every((g) => g.items.length > 0)).toBe(true);
    expect(categoryLabel("game-mechanics")).toBe("Game mechanics");
    expect(downloadsText(105481479)).toBe("105.5M");
    expect(downloadsText(1234)).toBe("1.2K");
    expect(projectUrl("vein miner")).toBe("https://modrinth.com/datapack/vein%20miner");
  });
});
