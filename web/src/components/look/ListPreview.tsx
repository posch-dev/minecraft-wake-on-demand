import { Pencil } from "lucide-react";

import { MotdSpan } from "@/components/look/MotdSpan";
import { DropZone } from "@/components/ui/drop-zone";
import { Card } from "@/components/ui/card";
import { Hint } from "@/components/ui/hint";
import { cn } from "@/lib/cn";
import { iconUrl, lookStates, type LookPreview, type LookState, type MotdRun, type StagedIcons } from "@/lib/look";

const when: Record<LookState, string> = {
  asleep: "Server asleep",
  waking: "Server starting",
  online: "Server online",
};
const LINES = 2;

function Pen({ label, onClick, className }: { label: string; onClick: () => void; className?: string }) {
  return (
    <button type="button" aria-label={label} onClick={onClick} className={cn("edge absolute top-0 right-0 flex size-9 items-center justify-center bg-raised text-ink hover:bg-line focus-visible:opacity-100 sm:opacity-0 sm:group-hover:opacity-100", className)}>
      <Pencil className="size-4" />
    </button>
  );
}

// pencils on the icon and the MOTD of a state; without them the preview only shows
export interface Edit {
  icon: (state: LookState) => void;
  drop: (state: LookState, file: File) => void;
  motd: (state: LookState) => void;
  staged: StagedIcons;
  world?: string;
}

function Line({ runs }: { runs: MotdRun[] }) {
  return (
    <div className="font-pixel text-[7px] leading-3 [overflow-wrap:anywhere] whitespace-pre-wrap min-h-3 sm:h-4 sm:overflow-hidden sm:whitespace-pre sm:text-[10px] sm:leading-4">
      {runs.length === 0 ? (
        <>&nbsp;</>
      ) : (
        runs.map((r, i) => (
          <MotdSpan key={i} run={r} />
        ))
      )}
    </div>
  );
}

function Entry({ state, preview, values, max, edit }: { state: LookState; preview: LookPreview; values: Record<string, string>; max: number; edit?: Edit }) {
  // an own asleep / waking picture shows even when there is no base icon
  const icon = preview.base === "custom" || preview.base === "default" || preview.base === "world" || (state !== "online" && preview[`own_${state}`]);
  const staged = edit?.staged[state];
  const lines = preview[state];
  return (
    <div>
      <Hint short={when[state]} className="mb-1 inline-block text-xs text-muted">
        {state}
      </Hint>
      {/* colours of the game's list */}
      <div className="flex items-center gap-3 bg-[#111] p-2 text-[#fff]">
        <DropZone onFiles={(fs) => edit && fs[0] && edit.drop(state, fs[0])} label="Drop the image to use it as the icon" className="group relative min-h-0 shrink-0 max-sm:flex max-sm:flex-col max-sm:items-center">
          {icon || staged ? (
            <img src={staged ? staged.url : iconUrl(state, values, preview.version, edit?.world)} alt={`Icon while ${state}`} width={64} height={64} className="size-16 [image-rendering:pixelated] sm:size-20" />
          ) : (
            <span className="flex size-16 items-center justify-center bg-[#222] text-center text-xs text-[#aaa] sm:size-20">no icon</span>
          )}
          {edit && <Pen label={`Edit the icon while ${when[state].toLowerCase()}`} onClick={() => edit.icon(state)} className="max-sm:static max-sm:mt-1" />}
        </DropZone>
        <div className="group relative flex min-w-0 flex-1 flex-col sm:pr-10">
          <div className="flex justify-between gap-2 text-sm">
            <span>Minecraft Server</span>
            <span className="tabular-nums text-[#aaa]">0/{max}</span>
          </div>
          {Array.from({ length: LINES }, (_, i) => (
            <Line key={i} runs={lines[i] ?? []} />
          ))}
          {edit && <Pen label={`Edit the MOTD while ${when[state].toLowerCase()}`} onClick={() => edit.motd(state)} className="max-sm:static max-sm:mt-1 max-sm:self-end" />}
        </div>
      </div>
    </div>
  );
}

// the server list as the game shows it, once per state; follows the edits before they are saved
export function ListPreview({ preview, values, max = 10, title = "Preview", className, edit }: { preview: LookPreview | null; values: Record<string, string>; max?: number; title?: string; className?: string; edit?: Edit }) {
  return (
    <Card title={title} className={className}>
      {preview ? (
        <div className="flex flex-col gap-3">
          {lookStates.map((s) => (
            <Entry key={s} state={s} preview={preview} values={values} max={max} edit={edit} />
          ))}
        </div>
      ) : (
        <p className="text-sm text-muted">Loading...</p>
      )}
    </Card>
  );
}
