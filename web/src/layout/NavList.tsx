import { WorldIcon } from "@/components/world/WorldIcon";
import { WorldSelect } from "@/components/world/WorldSelect";
import { cn } from "@/lib/cn";
import { useWorldState } from "@/lib/worldSettings";
import { shownName } from "@/lib/worldName";
import { nav, type NavItem } from "./nav";
import { NavLink } from "./NavLink";

const title = "heading-pixel px-2 text-[0.6rem] text-muted";

// the menu in two parts: a sunken frame with everything that belongs to one world, below it what counts for the whole server; compact = icons only (collapsed desktop sidebar)
export function NavList({ page, compact, onPick }: { page: string; compact?: boolean; onPick: () => void }) {
  const { world } = useWorldState();
  const onWorldPage = nav.find((n) => n.id === page)?.scope === "world";
  const links = (scope: NavItem["scope"]) => nav.filter((n) => n.scope === scope).map((n) => <NavLink key={n.id} item={n} active={page === n.id} compact={compact} onPick={onPick} />);
  return (
    <nav className="flex flex-col gap-4">
      {links(undefined)}
      <section aria-label="World Settings" className={cn("edge edge-pressed flex flex-col gap-1 bg-ground", compact ? "p-0.5" : "p-2")}>
        {!compact && <h2 className={cn(title, "py-1")}>World Settings</h2>}
        {/* on another page the menu stays open: the world is picked, now its page */}
        <WorldSelect asks={onWorldPage} onPick={onWorldPage ? onPick : undefined} className={cn("mb-1", compact && "min-h-11 justify-center px-0 [&>svg:last-child]:hidden")}>
          <WorldIcon name={world.name} item={world.item} />
          {!compact && <span className="truncate">{shownName(world.name)}</span>}
        </WorldSelect>
        {links("world")}
      </section>
      <section aria-label="Whole server" className="flex flex-col gap-1">
        {compact ? <hr className="border-t-[3px] border-line" /> : <h2 className={cn(title, "pb-1")}>Whole server</h2>}
        {links("server")}
      </section>
    </nav>
  );
}
