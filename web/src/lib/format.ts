const weekdayFmt = new Intl.DateTimeFormat([], { weekday: "short", hour: "2-digit", minute: "2-digit" });
const clockFmt = new Intl.DateTimeFormat([], { hour: "2-digit", minute: "2-digit" });
const dayFmt = new Intl.DateTimeFormat([], { month: "short", day: "numeric" });
const fullFmt = new Intl.DateTimeFormat([], { weekday: "short", day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" });

export function duration(ms: number): string {
  const s = Math.max(0, Math.floor(ms / 1000));
  const [d, h, m] = [Math.floor(s / 86400), Math.floor((s % 86400) / 3600), Math.floor((s % 3600) / 60)];
  if (s >= 2 * 86400) return `${d}d ${h}h`;
  if (s >= 3600) return `${h + d * 24}h ${m}m`;
  return s >= 60 ? `${m}m` : `${s}s`;
}

export const compact = (seconds: number) => (seconds >= 3600 ? `${Math.floor(seconds / 3600)}h${String(Math.floor((seconds % 3600) / 60)).padStart(2, "0")}` : `${Math.max(Math.floor(seconds / 60), seconds > 0 ? 1 : 0)}m`);

export const sentence = (s: string) => s.charAt(0).toUpperCase() + s.slice(1);

const secondsFmt = new Intl.DateTimeFormat([], { hour: "2-digit", minute: "2-digit", second: "2-digit" });

export const clockSeconds = (iso: string) => secondsFmt.format(new Date(iso));

export const dayLabel = (when: string | number) => new Date(when).toLocaleDateString([], { weekday: "short", day: "numeric", month: "short" });

export const clock = (when: string | number) => clockFmt.format(new Date(when));

export const dayTime = (time: string) => clock("2000-01-01T" + time);

export const full = (when: string | number) => fullFmt.format(new Date(when));

// 19:02 today, Thu 19:02 within a week, else Oct 12
export function whenText(iso: string, now: number): string {
  const t = new Date(iso);
  const n = new Date(now);
  if (t.toDateString() === n.toDateString()) return clockFmt.format(t);
  return now - t.getTime() < 6 * 86400_000 ? weekdayFmt.format(t) : dayFmt.format(t);
}

export function bytes(n: number): string {
  if (n >= 2 ** 30) return `${+(n / 2 ** 30).toFixed(1)}G`;
  return n >= 2 ** 20 ? `${Math.round(n / 2 ** 20)}M` : `${Math.round(n / 1024)}K`;
}
