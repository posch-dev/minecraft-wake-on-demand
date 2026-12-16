import type { ReactNode, Ref } from "react";

import { Button } from "@/components/ui/button";

// dialog footer: the answers as children, then the cancel button
export function DialogActions({ children, onCancel, cancelRef, cancelLabel = "Cancel" }: { children: ReactNode; onCancel: () => void; cancelRef?: Ref<HTMLButtonElement>; cancelLabel?: string }) {
  return (
    <>
      {children}
      <Button ref={cancelRef} onClick={onCancel}>
        {cancelLabel}
      </Button>
    </>
  );
}
