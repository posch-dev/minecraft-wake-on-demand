import { useCallback, useEffect, useRef, useState } from "react";

// a message that clears itself after ms; flash(v) restarts the timer, unmounting stops it
export function useFlash<T>(ms: number) {
  const [value, setValue] = useState<T | null>(null);
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  useEffect(() => () => clearTimeout(timer.current), []);
  const flash = useCallback(
    (v: T) => {
      setValue(v);
      clearTimeout(timer.current);
      timer.current = setTimeout(() => setValue(null), ms);
    },
    [ms],
  );
  return [value, flash] as const;
}
