import { useState } from "react";

import { Button } from "@/components/ui/button";
import { DialogActions } from "@/components/ui/dialog-actions";
import { Modal } from "@/components/ui/modal";
import { TextField } from "@/components/ui/text-field";
import { api } from "@/lib/api";
import { folderName, shownName, validName } from "@/lib/worldName";
import { errorText, type World } from "@/lib/worlds";

// a new name for a world, its folder on the server gets it too
export function RenameWorldDialog({ world, worlds, onClose, onDone }: { world: World; worlds: World[]; onClose: () => void; onDone: (name: string) => void }) {
  const [typed, setTyped] = useState(shownName(world.name));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const name = folderName(typed.trim());
  const taken = name !== world.name && worlds.some((w) => w.name === name);
  const problem = taken ? "This name is taken." : typed.trim() && !validName(name) ? "Only letters, digits, spaces, - and _, 32 at most." : undefined;
  const ready = validName(name) && !taken && name !== world.name && !busy;
  const rename = async () => {
    setBusy(true);
    setError(undefined);
    try {
      await api.post("/worlds/rename", { name: world.name, to: name });
      onDone(name);
    } catch (e) {
      setError(errorText(e));
      setBusy(false);
    }
  };
  return (
    <Modal
      open
      title="Rename world"
      onClose={onClose}
      actions={
        <DialogActions onCancel={onClose}>
          <Button kind="main" disabled={!ready} onClick={() => void rename()}>
            Rename
          </Button>
        </DialogActions>
      }
    >
      <form onSubmit={(e) => (e.preventDefault(), ready && void rename())} className="mb-4">
        <TextField label="Name" value={typed} onChange={(e) => setTyped(e.target.value)} error={problem ?? error} hint="Older backups keep the old name. Restored, they come back as a world with that name." autoComplete="off" spellCheck={false} />
      </form>
    </Modal>
  );
}
