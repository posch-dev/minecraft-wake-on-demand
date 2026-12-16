import type { Check } from "@/lib/settingsForm";

export interface Asking<E> {
  id: number;
  check: Check;
  edits: E;
  leave?: () => void;
}
