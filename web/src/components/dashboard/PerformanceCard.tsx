import type { ReactNode } from "react";

import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import { Meter } from "@/components/ui/meter";
import { Spark } from "@/components/ui/spark";
import { cn } from "@/lib/cn";
import type { Dashboard } from "@/lib/dashboard";
import { bytes } from "@/lib/format";

const tpsLook = (tps: number) => (tps >= 19 ? { word: "smooth", text: "text-grass-hi" } : tps >= 15 ? { word: "ok", text: "text-amber" } : { word: "lagging", text: "text-blood" });

// load while online as tiles that fill the width: TPS and MSPT, CPU, RAM, disk
export function PerformanceCard({ view, className }: { view: Dashboard; className?: string }) {
  const s = view.stats;
  const disk = s?.disk_used_bytes !== undefined && s.disk_free_bytes !== undefined ? s.disk_used_bytes / (s.disk_used_bytes + s.disk_free_bytes) : undefined;
  return (
    <Card title="Performance" className={className}>
      {!s ? (
        <p className="text-sm text-muted">Reading the server...</p>
      ) : (
        <div className="grid grid-cols-2 gap-3">
          <Tile label="TPS" hint="Ticks per second, 20 is perfect" detail={s.tps === undefined ? "Needs Paper or Fabric." : "Under 15 the game feels laggy. Average of the last minute."} className="col-span-2">
            <div className="flex flex-wrap items-end justify-between gap-x-6 gap-y-2">
              <div className="flex items-end gap-3">
                {s.tps === undefined ? (
                  <span className="heading-pixel text-3xl text-muted">–</span>
                ) : (
                  <>
                    <span className={cn("heading-pixel text-3xl tabular-nums", tpsLook(s.tps).text)}>{s.tps.toFixed(1)}</span>
                    <span className="pb-1 text-sm text-muted">{tpsLook(s.tps).word}</span>
                  </>
                )}
              </div>
              <Spark values={view.tps_history} className="h-8 min-w-24 flex-1 text-grass-hi" />
            </div>
            {s.mspt !== undefined && (
              <div className="flex items-center justify-between gap-3 text-sm text-muted">
                <span className="tabular-nums">{Math.round(s.mspt)} ms per tick</span>
                <Spark values={view.mspt_history} className="h-5 min-w-16 flex-1 text-muted" />
              </div>
            )}
          </Tile>
          <Tile label="CPU" hint="Processor load" detail="100 % is one core">
            <span className="heading-pixel text-xl tabular-nums">{s.cpu_percent === undefined ? "–" : Math.round(s.cpu_percent) + "%"}</span>
            {s.cpu_percent !== undefined && <Meter value={s.cpu_percent / 100} label="CPU" />}
          </Tile>
          <Tile label="RAM" hint="Memory in use">
            <span className="heading-pixel text-xl tabular-nums">{s.mem_used_bytes === undefined ? "–" : bytes(s.mem_used_bytes)}</span>
            {s.mem_used_bytes !== undefined && s.mem_limit_bytes ? (
              <>
                <Meter value={s.mem_used_bytes / s.mem_limit_bytes} label="RAM" />
                <span className="text-xs text-muted tabular-nums">of {bytes(s.mem_limit_bytes)}</span>
              </>
            ) : null}
          </Tile>
          <Tile label="Disk" hint="Space of the server folder" className="col-span-2">
            <span className="heading-pixel text-xl tabular-nums">{s.disk_used_bytes === undefined ? "–" : bytes(s.disk_used_bytes)}</span>
            {disk !== undefined && <Meter value={disk} label="Disk" />}
            {s.disk_free_bytes !== undefined && <span className="text-xs text-muted tabular-nums">{bytes(s.disk_free_bytes)} free</span>}
          </Tile>
        </div>
      )}
    </Card>
  );
}

function Tile({ label, hint, detail, className, children }: { label: string; hint: string; detail?: string; className?: string; children: ReactNode }) {
  return (
    <Hint short={hint} detail={detail} className={cn("edge flex min-w-0 flex-col gap-2 bg-raised p-3", className)}>
      <span className="text-xs font-bold text-muted">{label}</span>
      {children}
    </Hint>
  );
}
