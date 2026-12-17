import { useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";
import { TextField } from "@/components/ui/text-field";
import { validName, validReason, type PlayerRow } from "@/lib/players";

export function BanDialog({ open, start, players, onClose, onBan }: { open: boolean; start: { name: string }; players: PlayerRow[]; onClose: () => void; onBan: (name: string, reason: string) => void }) {
  const [name, setName] = useState(start.name);
  const [reason, setReason] = useState("");
  const cancel = useRef<HTMLButtonElement>(null);
  const ok = validName(name) && validReason(reason);
  return (
    <Modal
      open={open}
      title="Ban player?"
      onClose={onClose}
      initialFocus={cancel}
      actions={
        <>
          <Button kind="danger" disabled={!ok} onClick={() => onBan(name, reason)}>
            Ban
          </Button>
          <Button ref={cancel} onClick={onClose}>
            Cancel
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-3">
        <TextField label="Name" placeholder="Pick or type a name" list="ban-names" value={name} onChange={(e) => setName(e.target.value)} maxLength={16} error={name === "" || validName(name) ? undefined : "1-16 letters, digits or _"} />
        <TextField label="Reason" placeholder="Reason, empty = none" value={reason} onChange={(e) => setReason(e.target.value)} maxLength={100} error={validReason(reason) ? undefined : "letters, digits, space . , _ - (100 at most)"} />
      </div>
      <datalist id="ban-names">
        {players.map((p) => (
          <option key={p.name} value={p.name} label={p.online ? "online" : undefined} />
        ))}
      </datalist>
    </Modal>
  );
}
