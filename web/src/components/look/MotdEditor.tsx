import { Bold, Italic, Strikethrough, Underline } from "lucide-react";
import { lazy, Suspense, useRef, useState } from "react";

import { MotdSpan } from "@/components/look/MotdSpan";
import { Button } from "@/components/ui/button";
import { Dropdown } from "@/components/ui/dropdown";
import { InfoIcon } from "@/components/ui/info";
import { Modal } from "@/components/ui/modal";
import { richBlocker } from "@/lib/motdDoc";
import { fillVariables, motdColors, parseMotd, wrapSelection } from "@/lib/motdText";
import { useLoaded } from "@/lib/worlds";

interface Variable {
  name: string;
  about: string;
  value: string;
}

const MotdRich = lazy(() => import("./MotdRich"));

const formats = [
  { code: "l", label: "Bold", icon: Bold },
  { code: "o", label: "Italic", icon: Italic },
  { code: "n", label: "Underline", icon: Underline },
  { code: "m", label: "Strikethrough", icon: Strikethrough },
];

// popup to edit one MOTD: select text, tap a colour or format (codes go around it), the preview shows the result; hex colours and the rest of the code stay as typed
export function MotdEditor({ open, title, value, onClose, onApply }: { open: boolean; title: string; value: string; onClose: () => void; onApply: (v: string) => void }) {
  const [text, setText] = useState(value);
  const [rich, setRich] = useState(!richBlocker(value));
  const [chip, setChip] = useState<{ name: string; n: number } | null>(null);
  const blocker = richBlocker(text);
  const area = useRef<HTMLTextAreaElement>(null);

  const vars = useLoaded<{ variables: Variable[] }>("/look/variables").data?.variables ?? [];

  const apply = (code: string) => {
    const el = area.current!;
    const r = wrapSelection(text, el.selectionStart, el.selectionEnd, code);
    setText(r.text);
    requestAnimationFrame(() => (el.focus(), el.setSelectionRange(r.cursor, r.cursor)));
  };
  const insert = (name: string) => {
    if (rich) return setChip({ name, n: (chip?.n ?? 0) + 1 });
    const el = area.current!;
    const t = text.slice(0, el.selectionStart) + "{" + name + "}" + text.slice(el.selectionEnd);
    const c = el.selectionStart + name.length + 2;
    setText(t);
    requestAnimationFrame(() => (el.focus(), el.setSelectionRange(c, c)));
  };
  const values = Object.fromEntries(vars.map((v) => [v.name, v.value]));

  return (
    <Modal
      open={open}
      title={title}
      onClose={onClose}
      className="w-[min(36rem,calc(100vw-2rem))]"
      actions={
        <>
          <Button onClick={onClose}>Cancel</Button>
          <Button kind="main" onClick={() => (onApply(text), onClose())}>Apply</Button>
        </>
      }
    >
      <div className="flex flex-col gap-3">
        <div className="flex items-center text-sm font-bold">
          Select text, then pick a style
          <InfoIcon about="MOTD" text="Player names and the world seed can be put in with variables. Everyone who sees the server list can read them." />
        </div>
        <div role="group" aria-label="View" className="flex gap-2">
          <Button kind={rich ? "main" : "normal"} disabled={!rich && !!blocker} onClick={() => setRich(true)}>Rich</Button>
          <Button kind={rich ? "normal" : "main"} onClick={() => setRich(false)}>Raw</Button>
        </div>
        {!rich && blocker && <p className="text-sm text-muted">{blocker}</p>}
        {rich ? (
          <Suspense fallback={<p className="min-h-20 text-sm text-muted">Loading...</p>}>
            <MotdRich value={text} insert={chip} onChange={setText} />
          </Suspense>
        ) : (
          <>
        <div className="flex flex-wrap gap-1">
          {motdColors.map((c, i) => (
            <button key={c} type="button" aria-label={`Colour ${c}`} onClick={() => apply("0123456789abcdef"[i])} style={{ background: c }} className="edge size-9" />
          ))}
          {formats.map((f) => (
            <button key={f.code} type="button" aria-label={f.label} onClick={() => apply(f.code)} className="edge flex size-9 items-center justify-center bg-raised hover:bg-line">
              <f.icon className="size-4" />
            </button>
          ))}
          <button type="button" onClick={() => apply("r")} className="edge h-9 bg-raised px-2 text-sm font-bold hover:bg-line">Reset</button>
        </div>
        <textarea ref={area} aria-label="MOTD with colour codes" rows={3} value={text} onChange={(e) => setText(e.target.value)} className="edge w-full bg-ground p-3 font-mono text-base text-ink focus-visible:outline-sky" />
          </>
        )}
        <Dropdown label="Insert variable" items={vars.map((v) => ({ value: v.name, label: `{${v.name}}  ${v.about}` }))} value="" onChange={insert}>
          <span className="truncate px-1">Insert variable</span>
        </Dropdown>
        {/* the rich view is its own preview */}
        {!rich && (
        <div className="bg-[#111] p-2 font-mono text-sm leading-5 text-[#fff]" aria-label="Preview">
          {parseMotd(fillVariables(text, values)).map((line, i) => (
            <div key={i} className="min-h-5 whitespace-pre-wrap break-words">
              {line.map((r, j) => (
                <MotdSpan key={j} run={r} />
              ))}
            </div>
          ))}
        </div>
        )}
      </div>
    </Modal>
  );
}
