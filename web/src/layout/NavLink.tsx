import { Hint } from "@/components/ui/hint";
import { cn } from "@/lib/cn";
import type { NavItem } from "./nav";

// one menu entry; compact = icon only, the name in a hint
export function NavLink({ item, active, compact, onPick }: { item: NavItem; active: boolean; compact?: boolean; onPick: () => void }) {
  const { id, label, icon: Icon } = item;
  const link = (
    <a
      href={"#/" + id}
      onClick={onPick}
      aria-label={compact ? label : undefined}
      aria-current={active ? "page" : undefined}
      className={cn(
        "flex h-11 items-center gap-3 border-[3px] border-transparent px-3 text-sm font-bold text-muted hover:bg-line hover:text-ink",
        active && "edge bg-raised text-grass-hi",
        compact && "justify-center px-0",
      )}
    >
      <Icon className="size-5 shrink-0" />
      {!compact && label}
    </a>
  );
  return compact ? <Hint short={label} className="block">{link}</Hint> : link;
}
