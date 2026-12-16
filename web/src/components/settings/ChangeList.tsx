import { MotdSpan } from "@/components/look/MotdSpan";
import { splitChange } from "@/lib/changes";
import { parseMotd } from "@/lib/motdText";

function Value({ text }: { text: string }) {
  if (!/§|\\n/.test(text)) return <>{text}</>;
  return (
    <>
      {parseMotd(text).map((line, i) => (
        <span key={i} className="block whitespace-pre-wrap">
          {line.map((r, j) => (
            <MotdSpan key={j} run={r} />
          ))}
        </span>
      ))}
    </>
  );
}

// what a save changes: the setting, below it old -> new; scrolls when it gets long
export function ChangeList({ changes }: { changes: string[] }) {
  return (
    <ul className="mb-4 max-h-[min(20rem,calc(var(--app-h)*0.4))] divide-y divide-line overflow-y-auto border border-line bg-ground px-3 text-sm">
      {changes.map((c, i) => {
        const { label, from, to, note } = splitChange(c);
        return (
          <li key={i} className="py-2 [overflow-wrap:anywhere]">
            <p className={to === undefined ? undefined : "text-xs text-muted"}>{label}</p>
            {to !== undefined && (
              <p>
                <span className="text-muted">{from ? <Value text={from} /> : "empty"}</span>
                <span className="text-muted" aria-label="to"> → </span>
                <span className="font-bold">{to ? <Value text={to} /> : "empty"}</span>
              </p>
            )}
            {note && <p className="text-xs whitespace-pre-line text-muted">{note}</p>}
          </li>
        );
      })}
    </ul>
  );
}
