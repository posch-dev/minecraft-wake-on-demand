import { useEffect, useState } from "react";

// Date.now(), refreshed every few seconds so "1h 12m" keeps counting between frames
export function useNow(everyMs = 10_000) {
  const [now, setNow] = useState(Date.now);
  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), everyMs);
    return () => clearInterval(id);
  }, [everyMs]);
  return now;
}
