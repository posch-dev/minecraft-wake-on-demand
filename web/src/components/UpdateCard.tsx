import { Download } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { ActionButton } from "@/components/ui/action-button";
import { Card } from "@/components/ui/card";
import { Confirm } from "@/components/ui/confirm";
import { perform, plan, type Note } from "@/lib/actions";
import { useDashboard } from "@/lib/live";
import type { Ask } from "@/lib/question";

// McWOD version, the newer one with the changes, Update now and how the last update ended; the page reloads itself when the updated McWOD is back
export function UpdateCard() {
  const { view, live } = useDashboard();
  const s = view?.status;
  const [ask, setAsk] = useState<Ask | null>(null);
  const [note, setNote] = useState<Note | null>(null);
  const from = useRef<string | undefined>(undefined);
  const down = useRef(false);
  // the stream drops while McWOD restarts; back with the same version = rolled back, with another one = this page is the old one
  useEffect(() => {
    if (!from.current) return;
    if (!live) down.current = true;
    else if (down.current && s?.mcwod_version) {
      if (s.mcwod_version !== from.current) window.location.reload();
      else {
        from.current = undefined;
        down.current = false;
        setNote(null);
      }
    }
  }, [live, s?.mcwod_version]);

  const run = async () => {
    from.current = s?.mcwod_version;
    const n = await perform("update-now");
    if (n.bad) from.current = undefined;
    setNote(n);
  };

  return (
    <Card title="Version">
      <p className="text-sm">McWOD {s?.mcwod_version ? "v" + s.mcwod_version : ""}</p>
      {s?.update_version ? (
        <p className="mt-2 text-sm">
          Version v{s.update_version} is available
          {s.update_url && (
            <>
              {" "}
              <a href={s.update_url} target="_blank" rel="noreferrer" className="underline">
                See the changes
              </a>
            </>
          )}
          {s.update_major && <span className="text-orange"> This is a new major version, it is never installed by itself.</span>}
        </p>
      ) : (
        <p className="mt-2 text-sm text-muted">McWOD is up to date.</p>
      )}
      {s?.update_manual && <p className="mt-2 text-sm text-muted [overflow-wrap:anywhere]">No helper on this device, {s.update_manual}</p>}
      <div className="mt-3">
        <ActionButton hint="Installs the new version now" locked={view?.locked["update-now"]} onClick={() => setAsk({ ...plan("update-now", s).ask!, run: () => void run() })}>
          <Download className="size-4" /> Update now
        </ActionButton>
      </div>
      {note && (
        <p role="status" className={note.bad ? "mt-3 text-sm font-bold text-blood" : "mt-3 text-sm text-grass-hi"}>
          {note.text}
        </p>
      )}
      {s?.update_result && (
        <p className={s.update_failed ? "mt-3 text-sm font-bold text-blood [overflow-wrap:anywhere]" : "mt-3 text-sm text-muted"}>Last update: {s.update_result}</p>
      )}
      <Confirm ask={ask} onClose={() => setAsk(null)} />
    </Card>
  );
}
