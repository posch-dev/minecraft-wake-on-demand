import { Download } from "lucide-react";
import { useRef, useState } from "react";

import { ApiError, api } from "@/lib/api";

import { Button } from "./button";
import { Hint } from "./hint";
import { Modal } from "./modal";
import { SwitchField } from "./switch-field";

interface DownloadChoice {
  label: string;
  detail: string;
  method: "GET" | "POST";
  path: (settings: boolean) => string;
  body?: (settings: boolean) => unknown;
}

function save(blob: Blob, name: string) {
  const a = Object.assign(document.createElement("a"), { href: URL.createObjectURL(blob), download: name });
  a.click();
  URL.revokeObjectURL(a.href);
}

// icon button that opens a small download window: pick what (only if there is a choice), the "with settings" switch (on), one Download button; an error stays in the window
export function DownloadMenu({ choices, className }: { choices: DownloadChoice[]; className?: string }) {
  const [open, setOpen] = useState(false);
  const [picked, setPicked] = useState(0);
  const [settings, setSettings] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const go = useRef<HTMLButtonElement>(null);
  const c = choices[Math.min(picked, choices.length - 1)];

  async function run() {
    setBusy(true);
    setError(undefined);
    try {
      const file = await api.file(c.method, c.path(settings), c.body?.(settings));
      save(file.blob, file.name);
      setOpen(false);
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "McWOD not reachable");
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <Hint short="Download as a text file" className={className} wraps="button">
        <Button kind="ghost" aria-label="Download" className="size-11 px-0" onClick={() => setOpen(true)}>
          <Download className="size-5" />
        </Button>
      </Hint>
      <Modal
        open={open}
        title="Download"
        onClose={() => setOpen(false)}
        initialFocus={go}
        actions={
          <>
            <Button ref={go} kind="main" disabled={busy} onClick={() => void run()}>
              <Download className="size-4" /> Download .txt
            </Button>
            <Button onClick={() => setOpen(false)}>Close</Button>
          </>
        }
      >
        <div className="flex flex-col gap-3">
          {choices.length > 1 ? (
            <div role="radiogroup" aria-label="What to download" className="flex flex-col gap-2">
              {choices.map((o, i) => (
                <Button key={o.label} role="radio" aria-checked={i === picked} kind={i === picked ? "main" : "normal"} className="h-auto min-h-11 flex-col items-start gap-0 py-2 text-left" onClick={() => setPicked(i)}>
                  <span>{o.label}</span>
                  <span className="text-xs font-normal opacity-80">{o.detail}</span>
                </Button>
              ))}
            </div>
          ) : (
            <p className="text-sm">{c.detail}</p>
          )}
          <SwitchField label="Include McWOD settings" info="Adds the current settings at the top of the file. Passwords, tokens and webhook links are hidden." checked={settings} onChange={setSettings} />
          {error && (
            <p role="alert" className="text-sm font-bold text-blood">
              {error}
            </p>
          )}
        </div>
      </Modal>
    </>
  );
}
