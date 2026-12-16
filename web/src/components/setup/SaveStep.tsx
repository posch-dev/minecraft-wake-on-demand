import { Check, Info, Loader2, TriangleAlert, X } from "lucide-react";

import { TextField } from "@/components/ui/text-field";
import type { CheckLine } from "@/lib/setup";
import type { Setup } from "@/lib/useSetup";

const mark: Record<string, { icon: typeof Check; color: string }> = {
  ok: { icon: Check, color: "text-grass-hi" },
  fail: { icon: X, color: "text-blood" },
  warn: { icon: TriangleAlert, color: "text-amber" },
  info: { icon: Info, color: "text-muted" },
};

function Line({ line }: { line: CheckLine }) {
  const level = line.level.toLowerCase();
  if (level === "section") return <li className="heading-pixel mt-3 text-[0.65rem] text-muted first:mt-0">{line.text}</li>;
  if (level === "hint") return <li className="pl-6 text-sm text-muted [overflow-wrap:anywhere]">{line.text}</li>;
  const { icon: Icon, color } = mark[level];
  return (
    <li className="flex items-start gap-2 text-sm">
      <Icon className={`mt-0.5 size-4 shrink-0 ${color}`} aria-label={level} /> <span className="min-w-0 [overflow-wrap:anywhere]">{line.text}</span>
    </li>
  );
}

// what gets saved + the check of it; a failed check is a hint, only a broken config blocks Save
export function SaveStep({ s }: { s: Setup }) {
  const r = s.report;
  if (!r)
    return (
      <p role="status" className="flex items-center gap-2 text-sm text-amber">
        <Loader2 className="size-4 animate-spin motion-reduce:animate-none" /> Checking...
      </p>
    );
  const fails = r.lines.filter((l) => l.level === "Fail").length;
  return (
    <>
      <pre className="edge overflow-x-auto bg-ground p-3 font-mono text-sm">{r.summary.join("\n")}</pre>
      {r.problem && (
        <p role="alert" className="text-sm font-bold text-blood">
          {r.problem}
        </p>
      )}
      {r.lines.length > 0 && (
        <>
          <ul className="flex flex-col gap-1">
            {r.lines.map((l, i) => (
              <Line key={i} line={l} />
            ))}
          </ul>
          <p className={`text-sm font-bold ${fails ? "text-amber" : "text-grass-hi"}`}>{fails ? `${fails} problem(s) found. You can save anyway and fix them later with mcwod check.` : "No problems found."}</p>
        </>
      )}
      {s.restored && (
        <>
          <p className="text-sm text-amber">Passwords are not kept when the page reloads. Enter the web password again.</p>
          <TextField label="Web password" type="password" autoComplete="new-password" value={s.password} onChange={(e) => s.setPassword(e.target.value)} error={s.passwordError} />
          <TextField label="Repeat password" type="password" autoComplete="new-password" value={s.repeat} onChange={(e) => s.setRepeat(e.target.value)} error={s.repeatError} />
        </>
      )}
      {s.saving && !s.saveError && (
        <p role="status" className="flex items-center gap-2 text-sm text-amber">
          <Loader2 className="size-4 animate-spin motion-reduce:animate-none" /> Saved. Starting McWOD, opening the dashboard...
        </p>
      )}
      {s.saveError && (
        <p role="alert" className="text-sm font-bold text-blood">
          {s.saveError}
        </p>
      )}
    </>
  );
}
