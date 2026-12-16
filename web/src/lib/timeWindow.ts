// one window of a schedule as it stands in the settings: "mon,fri 23:00-07:00", days = when it starts
export interface TimeWindow {
  days: string[];
  from: string;
  to: string;
}

export const DAYS = ["mon", "tue", "wed", "thu", "fri", "sat", "sun"];
const DAY = 1440;

// the window in the text, every day = all seven; null = no window
export function parseWindow(text: string): TimeWindow | null {
  const m = /^(?:(\S+) )?(\d\d:\d\d)-(\d\d:\d\d)$/.exec(text.trim());
  if (!m) return null;
  const days = m[1]?.toLowerCase().split(",");
  return { days: days ? DAYS.filter((d) => days.includes(d)) : DAYS, from: m[2], to: m[3] };
}

export const formatWindow = ({ days, from, to }: TimeWindow) => `${days.length === DAYS.length ? "" : DAYS.filter((d) => days.includes(d)).join(",") + " "}${from}-${to}`;

export const minutesOf = (time: string) => Number(time.slice(0, 2)) * 60 + Number(time.slice(3));

export function timeOf(minutes: number): string {
  const m = ((minutes % DAY) + DAY) % DAY;
  return [Math.floor(m / 60), m % 60].map((n) => String(n).padStart(2, "0")).join(":");
}

// the minutes of the week (from Monday 00:00) the window covers; days = when it starts, so it may run into the next one
function weekMinutes(w: TimeWindow): Set<number> {
  const [a, b] = [minutesOf(w.from), minutesOf(w.to) || DAY];
  const length = b > a ? b - a : DAY - a + b;
  const week = 7 * DAY;
  const out = new Set<number>();
  for (const d of w.days) for (let m = 0; m < length; m++) out.add((DAYS.indexOf(d) * DAY + a + m) % week);
  return out;
}

export const overlaps = (a: TimeWindow, b: TimeWindow) => {
  const other = weekMinutes(b);
  return [...weekMinutes(a)].some((m) => other.has(m));
};

// the part of the day bar of this window that the other one covers on a day this one starts, in percent; what a bar can not be dragged into
export function takenPieces(w: TimeWindow, other: TimeWindow): { left: number; width: number }[] {
  const there = weekMinutes(other);
  const out: { left: number; width: number }[] = [];
  let from = -1;
  for (let m = 0; m <= DAY; m++) {
    const hit = m < DAY && w.days.some((d) => there.has(DAYS.indexOf(d) * DAY + m));
    if (hit && from < 0) from = m;
    if (!hit && from >= 0) {
      out.push({ left: (from / DAY) * 100, width: ((m - from) / DAY) * 100 });
      from = -1;
    }
  }
  return out;
}

export const crossesMidnight = (from: string, to: string) => to !== "00:00" && minutesOf(to) < minutesOf(from);

// what to fill on a bar of one day, in percent; over midnight that is two pieces
export function pieces(from: string, to: string): { left: number; width: number }[] {
  const [a, b] = [minutesOf(from), minutesOf(to) || DAY];
  const piece = (start: number, end: number) => ({ left: (start / DAY) * 100, width: ((end - start) / DAY) * 100 });
  return a < b ? [piece(a, b)] : [piece(0, b), piece(a, DAY)];
}
