import { splitHits } from "@/lib/logView";

export function Hits({ text, search }: { text: string; search: string }) {
  return splitHits(text, search).map((p, i) =>
    p.hit ? (
      <mark key={i} className="bg-amber/40 text-ink">
        {p.text}
      </mark>
    ) : (
      p.text
    ),
  );
}
