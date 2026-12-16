import { useEffect, useState, type ChangeEvent } from "react";

import { ApiError, api } from "./api";
import { loadAuth, MIN_PASSWORD, type AuthState } from "./auth";
import { emptyDraft, runJob, type CheckReply, type Progress, type Draft, type Hit, type Job, type Problems } from "./setup";

export const steps = ["Password", "Server PC", "Sign in", "Auto-sleep", "DuckDNS", "Check and save"] as const;

const SIGN_IN = 2;
const LAST = steps.length - 1;
const VALIDATE_AFTER_MS = 200;
const COMEBACK_TRIES = 60;
const KEEP_AFTER_MS = 300;
type TextKey = { [K in keyof Draft]: Draft[K] extends string ? K : never }[keyof Draft];

const say = (e: unknown) => (e instanceof ApiError ? e.message : "McWOD does not answer. Is it running?");
const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

// waits until the normal server took over from the setup mode; false = it did not come back; leave = straight on to the dashboard
async function comeback(leave = true) {
  for (let i = 0; i < COMEBACK_TRIES; i++) {
    await sleep(1000);
    const auth = await api.get<AuthState>("/auth").catch(() => undefined);
    if (auth && !auth.setup) {
      if (leave) await loadAuth().catch(() => {});
      return true;
    }
  }
  return false;
}

