const SLOTS = 12;

// small bar history, newest at the right, scaled to the biggest value; decoration, the number next to it says it
export function Spark({ values, className }: { values: number[]; className?: string }) {
  const shown = values.slice(-SLOTS);
  const max = Math.max(...shown, 0);
  return (
    <svg viewBox={`0 0 ${SLOTS * 4} 20`} aria-hidden className={className ?? "h-7 w-24 text-grass-hi"}>
      {shown.map((v, i) => {
        const h = max > 0 ? Math.max((v / max) * 20, 1) : 1;
        return <rect key={i} x={(SLOTS - shown.length + i) * 4} y={20 - h} width="3" height={h} fill="currentColor" />;
      })}
    </svg>
  );
}
