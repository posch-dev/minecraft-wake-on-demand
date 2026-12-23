import { ChevronDown } from "lucide-react";
import { useEffect, useState, type FormEvent } from "react";

import { BanDialog } from "@/components/players/BanDialog";
import { PlayerDot } from "@/components/players/PlayerDot";
import { PlayerStats } from "@/components/players/PlayerStats";
import { RightPick } from "@/components/players/RightPick";
import { WakePick } from "@/components/players/WakePick";
import { WhitelistSwitches } from "@/components/players/WhitelistSwitches";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Confirm } from "@/components/ui/confirm";
import { TextField } from "@/components/ui/text-field";
import { hashParams } from "@/lib/fieldFocus";
import { useFlash } from "@/lib/useFlash";
import { cn } from "@/lib/cn";
import { compact, full, whenText } from "@/lib/format";
import { playerAction, usePlayers, validName, type PlayerAction, type PlayerRow } from "@/lib/players";
import type { Ask } from "@/lib/question";
import { useNow } from "@/lib/useNow";

const NOTICE_MS = 6000;

// one line under the name: tags, then when and how long; online is the loud part
function Line({ p, now }: { p: PlayerRow; now: number }) {
  return (
    <span className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-muted tabular-nums">
      {p.online && <Badge tone="active">Online</Badge>}
      {p.ban.on && <Badge tone="bad">Banned</Badge>}
      {p.op.on && <Badge tone="op">OP</Badge>}
      {p.whitelist.on && <Badge tone="listed">Whitelisted</Badge>}
      {!p.online && <span>{p.last_seen ? whenText(p.last_seen, now) : "never joined"}</span>}
    </span>
  );
}

function Facts({ p }: { p: PlayerRow }) {
  return (
    <dl className="grid grid-cols-[auto_1fr] gap-x-4 text-sm tabular-nums">
      <dt className="text-muted">Sessions</dt>
      <dd>{p.sessions}</dd>
      <dt className="text-muted">Play time</dt>
      <dd>{compact(p.seconds)}</dd>
      <dt className="text-muted">Last seen</dt>
      <dd>{p.online ? "Online now" : p.last_seen ? full(p.last_seen) : "Never"}</dd>
      {p.ban.on && (
        <>
          <dt className="text-muted">Ban reason</dt>
          <dd className="break-words">{p.reason ?? "None given"}</dd>
        </>
      )}
    </dl>
  );
}

