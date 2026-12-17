import { RefreshCw, SendHorizontal } from "lucide-react";
import { useRef, useState } from "react";

import { MotdSpan } from "@/components/look/MotdSpan";
import { ActionButton } from "@/components/ui/action-button";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { DownloadMenu } from "@/components/ui/download-menu";
import { FollowScroll } from "@/components/ui/follow-scroll";
import { Hint } from "@/components/ui/hint";
import { TextField } from "@/components/ui/text-field";
import { api, ApiError } from "@/lib/api";
import { tab, type Cycle } from "@/lib/complete";
import { useCompletionLists } from "@/lib/consoleComplete";
import { newer, older, remember } from "@/lib/consoleHistory";
import { useRuns } from "@/lib/consoleRuns";
import { useConsole } from "@/lib/console";
import { useDashboard } from "@/lib/live";

const tone = (l: string) =>
  l.startsWith("> ") ? "text-sky" : l.startsWith("! ") ? "text-blood" : l.startsWith("--") ? "text-muted" : /\/(ERROR|FATAL)\]/.test(l) ? "text-blood" : /\/WARN\]/.test(l) ? "text-amber" : "";

// server console: live tail with Minecraft colours, RCON line with history (arrow up/down, kept per device) and Tab completion (Tab button on the phone only); locked with the reason while the server is off
export function Console() {
  const { view, live } = useDashboard();
  const locked = view ? view.locked.console : live ? "Loading..." : "Connecting...";
  const { lines, ended, push, reconnect } = useConsole(!locked);
  const [text, setText] = useState("");
  const [shown, setShown] = useState<{ head: string; options: string[] }>({ head: "", options: [] });
  const cycle = useRef<Cycle | null>(null);
  const { lists, refresh } = useCompletionLists();
  const runsOf = useRuns(lines);

  function complete() {
    const r = tab(text, lists.current.commands, lists.current.players, cycle.current);
    cycle.current = r.cycle;
    setShown({ head: r.head, options: r.options });
    setText(r.text);
  }

  async function send(raw: string) {
    const command = raw.trim();
    if (!command) return;
    remember(command);
    setText("");
    setShown({ head: "", options: [] });
    push("> " + command);
    try {
      const r = await api.post<{ ok: boolean; message?: string; error?: string }>("/rcon", { command });
      push(...(r.ok ? r.message?.trim() || "(no output)" : "! " + r.error).split("\n"));
    } catch (e) {
      push("! " + (e instanceof ApiError ? e.message : "McWOD not reachable"));
    }
  }

  return (
    <div className="mx-auto flex h-full min-h-72 flex-col gap-3 [[data-short]_&]:min-h-0">
      <Card className="relative flex min-h-0 flex-1 flex-col p-0 sm:p-0">
        <DownloadMenu className="absolute top-1 right-1 z-10 bg-panel/80" choices={[{ label: "Console lines", detail: `The ${lines.length} lines in this window.`, method: "POST", path: () => "/console/export", body: (settings) => ({ lines, settings }) }]} />
        <FollowScroll count={lines.length} className="min-h-0 flex-1">
          <div className="p-3 pr-14 font-mono text-xs leading-5 sm:text-sm">
            {lines.length === 0 && <p className="font-sans text-muted">{locked ?? "Waiting for the server..."}</p>}
            {lines.map((l, i) => (
              <div key={i} className={"whitespace-pre-wrap [overflow-wrap:anywhere] " + tone(l)}>
                {runsOf(l)?.map((r, k) => (
                  <MotdSpan key={k} run={r} />
                )) ?? (l || " ")}
              </div>
            ))}
          </div>
        </FollowScroll>
      </Card>
      {ended && !locked && (
        <Button className="self-start" onClick={reconnect}>
          <RefreshCw className="size-4" /> Reconnect
        </Button>
      )}
      {shown.options.length > 1 && (
        <div aria-label="Completions" className="flex flex-wrap gap-2 font-mono text-xs">
          {shown.options.map((o) => (
            <Button
              key={o}
              kind={text === shown.head + o ? "main" : "normal"}
              className="h-9 px-3 font-mono text-xs"
              onClick={() => {
                setText(shown.head + o + " ");
                setShown({ head: "", options: [] });
              }}
            >
              {o}
            </Button>
          ))}
        </div>
      )}
      <form
        className="flex items-start gap-2"
        onSubmit={(e) => {
          e.preventDefault();
          void send(text);
        }}
      >
        <Hint short={locked ?? "RCON command, arrow up for older ones, Tab completes"} className="min-w-0 flex-1">
          <TextField
            label="Command"
            hideLabel
            placeholder="/say hello"
            autoComplete="off"
            autoCapitalize="off"
            spellCheck={false}
            disabled={!!locked}
            value={text}
            onFocus={refresh}
            onChange={(e) => {
              setText(e.target.value);
              setShown({ head: "", options: [] });
            }}
            onKeyDown={(e) => {
              if (e.key === "Tab" && !e.shiftKey && text) {
                e.preventDefault();
                complete();
              }
              if (e.key === "ArrowUp" || e.key === "ArrowDown") {
                e.preventDefault();
                setText(e.key === "ArrowUp" ? older(text) : newer(text));
              }
            }}
          />
        </Hint>
        <ActionButton type="button" hint="Complete the last word (Tab)" locked={locked} aria-label="Complete" className="h-12 px-3 text-xs sm:hidden" onClick={complete}>
          Tab
        </ActionButton>
        <ActionButton type="submit" hint="Send" locked={locked} aria-label="Send" className="h-12 w-14 px-0">
          <SendHorizontal className="size-5" />
        </ActionButton>
      </form>
    </div>
  );
}
