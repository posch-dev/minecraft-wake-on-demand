import { UserPlus } from "lucide-react";
import { useRef } from "react";

import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";
import { InviteContent } from "./InviteContent";

// one tap away on every page, opens over it and leaves it as it is; the phone shows the icon only
export function InviteButton({ open, onOpen }: { open: boolean; onOpen: (open: boolean) => void }) {
  const button = useRef<HTMLButtonElement>(null);
  return (
    <>
      <Button ref={button} className="min-w-11 shrink-0 px-0 lg:px-4" aria-label="Invite" aria-haspopup="dialog" aria-expanded={open} onClick={() => onOpen(true)}>
        <UserPlus className="size-5 shrink-0" />
        <span className="hidden lg:inline">Invite</span>
      </Button>
      <Modal open={open} title="Invite" onClose={() => onOpen(false)} finalFocus={button} className="h-[min(49rem,calc(var(--app-h)-2rem-var(--safe-t)-var(--safe-b)))] w-[min(60rem,calc(100vw-1rem-var(--safe-l)-var(--safe-r)))]">
        <InviteContent />
      </Modal>
    </>
  );
}
