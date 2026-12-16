import { X } from "lucide-react";
import { useState } from "react";

import { PlayerDot } from "@/components/players/PlayerDot";
import { useDashboard } from "@/lib/live";
import { usePlayers, validName } from "@/lib/players";

const same = (a: string) => (b: string) => a.toLowerCase() === b.toLowerCase();

// player names as chips with their X, type and Enter, comma or space adds; pasting a list works, Backspace in the empty field takes the last one off
export function NameChips({ id, label, names, placeholder, onChange }: { id?: string; label: string; names: string[]; placeholder?: string; onChange: (names: string[]) => void }) {
  const [typed, setTyped] = useState("");
  const [bad, setBad] = useState(false);
  const online = useDashboard().view?.players;
  const roster = usePlayers().view?.players;

  // takes over what is a name, the rest stays in the field
  const add = (text: string) => {
    const parts = text.split(/[,\s]+/).filter(Boolean);
    const wrong = parts.filter((p) => !validName(p));
    const next = [...names];
    for (const p of parts) if (validName(p) && !next.some(same(p))) next.push(p);
    if (next.length > names.length) onChange(next);
    setTyped(wrong.join(" "));
    setBad(wrong.length > 0);
  };

  return (
    <div>
      <div className="edge flex min-h-12 flex-wrap items-center gap-1.5 bg-ground p-1 focus-within:outline-3 focus-within:outline-offset-2 focus-within:outline-sky">
        {names.map((n) => {
          const on = online?.find((p) => same(n)(p.name));
          const uuid = on?.uuid ?? roster?.find((p) => same(n)(p.name))?.uuid;
          return (
            <span key={n} className="flex h-9 max-w-full items-center border-2 border-line bg-panel pl-1.5 text-sm font-bold text-(--value)">
              <PlayerDot uuid={uuid} color={on?.color} offline={!on} className="mr-2 size-5" />
              <span className="truncate">{n}</span>
              <button type="button" aria-label={"Remove " + n} onClick={() => onChange(names.filter((x) => x !== n))} className="flex size-9 shrink-0 cursor-pointer items-center justify-center text-muted hover:text-ink">
                <X className="size-4" />
              </button>
            </span>
          );
        })}
        <input
          id={id}
          aria-label={label}
          aria-invalid={bad}
          value={typed}
          placeholder={names.length === 0 ? placeholder : "Add a name"}
          autoComplete="off"
          spellCheck={false}
          onChange={(e) => (/[,\s]/.test(e.target.value) ? add(e.target.value) : (setTyped(e.target.value), setBad(false)))}
          onBlur={() => add(typed)}
          onKeyDown={(e) => {
            if (e.key === "Enter") {
              e.preventDefault();
              add(typed);
            } else if (e.key === "Backspace" && typed === "" && names.length > 0) onChange(names.slice(0, -1));
          }}
          className="h-9 min-w-32 flex-1 bg-transparent px-2 font-mono text-base text-ink outline-none placeholder:text-muted"
        />
      </div>
      {bad && (
        <p role="alert" className="mt-1 text-xs font-bold text-blood">
          1-16 letters, digits or _
        </p>
      )}
    </div>
  );
}
