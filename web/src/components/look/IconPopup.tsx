import { Radio } from "@base-ui/react/radio";
import { RadioGroup } from "@base-ui/react/radio-group";
import { ImageUp, Trash2 } from "lucide-react";
import { useRef, useState } from "react";

import { Notice } from "@/components/worlds/Notice";
import { Button } from "@/components/ui/button";
import { InfoIcon } from "@/components/ui/info";
import { DropZone } from "@/components/ui/drop-zone";
import { Modal } from "@/components/ui/modal";
import { cn } from "@/lib/cn";
import { iconUrl, type LookPreview, type LookState, type StagedIcons } from "@/lib/look";
import type { Say } from "@/lib/worlds";
import { CropDialog } from "./CropDialog";

const MAX_FILE_MB = 10;
const sources = [
  { value: "default", label: "Standard icon" },
  { value: "world", label: "World icon" },
  { value: "custom", label: "Custom icon" },
];

interface IconPopupProps {
  state: LookState | null;
  values: Record<string, string>;
  preview: LookPreview | null;
  world?: string;
  staged: StagedIcons;
  onSource: (v: string) => void;
  onPut: (state: LookState, png: Blob | null) => void;
  onClose: () => void;
}

function Thumb({ src, alt }: { src: string; alt: string }) {
  const [failed, setFailed] = useState<string | null>(null);
  return failed === src ? (
    <span className="flex size-12 shrink-0 items-center justify-center bg-ground text-center text-[10px] text-muted">none</span>
  ) : (
    <img src={src} alt={alt} width={64} height={64} onError={() => setFailed(src)} className="size-12 shrink-0 bg-ground [image-rendering:pixelated]" />
  );
}

// icon of one state: Standard, World or Custom with a small preview each; upload, crop and delete only under Custom; nothing is written until Save
export function IconPopup({ state, values, preview, world, staged, onSource, onPut, onClose }: IconPopupProps) {
  const input = useRef<HTMLInputElement>(null);
  const [picked, setPicked] = useState<File | null>(null);
  const [say, setSay] = useState<Say | null>(null);
  const [wantOwn, setOwn] = useState(false);
  // icon-source counts for every state: only the online icon may switch it to custom, the others keep a picture of their own
  const online = state === "online";
  const shared = values["icon-source"] ?? "default";
  const own = state ? staged[state] : undefined;
  // staged wins (null = deleted), else what is saved
  const hasOwn = !!state && (own !== undefined ? !!own : !!(state === "asleep" ? preview?.own_asleep : state === "waking" && preview?.own_waking));
  const source = online ? shared : hasOwn ? "custom" : shared === "custom" ? "" : shared;
  const choose = (v: string) => {
    setOwn(v === "custom");
    if (online) return onSource(v);
    if (v === "custom" || !state) return;
    onSource(v);
    onPut(state, null);
  };

  const pick = (f: File | undefined) => {
    if (input.current) input.current.value = "";
    if (!f) return;
    if (f.size > MAX_FILE_MB * 1024 * 1024) return setSay({ ok: false, text: `That file is over ${MAX_FILE_MB} MB.` });
    setSay(null);
    setPicked(f);
  };

  return (
    <Modal open={!!state} title={`Icon while ${state === "waking" ? "starting" : (state ?? "")}`} onClose={onClose} className="w-[min(30rem,calc(100vw-2rem))]" actions={<Button kind="main" onClick={onClose}>Done</Button>}>
      {state && (
        <DropZone onFiles={(fs) => (online ? onSource("custom") : setOwn(true), pick(fs[0]))} label="Drop the image to use it as the icon" className="flex flex-col gap-3">
          <div className="flex items-center text-sm font-bold">
            Where the icon comes from
            <InfoIcon about="icon source" text="This choice counts for every state. Asleep and starting can have a picture of their own under Custom; without one they show this icon with the badge." />
          </div>
          <RadioGroup value={source} onValueChange={(v) => choose(String(v))} aria-label="Icon source" className="flex flex-col gap-2">
            {sources.map((o) => (
              <Radio.Root key={o.value} value={o.value} className={cn("edge flex min-h-16 cursor-pointer items-center gap-3 bg-raised p-2 text-left text-sm font-bold hover:bg-line data-checked:bg-(--on) data-checked:text-on-solid")}>
                <Thumb src={o.value === "custom" && own ? own.url : iconUrl(state, values, preview?.version ?? "0", world, o.value === "custom" && hasOwn ? undefined : o.value)} alt={o.label} />
                {online || o.value === "default" || o.value === "world" ? o.label + (online ? "" : " (all states)") : "Own picture for this state"}
              </Radio.Root>
            ))}
          </RadioGroup>
          {(source === "custom" || (!online && wantOwn)) && (
            <div className="flex flex-wrap gap-2">
              <Button onClick={() => input.current?.click()}>
                <ImageUp className="size-4" /> Upload
              </Button>
              <Button onClick={() => onPut(state, null)}>
                <Trash2 className="size-4" /> Delete
              </Button>
            </div>
          )}
          <input ref={input} type="file" accept="image/*" hidden onChange={(e) => pick(e.target.files?.[0])} />
          <Notice say={say} />
          <CropDialog file={picked} onClose={() => setPicked(null)} onSave={async (png) => (onPut(state, png), null)} />
        </DropZone>
      )}
    </Modal>
  );
}