// one list of everybody known: tap a name for its sessions and rights; every change goes to the server at once
export function Players() {
  const { view, error, reload } = usePlayers();
  const now = useNow();
  const [notice, flash] = useFlash<{ text: string; bad: boolean }>(NOTICE_MS);
  const [ask, setAsk] = useState<Ask | null>(null);
  const [open, setOpen] = useState<string | null>(null);
  const [banning, setBanning] = useState<{ name: string } | null>(null);
  const [adding, setAdding] = useState("");
  // #/players?open=Name from the palette: unfold that player, then drop the query
  useEffect(() => {
    const check = () => {
      const name = hashParams().get("open");
      if (!name) return;
      setOpen(name);
      history.replaceState(null, "", "#/players");
    };
    check();
    addEventListener("hashchange", check);
    return () => removeEventListener("hashchange", check);
  }, []);
  const say = (text: string, bad: boolean) => flash({ text, bad });
  const run = async (action: PlayerAction, name: string, why = "") => {
    try {
      say((await playerAction(action, name, why)).message?.trim() || "Done.", false);
    } catch (e) {
      say(e instanceof Error && e.message ? e.message : "Failed.", true);
    } finally {
      void reload();
    }
  };
  const set = (name: string) => (action: PlayerAction) => (action === "ban" ? setBanning({ name }) : void run(action, name));
  const kick = (name: string) =>
    setAsk({
      title: "Kick player?",
      text: "Joining again is possible right away.",
      yes: "Kick",
      danger: true,
      subject: name,
      run: () => void run("kick", name),
    });
  const add = (e: FormEvent) => {
    e.preventDefault();
    if (!validName(adding)) return;
    void run("whitelist-add", adding);
    setAdding("");
  };

  if (!view) return <p className="text-center text-sm text-muted">{error ?? "Loading..."}</p>;
  const online = view.players.filter((p) => p.online).length;

  return (
    <div className="mx-auto flex max-w-5xl flex-col gap-4 sm:gap-6">
      <Card>
        <div className="mb-4 flex items-baseline justify-between">
          <h2 className="heading-pixel text-[0.7rem] text-muted">Players</h2>
          <span className="heading-pixel text-2xl tabular-nums">
            {online}
            <span className="text-sm text-muted"> online</span>
          </span>
        </div>
        {notice && (
          <p role="status" className={cn("mb-3 whitespace-pre-line break-words text-sm font-bold", notice.bad ? "text-blood" : "text-grass-hi")}>
            {notice.text}
          </p>
        )}
        <WhitelistSwitches reloadKey={view.whitelist_on} />
        {view.read_error && <p className="mb-3 text-sm font-bold text-amber">Could not read the lists: {view.read_error}</p>}
        {view.players.length === 0 ? (
          <p className="text-sm text-muted">{view.read_error ? "Shown once the lists can be read." : "No players yet."}</p>
        ) : (
          <ul className="flex flex-col">
            {view.players.map((p) => {
              const folded = open !== p.name;
              const pick = set(p.name);
              return (
                <li key={p.name} className="border-b-2 border-line last:border-b-0">
                  <button type="button" aria-expanded={!folded} onClick={() => setOpen(folded ? p.name : null)} className="flex min-h-14 w-full cursor-pointer items-center gap-3 px-1 py-1 text-left hover:bg-line">
                    <PlayerDot uuid={p.uuid} color={p.color} offline={!p.online} />
                    <span className="min-w-0 flex-1">
                      <span className="block truncate font-bold">{p.name}</span>
                      <Line p={p} now={now} />
                    </span>
                    <ChevronDown aria-hidden className={cn("size-5 shrink-0 text-muted", !folded && "rotate-180")} />
                  </button>
                  {!folded && (
                    <div className="flex flex-col gap-2 px-1 pb-3">
                      <Facts p={p} />
                      <RightPick label="Whitelisted" right={p.whitelist} acts={{ yes: "whitelist-add", no: "whitelist-remove" }} onSet={pick} />
                      <RightPick label="OP" right={p.op} acts={{ yes: "op", no: "deop" }} onSet={pick} />
                      <WakePick wake={p.wake} wakeListed={view.wake_listed} onSet={(a) => void run(a, p.name)} />
                      <div className="flex gap-2">
                        {p.online && (
                          <Button kind="danger" disabled={!!view.rcon_lock} onClick={() => kick(p.name)}>
                            Kick
                          </Button>
                        )}
                        <Button kind={p.ban.on ? "normal" : "danger"} onClick={() => pick(p.ban.on ? "pardon" : "ban")}>
                          {p.ban.on ? "Unban" : "Ban"}
                        </Button>
                      </div>
                      {p.online && view.rcon_lock && <p className="text-xs text-muted">{view.rcon_lock}</p>}
                    </div>
                  )}
                </li>
              );
            })}
          </ul>
        )}
        <form onSubmit={add} className="mt-4 flex items-start gap-2">
          <div className="min-w-0 flex-1">
            <TextField label="Add or ban a player" placeholder="Player name" value={adding} onChange={(e) => setAdding(e.target.value)} maxLength={16} error={adding === "" || validName(adding) ? undefined : "1-16 letters, digits or _"} />
          </div>
          {/* mt-7 = label height, so an error under the field moves nothing */}
          <Button type="submit" disabled={!validName(adding)} className="mt-7 h-12">
            Add
          </Button>
          <Button kind="danger" disabled={!validName(adding)} className="mt-7 h-12" onClick={() => setBanning({ name: adding })}>
            Ban
          </Button>
        </form>
      </Card>
      <PlayerStats />
      <Confirm ask={ask} onClose={() => setAsk(null)} />
      {banning && (
        <BanDialog
          open
          start={banning}
          players={view.players}
          onClose={() => setBanning(null)}
          onBan={(name, why) => {
            setBanning(null);
            setAdding("");
            void run("ban", name, why);
          }}
        />
      )}
    </div>
  );
}
