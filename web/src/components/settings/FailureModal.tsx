import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";

// "Not saved" popup, open while there is a message
export function FailureModal({ text, onClose }: { text: string | null; onClose: () => void }) {
  return (
    <Modal open={!!text} title="Not saved" onClose={onClose} actions={<Button onClick={onClose}>OK</Button>}>
      <p className="whitespace-pre-line break-words">{text}</p>
    </Modal>
  );
}
