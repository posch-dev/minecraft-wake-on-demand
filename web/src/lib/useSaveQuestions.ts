import { useEffect, useRef, useState } from "react";

import type { SaveAnswer } from "@/components/settings/SaveDialog";
import type { Asking } from "@/lib/asking";
import { useLeaveGuard, type Check } from "@/lib/settingsForm";
import { errorText } from "@/lib/worlds";

export interface SaveQuestionsOptions<E> {
  dirty: boolean;
  // null: nothing to ask; throwing shows the failure
  prepare: (leave?: () => void) => Promise<{ check: Check; edits: E } | null>;
  // resolves the error text, if any
  save: (edits: E, restart: boolean, check: Check) => Promise<string | null | undefined | void>;
  discard: () => void;
}

// save questions shared by both settings pages: ask, answer, failure, leave guard
export function useSaveQuestions<E>({ dirty, prepare, save, discard }: SaveQuestionsOptions<E>) {
  const [asking, setAsking] = useState<Asking<E> | null>(null);
  const [checking, setChecking] = useState(false);
  const [saving, setSaving] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const [leaving, setLeaving] = useState<(() => void) | null>(null);
  const askSeq = useRef(0);

  const ask = async (leave?: () => void) => {
    const id = ++askSeq.current;
    setChecking(true);
    try {
      const next = await prepare(leave);
      // Save clicked again or Cancel while checking: this answer is outdated
      if (id !== askSeq.current) return;
      if (next) setAsking({ id, ...next, leave });
    } catch (e) {
      if (id === askSeq.current) setFailure(errorText(e, "Could not check the changes."));
    } finally {
      if (id === askSeq.current) setChecking(false);
    }
  };
  const cancel = () => {
    askSeq.current++;
    setChecking(false);
    discard();
  };
  useLeaveGuard(dirty, (proceed) => void ask(proceed));
  // after the render with the new values, before it the guard would ask again
  useEffect(() => {
    leaving?.();
  }, [leaving]);

  const answer = async (a: SaveAnswer) => {
    if (!asking || a.kind === "cancel") return setAsking(null);
    const { check, edits, leave } = asking;
    setAsking(null);
    if (a.kind === "save") {
      setSaving(true);
      const error = await save(edits, a.restart, check);
      setSaving(false);
      if (error) return setFailure(error);
    } else discard();
    if (leave) setLeaving(() => leave);
  };

  return { asking, checking, saving, failure, closeFailure: () => setFailure(null), ask, cancel, answer };
}
