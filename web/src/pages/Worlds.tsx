import { useEffect, useRef, useState } from "react";

import { Confirm } from "@/components/ui/confirm";
import { DeleteWorldDialog } from "@/components/worlds/DeleteWorldDialog";
import { NewWorldDialog } from "@/components/worlds/NewWorldDialog";
import { Notice } from "@/components/worlds/Notice";
import { RenameWorldDialog } from "@/components/worlds/RenameWorldDialog";
import { WorldIconDialog } from "@/components/worlds/WorldIconDialog";
import { WorldsCard } from "@/components/worlds/WorldsCard";
import { api } from "@/lib/api";
import { useDashboard } from "@/lib/live";
import type { Ask } from "@/lib/question";
import { restartWorldState } from "@/lib/worldSettings";
import { useNow } from "@/lib/useNow";
import { useReloadOnStatus } from "@/lib/useReloadOnStatus";
import { errorText, useLoaded, type Say, type World, type WorldsView } from "@/lib/worlds";
import { shownName } from "@/lib/worldName";

const asksNew = () => /[?&]new\b/.test(location.hash);

// worlds: list with Use, New, Delete; reloads when the server changes state or a change ends
export function Worlds() {
  const worlds = useLoaded<WorldsView>("/worlds");
  const { view } = useDashboard();
  const now = useNow();
  const [say, setSay] = useState<Say | null>(null);
  const [ask, setAsk] = useState<Ask | null>(null);
  // #/world?new (the no-world notice) opens the dialog, also when the page is open already
  const [creating, setCreating] = useState(() => asksNew());
  const [deleting, setDeleting] = useState<World | null>(null);
  const [renaming, setRenaming] = useState<World | null>(null);
  const [picking, setPicking] = useState<World | null>(null);
  const waitingDelete = useRef(false);
  useEffect(() => {
    const on = () => {
      if (!asksNew()) return;
      history.replaceState(null, "", "#/world");
      setCreating(true);
    };
    addEventListener("hashchange", on);
    // the link stays out of the history, a reload does not open it again
    if (asksNew()) history.replaceState(null, "", "#/world");
    return () => removeEventListener("hashchange", on);
  }, []);

  const status = view?.status;
  useReloadOnStatus(worlds, (changed) => {
    // the background delete ended: say how it went
    if (waitingDelete.current && !changed?.busy && changed?.change_result) {
      waitingDelete.current = false;
      setSay({ ok: !changed.change_failed, text: changed.change_result });
    }
  });

  const use = async (w: World) => {
    const note = await api.get<{ note: string }>("/worlds/backup-note").then(
      (n) => n.note,
      () => "",
    );
    setAsk({
      title: "Use this world?",
      subject: shownName(w.name),
      text: "It is played from the next start. Check that the server version fits it.\n" + note,
      yes: "Use",
      run: () =>
        void api.post("/worlds/use", { name: w.name }).then(
          () => (
            setSay({
              ok: true,
              text: shownName(w.name) + " is used from the next start",
            }),
            worlds.reload()
          ),
          (e) => setSay({ ok: false, text: errorText(e) }),
        ),
    });
  };

  const data = worlds.data;
  return (
    <>
      <div className="mx-auto flex max-w-5xl flex-col gap-4 sm:gap-6">
        <Notice say={say} />
        {worlds.error && <p className="text-sm font-bold text-amber">{worlds.error}</p>}
        {!data && !worlds.error && <p className="text-center text-sm text-muted">Loading...</p>}
        {data && <WorldsCard view={data} online={status?.state === "online"} now={now} onIcon={setPicking} onRename={setRenaming} onUse={(w) => void use(w)} onDelete={setDeleting} onNew={() => setCreating(true)} />}
        <Confirm ask={ask} onClose={() => setAsk(null)} />
        {creating && (
          <NewWorldDialog
            open={creating}
            worlds={data?.worlds ?? []}
            onClose={() => setCreating(false)}
            onDone={(name) => {
              setCreating(false);
              setSay({
                ok: true,
                text: "World " + shownName(name) + " created and active",
              });
              worlds.reload();
              restartWorldState();
            }}
          />
        )}
        <WorldIconDialog
          world={picking}
          worlds={data?.worlds ?? []}
          onClose={() => setPicking(null)}
          onDone={() => {
            setPicking(null);
            worlds.reload();
          }}
        />
        {renaming && (
          <RenameWorldDialog
            world={renaming}
            worlds={data?.worlds ?? []}
            onClose={() => setRenaming(null)}
            onDone={(name) => {
              setRenaming(null);
              setSay({ ok: true, text: shownName(renaming.name) + " is now " + shownName(name) });
              worlds.reload();
              restartWorldState();
            }}
          />
        )}
        <DeleteWorldDialog
          world={deleting}
          onClose={() => setDeleting(null)}
          onDone={(name) => {
            setDeleting(null);
            waitingDelete.current = true;
            setSay({ ok: true, text: "Deleting " + name + "..." });
            worlds.reload();
          }}
        />
      </div>
    </>
  );
}
