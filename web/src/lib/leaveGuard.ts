let guard: ((proceed: () => void) => void) | null = null;

// a page with unsaved work sets this; it asks, then calls proceed or not
export const setLeaveGuard = (f: typeof guard) => (guard = f);

// true = nobody objects, leave; false = the guard took over and calls proceed later
export function mayLeave(proceed: () => void): boolean {
  if (!guard) return true;
  guard(proceed);
  return false;
}