// state and actions of the setup; the server owns every rule (validate), this only asks
export function useSetup() {
  const [step, setStep] = useState(0);
  const [draft, setDraft] = useState(emptyDraft);
  const [password, setPassword] = useState("");
  const [repeat, setRepeat] = useState("");
  const [sshPassword, setSshPassword] = useState("");
  const [touched, setTouched] = useState<ReadonlySet<string>>(new Set());
  const [problems, setProblems] = useState<Problems>();
  const [signedIn, setSignedIn] = useState<string>();
  const [job, setJob] = useState<Job>();
  const [mojang, setMojang] = useState<Job>();
  const [busy, setBusy] = useState(false);
  const [scanOpen, setScanOpen] = useState(false);
  const [report, setReport] = useState<CheckReply>();
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string>();
  const [loaded, setLoaded] = useState(false);
  const [restored, setRestored] = useState(false);
  const [existing, setExisting] = useState<string | null>(null);
  const [replace, setReplace] = useState(false);
  const [oldConfig, setOldConfig] = useState<string | null>(null);

  function check(d: Draft) {
    setReport(undefined);
    setSaveError(undefined);
    api.post<CheckReply>("/setup/check", { draft: d }).then(setReport, (e) => setReport({ summary: [], problem: say(e), lines: [] }));
  }

  // reload or a 2nd device: the server keeps step, answers and finished steps, never passwords
  useEffect(() => {
    const progress = api.get<Progress>("/setup/progress").then(
      (p) => {
        if (p.step > 0 || p.signed_in || p.draft.ip) {
          setStep(p.step);
          setDraft({ ...emptyDraft, ...p.draft });
          setSignedIn(p.signed_in ?? undefined);
          setRestored(true);
          if (p.step === LAST) check({ ...emptyDraft, ...p.draft });
        }
      },
      () => {},
    );
    const config = api.get<string | null>("/setup/existing").then(setExisting, () => {});
    void Promise.all([progress, config]).then(() => setLoaded(true));
    // own slot beside the one job, the server starts it only once per setup; the service loads what is missing at start
    void runJob("/setup/mojang", undefined, setMojang, "/setup/mojang").catch(() => {});
  }, []);

  useEffect(() => {
    if (!loaded || saving) return;
    const id = setTimeout(() => void api.post("/setup/progress", { step, signed_in: signedIn, draft }).catch(() => {}), KEEP_AFTER_MS);
    return () => clearTimeout(id);
  }, [loaded, saving, step, signedIn, draft]);

  useEffect(() => {
    const id = setTimeout(() => void api.post<Problems>("/setup/validate", { draft }).then(setProblems, () => {}), VALIDATE_AFTER_MS);
    return () => clearTimeout(id);
  }, [draft]);

  const touch = (...keys: string[]) => setTouched((t) => new Set([...t, ...keys]));
  const login = `${draft.ip.trim()} ${draft.ssh_user.trim()} ${draft.ssh_port}`;
  const clean = (...keys: string[]) => !!problems && keys.every((k) => !(k in problems));
  const passwordOk = password.length >= MIN_PASSWORD && password === repeat;
  const ok = [
    passwordOk,
    clean("ip", "mac"),
    clean("user", "port") && (sshPassword.length > 0 || signedIn === login),
    clean("minutes"),
    clean("domain", "token"),
    !!report && !report.problem && passwordOk,
  ][step];

  async function run(kind: Job["kind"], path: string, body?: unknown) {
    setBusy(true);
    try {
      return await runJob(path, body, setJob);
    } catch (e) {
      const failed: Job = { id: 0, kind, running: false, text: "", error: say(e) };
      setJob(failed);
      return failed;
    } finally {
      setBusy(false);
    }
  }

  function go(to: number) {
    setStep(to);
    if (to === LAST) check(draft);
  }

  // password goes away at once, it is only for this sign-in
  async function signIn() {
    const pw = sshPassword;
    setSshPassword("");
    const done = await run("ssh", "/setup/ssh", { draft, password: pw });
    setSignedIn(done.error ? undefined : login);
  }

  // config written = setup mode ends, the normal server takes over on the same port; wait for it, logged in
  async function save() {
    setSaving(true);
    setSaveError(undefined);
    let old: string | null;
    try {
      old = await api.post<string | null>("/setup/save", { draft, password, replace });
    } catch (e) {
      setSaveError(say(e));
      setSaving(false);
      return;
    }
    if (await comeback(!old)) return setOldConfig(old);
    setSaveError(`The config is saved, but McWOD did not restart on its own. Reload this page in a minute.${old ? ` The old config is kept at ${old}.` : ""}`);
    setSaving(false);
  }

  // ends the setup mode, McWOD runs with the old config again
  async function keep() {
    setSaving(true);
    setSaveError(undefined);
    try {
      await api.post("/setup/keep");
      if (!(await comeback())) setSaveError("The old config is kept, but this page did not come back. The web may be off or on another port in it.");
    } catch (e) {
      setSaveError(say(e));
    }
    setSaving(false);
  }

  return {
    step,
    draft,
    password,
    repeat,
    sshPassword,
    job,
    mojang,
    busy,
    scanOpen,
    report,
    saving,
    saveError,
    restored,
    loaded,
    // config.yml that Save would replace, until the user said yes
    existing: replace ? null : existing,
    replace: () => setReplace(true),
    oldConfig,
    keep,
    ok: !!ok && !busy && !saving,
    login,
    signedIn: signedIn === login,
    valid: clean,
    problemOf: (key: string) => (touched.has(key) ? problems?.[key] : undefined),
    passwordError: touched.has("password") && password.length < MIN_PASSWORD ? `At least ${MIN_PASSWORD} characters.` : undefined,
    repeatError: touched.has("repeat") && repeat !== password ? "Does not match the password." : undefined,
    text: (k: TextKey, problemKey: string) => ({
      value: draft[k],
      error: touched.has(problemKey) ? problems?.[problemKey] : undefined,
      onChange: (e: ChangeEvent<HTMLInputElement>) => {
        setDraft((d) => ({ ...d, [k]: e.target.value }));
        touch(problemKey);
      },
    }),
    setFlag: (k: "sleep_enabled" | "duck_dns_enabled" | "update_auto", on: boolean) => setDraft((d) => ({ ...d, [k]: on })),
    setSshPort: (v: string) => {
      setDraft((d) => ({ ...d, ssh_port: parseInt(v, 10) || 0 }));
      touch("port");
    },
    setMinutes: (v: string) => {
      setDraft((d) => ({ ...d, sleep_idle_minutes: parseInt(v, 10) || 0 }));
      touch("minutes");
    },
    setPassword: (v: string) => (touch("password"), setPassword(v)),
    setRepeat: (v: string) => (touch("repeat"), setRepeat(v)),
    setSshPassword,
    jobOf: (kind: Job["kind"]) => (job?.kind === kind ? job : undefined),
    back: () => step > 0 && !busy && !saving && setStep(step - 1),
    next: () => {
      if (!ok || busy || saving) return;
      if (step === SIGN_IN && signedIn !== login) void signIn();
      else if (step === LAST) void save();
      else go(step + 1);
    },
    scan: () => {
      setScanOpen(true);
      setJob(undefined);
      void run("scan", "/setup/scan");
    },
    closeScan: () => setScanOpen(false),
    pick: (h: Hit) => {
      setDraft((d) => ({ ...d, ip: h.ip, mac: h.mac }));
      touch("ip", "mac");
      setScanOpen(false);
    },
    detect: async () => {
      const done = await run("detect", "/setup/detect", { draft });
      if (done.mac) setDraft((d) => ({ ...d, mac: done.mac! }));
      touch("mac");
    },
  };
}

export type Setup = ReturnType<typeof useSetup>;
