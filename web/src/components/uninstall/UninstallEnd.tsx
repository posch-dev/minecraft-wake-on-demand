import { useEffect, useState } from "react";

import { goneText, uninstallStatus, unreachable, type Uninstall } from "@/lib/uninstall";
import { shownName } from "@/lib/worldName";

// silent polls in a row without an answer after which McWOD counts as gone
const SILENT = 3;

// the last page: stands without McWOD, loads nothing, shows no reconnect hint; while the device part runs it asks the status quietly
export function UninstallEnd({ reply }: { reply: Uninstall }) {
  const [now, setNow] = useState(reply);
  const [gone, setGone] = useState(false);
  const waiting = now.phase === "device" && !gone;

  useEffect(() => {
    if (!waiting) return;
    let silent = 0;
    const t = setInterval(() => {
      uninstallStatus().then(
        (u) => {
          silent = 0;
          if (u.phase !== "device") setNow(u);
        },
        (e) => {
          if (unreachable(e) && ++silent >= SILENT) setGone(true);
        },
      );
    }, 2000);
    return () => clearInterval(t);
  }, [waiting]);

  const backups = Object.entries(now.backups);
  const failed = now.phase === "failed";
  const title = failed ? "McWOD is still on this device" : waiting ? "Removing McWOD from this device..." : now.phase === "manual" ? "Server PC is clean" : "McWOD is removed";
  return (
    <main className="mx-auto flex min-h-dvh w-full max-w-xl flex-col gap-5 bg-ground px-4 py-8 pt-[max(2rem,var(--safe-t,0px))] text-ink">
      <h1 role="status" className={"heading-pixel text-sm " + (failed ? "text-blood" : "")}>
        {title}
      </h1>
      {failed ? (
        <p className="text-sm font-bold text-blood [overflow-wrap:anywhere]">
          Stopped: {now.reason}. {goneText(now)} Reload this page and start the uninstall again to go on from here.
        </p>
      ) : (
        <p className="text-sm text-muted">{waiting ? "Keep this page open, it ends by itself." : "This page stays as it is. It does not reload or reconnect, you can close it."}</p>
      )}
      {now.manual && !failed && (
        <section className="edge bg-panel p-4">
          <h2 className="heading-pixel mb-2 text-[0.7rem] text-orange">Left for you</h2>
          <p className="text-sm font-bold [overflow-wrap:anywhere]">{now.manual}</p>
        </section>
      )}
      <section className="edge bg-panel p-4">
        <h2 className="heading-pixel mb-2 text-[0.7rem] text-muted">Backups that stay on the server PC</h2>
        {backups.length === 0 ? (
          <p className="text-sm text-muted">None.</p>
        ) : (
          <ul className="flex flex-col gap-2">
            {backups.map(([world, path]) => (
              <li key={world} className="text-sm [overflow-wrap:anywhere]">
                <span className="font-bold">{shownName(world)}</span> <span className="font-mono text-muted">{path}</span>
              </li>
            ))}
          </ul>
        )}
      </section>
      <section className="edge bg-panel p-4">
        <h2 className="heading-pixel mb-2 text-[0.7rem] text-muted">Steps</h2>
        <ul className="flex flex-col gap-1 text-sm">
          {now.steps.map((s, i) => (
            <li key={i}>{s}</li>
          ))}
        </ul>
      </section>
    </main>
  );
}
