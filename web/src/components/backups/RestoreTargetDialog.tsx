import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";
import { shownName } from "@/lib/worldName";

export function RestoreTargetDialog({ worlds, open, onPick, onClose }: { worlds: string[]; open: boolean; onPick: (world: string) => void; onClose: () => void }) {
  return (
    <Modal open={open} title="Restore into which world" onClose={onClose} actions={<Button onClick={onClose}>Cancel</Button>}>
      <div className="flex flex-col gap-2">
        {worlds.map((w) => (
          <Button key={w} className="justify-start" onClick={() => onPick(w)}>
            {shownName(w)}
          </Button>
        ))}
      </div>
    </Modal>
  );
}
