import { Fragment, type ReactNode } from "react";

interface Item {
  id: string;
  kind: string;
  under?: string;
}

// settings one below the other with a line between; what depends on one follows it closer and without a line
export function SettingList<T extends Item>({ items, row }: { items: T[]; row: (item: T) => ReactNode }) {
  const below = (id: string): T[] => items.filter((b) => b.under === id).flatMap((b) => [b, ...below(b.id)]);
  return items
    .filter((i) => !items.some((p) => p.id === i.under))
    .map((i) => {
      const rest = below(i.id);
      return (
        <div key={i.id} className="not-last:border-b not-last:border-line">
          {row(i)}
          {rest.length > 0 && (
            <div className={i.kind === "switch" || i.kind === "check" ? "-mt-4" : "-mt-1"}>
              {rest.map((b) => (
                <Fragment key={b.id}>{row(b)}</Fragment>
              ))}
            </div>
          )}
        </div>
      );
    });
}
