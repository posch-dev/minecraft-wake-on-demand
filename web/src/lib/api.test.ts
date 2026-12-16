import { afterEach, expect, it, vi } from "vitest";

import { api } from "./api";

afterEach(() => vi.unstubAllGlobals());

it("shares a GET in flight, but never one that started before a write", async () => {
  const fetchMock = vi.fn(async () => new Response("{}"));
  vi.stubGlobal("fetch", fetchMock);

  await Promise.all([api.get("/worlds"), api.get("/worlds")]);
  expect(fetchMock).toHaveBeenCalledTimes(1);

  const old = api.get("/worlds");
  await api.post("/worlds/use", { name: "Notch" });
  await api.get("/worlds");
  await old;
  expect(fetchMock).toHaveBeenCalledTimes(4);
});
