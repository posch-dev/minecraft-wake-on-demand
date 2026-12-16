import { useRef, useState } from "react";

import type { Ask } from "@/lib/question";

import { Button } from "./button";
import { Modal } from "./modal";
import { Subject } from "./subject";

// asks before something happens: the question, what it is about, what follows; Cancel is preselected
export function Confirm({ ask, onClose }: { ask: Ask | null; onClose: () => void }) {
  const cancel = useRef<HTMLButtonElement>(null);
  // the last question stays readable while the popup fades out
  const [shown, setShown] = useState(ask);
  if (ask && ask !== shown) setShown(ask);
  const yes = () => {
    onClose();
    ask?.run();
  };
  return (
    <Modal
      open={!!ask}
      title={shown?.title ?? ""}
      onClose={onClose}
      initialFocus={cancel}
      actions={
        <>
          <Button kind={shown?.danger ? "danger" : "main"} onClick={yes}>
            {shown?.yes}
          </Button>
          <Button ref={cancel} onClick={onClose}>
            Cancel
          </Button>
        </>
      }
    >
      {shown?.subject && <Subject>{shown.subject}</Subject>}
      {shown?.text && <p className="text-sm whitespace-pre-line text-muted">{shown.text}</p>}
    </Modal>
  );
}
