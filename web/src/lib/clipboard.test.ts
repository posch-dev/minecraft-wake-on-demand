import { afterEach, describe, expect, it, vi } from "vitest";

import { copyText } from "./clipboard";

// page without HTTPS: no navigator.clipboard, only execCommand
function httpPage(execCommand: () => boolean) {
  const area = { value: "", style: {}, select: vi.fn(), remove: vi.fn() };
  vi.stubGlobal("navigator", {});
  vi.stubGlobal("document", { activeElement: null, createElement: () => area, body: { append: vi.fn() }, execCommand });
  return area;
}

afterEach(() => vi.unstubAllGlobals());

describe("copyText", () => {
  it("uses the clipboard API where there is one", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    vi.stubGlobal("navigator", { clipboard: { writeText } });
    expect(await copyText("example.duckdns.org")).toBe(true);
    expect(writeText).toHaveBeenCalledWith("example.duckdns.org");
  });

  it("copies by selection on plain http", async () => {
    const area = httpPage(() => true);
    expect(await copyText("example.duckdns.org")).toBe(true);
    expect(area.value).toBe("example.duckdns.org");
    expect(area.select).toHaveBeenCalled();
    expect(area.remove).toHaveBeenCalled();
  });

  it("says so when nothing works", async () => {
    httpPage(() => false);
    expect(await copyText("example.duckdns.org")).toBe(false);
  });
});
