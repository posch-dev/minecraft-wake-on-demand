import { useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";
import { TextField } from "@/components/ui/text-field";

// link to a .zip; the server checks the name and downloads it
export function LinkDialog({ open, onClose, onAdd }: { open: boolean; onClose: () => void; onAdd: (url: string) => void }) {
  const [url, setUrl] = useState("");
  const input = useRef<HTMLInputElement>(null);
  return (
    <Modal
      open={open}
      title="Add datapack"
      onClose={onClose}
      initialFocus={input}
      actions={
        <>
          <Button
            kind="main"
            disabled={url.trim() === ""}
            onClick={() => {
              onAdd(url.trim());
              setUrl("");
              onClose();
            }}
          >
            Add
          </Button>
          <Button onClick={onClose}>Cancel</Button>
        </>
      }
    >
      <TextField ref={input} label="Link to the .zip (http or https)" hint="The link has to end in the file name, like pack.zip." value={url} onChange={(e) => setUrl(e.target.value)} autoComplete="off" spellCheck={false} inputMode="url" />
    </Modal>
  );
}
