import { Drawer } from "@base-ui/react/drawer";
import { Menu, PanelLeftClose, PanelLeftOpen } from "lucide-react";
import { useState, type ReactNode } from "react";

import { HeadStatus } from "@/components/HeadStatus";
import { InviteButton } from "@/components/invite/InviteButton";
import { NoWorldNotice } from "@/components/worlds/NoWorldNotice";
import { useNoWorld } from "@/components/worlds/useNoWorld";
import { Palette } from "@/components/palette/Palette";
import { Button } from "@/components/ui/button";
import { WorldStrip } from "@/components/world/WorldStrip";
import { nav } from "./nav";
import { NavList } from "./NavList";

const Logo = () => <span className="heading-pixel text-sm text-grass-hi">McWOD</span>;

export function AppShell({ page, inviting, onInvite, children }: { page: string; inviting: boolean; onInvite: (open: boolean) => void; children: ReactNode }) {
  const [collapsed, setCollapsed] = useState(false);
  const [open, setOpen] = useState(false);
  // a hash change (back, palette, link) leaves the menu open otherwise
  const [shownPage, setShownPage] = useState(page);
  if (shownPage !== page) {
    setShownPage(page);
    setOpen(false);
  }
  const item = nav.find((n) => n.id === page);
  const noWorld = useNoWorld();
  // the Worlds page has its own empty list; the pages of one world have nothing to show without it
  const needsWorld = item?.id === "dashboard" || (item?.scope === "world" && item.id !== "world");

  return (
    <div className="flex h-full">
      <aside className={"hidden shrink-0 flex-col overflow-y-auto border-r-[3px] border-edge bg-panel p-3 pt-[max(0.75rem,var(--safe-t))] pb-[max(0.75rem,var(--safe-b))] pl-[calc(0.75rem+var(--safe-l))] md:flex " + (collapsed ? "w-[calc(5rem+var(--safe-l))]" : "w-[calc(15rem+var(--safe-l))]")}>
        <div className="mb-6 flex h-10 items-center justify-between px-1">
          {!collapsed && <Logo />}
          <Button kind="ghost" className="size-10 px-0" aria-label="Toggle sidebar" onClick={() => setCollapsed(!collapsed)}>
            {collapsed ? <PanelLeftOpen className="size-5" /> : <PanelLeftClose className="size-5" />}
          </Button>
        </div>
        <NavList page={page} compact={collapsed} onPick={() => {}} />
      </aside>

      <Drawer.Root open={open} onOpenChange={setOpen} swipeDirection="left">
        <Drawer.SwipeArea className="fixed inset-y-0 left-0 z-30 w-[calc(1rem+var(--safe-l))] md:hidden" />
        <Drawer.Portal>
          <Drawer.Backdrop className="fixed inset-0 z-40 bg-scrim opacity-[calc(1-var(--drawer-swipe-progress))] transition-opacity duration-300 data-ending-style:opacity-0 data-starting-style:opacity-0 data-swiping:duration-0" />
          <Drawer.Viewport className="fixed inset-0 z-40 flex items-stretch justify-start">
            <Drawer.Popup className="h-full w-[calc(100vw-3rem)] max-w-md translate-x-(--drawer-swipe-movement-x) overflow-y-auto border-r-[3px] border-edge bg-panel p-3 pt-[max(0.75rem,var(--safe-t))] pb-[max(0.75rem,var(--safe-b))] pl-[max(0.75rem,var(--safe-l))] outline-none transition-transform duration-300 data-ending-style:-translate-x-full data-starting-style:-translate-x-full data-swiping:duration-0">
              <Drawer.Content>
                <Drawer.Title className="mb-6 flex h-10 items-center px-1">
                  <Logo />
                </Drawer.Title>
                <NavList page={page} onPick={() => setOpen(false)} />
              </Drawer.Content>
            </Drawer.Popup>
          </Drawer.Viewport>
        </Drawer.Portal>
      </Drawer.Root>

      <div className="flex min-w-0 flex-1 flex-col">
        {/* status in the middle whatever the sides weigh; on the phone it takes the second line */}
        <header className="grid shrink-0 max-sm:grid-cols-[1fr_0_auto] grid-cols-[1fr_auto_1fr] items-center gap-x-2 border-b-[3px] border-edge bg-panel pad-x [--pad:1rem] pt-[calc(var(--safe-t)+0.5rem)] pb-2 [[data-short]_&]:hidden sm:min-h-16 sm:gap-x-3 sm:pt-(--safe-t) sm:pb-0">
          <div className="flex min-w-0 items-center gap-x-2 sm:gap-x-3">
            <Button kind="ghost" className="size-10 px-0 md:hidden" aria-label="Open menu" onClick={() => setOpen(true)}>
              <Menu className="size-6" />
            </Button>
            <h1 className="heading-pixel min-w-0 truncate text-[0.6rem] sm:text-[0.7rem] sm:max-lg:text-[0.6rem] lg:text-sm">{item?.label}</h1>
          </div>
          <HeadStatus className="order-last col-span-3 h-9 justify-center border-t border-line sm:order-none sm:col-span-1 sm:border-0" />
          <div className="col-start-3 row-start-1 flex items-center justify-end gap-x-2 sm:gap-x-3">
            <Palette />
            <InviteButton open={inviting} onOpen={onInvite} />
          </div>
        </header>
        {/* the World page lists all worlds, it edits none */}
        {item?.scope === "world" && item.id !== "world" && <WorldStrip />}
        {/* relative: absolute things (sr-only labels) would hang on the document and make it scroll */}
        <main key={page} className="pad-x relative flex-1 overflow-y-auto py-4 pb-[max(1rem,var(--safe-b))] sm:py-6 sm:pb-[max(1.5rem,var(--safe-b))]">
          {noWorld && needsWorld && <NoWorldNotice />}
          {noWorld && item?.scope === "world" && item.id !== "world" ? null : children}
        </main>
      </div>
    </div>
  );
}
