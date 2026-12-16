import { useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { DialogActions } from "@/components/ui/dialog-actions";
import { Modal } from "@/components/ui/modal";
import { Subject } from "@/components/ui/subject";
import { api } from "@/lib/api";
import { errorText, useLoaded, type World } from "@/lib/worlds";
import { folderName, shownName } from "@/lib/worldName";

// delete asks for the world's name, with the last backup time; gone for good, McWOD makes no backup of it
export function DeleteWorldDialog({ world, onClose, onDone }: { world: World | null; onClose: () => void; onDone: (name: string) => void }) {
  return world && <Ask key={world.name} name={world.name} onClose={onClose} onDone={onDone} />;
}

// mounted per world, so the typed name and the note start fresh
function Ask({ name, onClose, onDone }: { name: string; onClose: () => void; onDone: (name: string) => void }) {
  const [typed, setTyped] = useState("");
  const [error, setError] = useState<string>();
  const no = useRef<HTMLButtonElement>(null);
  const note = useLoaded<{ note: string }>("/worlds/backup-note").data?.note ?? "";
  const remove = async () => {
    try {
      await api.post("/worlds/delete", { name });
      onDone(name);
    } catch (e) {
      setError(errorText(e));
    }
  };
  return (
    <Modal
      open
      title="Delete world?"
      onClose={onClose}
      initialFocus={no}
      actions={
        <DialogActions onCancel={onClose} cancelRef={no}>
          <Button kind="danger" disabled={folderName(typed) !== name} onClick={() => void remove()}>
            Delete
          </Button>
        </DialogActions>
      }
    >
      <Subject>{shownName(name)}</Subject>
      <p className="mb-2 text-sm font-bold text-amber">Gone for good.</p>
      {note && <p className="mb-4 whitespace-pre-line text-sm text-muted">{note}</p>}
      <label className="mb-4 flex flex-col gap-2 text-sm font-bold">
        Type the name to delete it
        <input value={typed} onChange={(e) => setTyped(e.target.value)} autoComplete="off" spellCheck={false} className="edge h-12 bg-ground px-3 font-mono text-base text-ink focus-visible:outline-sky" />
      </label>
      {error && (
        <p role="alert" className="mb-4 text-sm font-bold text-blood">
          {error}
        </p>
      )}
    </Modal>
  );
}
