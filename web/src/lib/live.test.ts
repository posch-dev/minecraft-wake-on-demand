import { afterEach, expect, it, vi } from "vitest";

import { api } from "./api";
import { loadAuth } from "./auth";
import { useDashboard } from "./live";

// no DOM here: effects run at once
vi.mock("react", () => ({ useEffect: (f: () => void) => f(), useSyncExternalStore: (_: unknown, get: () => unknown) => get() }));

afterEach(() => vi.unstubAllGlobals());

it("writes with the new CSRF token once the stream is back after a McWOD restart", async () => {
  let token = "old";
  const sent: (string | undefined)[] = [];
  vi.stubGlobal("fetch", async (_: string, init: { method: string; headers: Record<string, string> }) => {
    if (init.method === "GET") return new Response(JSON.stringify({ has_password: false, logged_in: true, open: true, csrf: token }));
    sent.push(init.headers["X-CSRF-Token"]);
    return new Response(null, { status: 204 });
  });
  let stream!: { onopen: () => void; onerror: () => void; readyState: number };
  vi.stubGlobal(
    "EventSource",
    class {
      static CLOSED = 2;
      readyState = 0;
      onopen = () => {};
      onerror = () => {};
      addEventListener = () => {};
      constructor() {
        // eslint-disable-next-line @typescript-eslint/no-this-alias
        stream = this;
      }
    },
  );
  await loadAuth();
  useDashboard();
  stream.onopen();
  token = "new";
  stream.onerror();
  stream.onopen();
  await vi.waitFor(async () => {
    await api.post("/actions/wake");
    expect(sent.at(-1)).toBe("new");
  });
});
