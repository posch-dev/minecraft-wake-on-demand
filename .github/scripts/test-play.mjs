import { execFileSync } from "node:child_process";
import { readFileSync, writeFileSync } from "node:fs";
import { networkInterfaces } from "node:os";
import mineflayer from "mineflayer";
import mc from "minecraft-protocol";

const web = "http://127.0.0.1:28565/api";
const dir = "/var/lib/mcwod";
const version = "1.21.4";
// the server PC is this machine too and has 25565
const port = 25570;
const password = "only-for-this-test";
const run = (cmd, ...args) => execFileSync(cmd, args, { encoding: "utf8" });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const step = (text) => console.log(new Date().toISOString().slice(11, 19), text);

let cookies = {};
let csrf = "";
async function api(method, path, body) {
  const headers = { Cookie: Object.entries(cookies).map((c) => c.join("=")).join("; "), "X-CSRF-Token": csrf };
  if (body) headers["Content-Type"] = "application/json";
  const res = await fetch(web + path, { method, headers, body: body && JSON.stringify(body) });
  for (const c of res.headers.getSetCookie()) {
    const [name, ...value] = c.split(";")[0].split("=");
    cookies[name] = value.join("=");
  }
  const text = await res.text();
  if (!res.ok) throw new Error(`${method} ${path}: ${res.status} ${text}`);
  return text ? JSON.parse(text) : undefined;
}

async function until(what, seconds, check) {
  const end = Date.now() + seconds * 1000;
  let last;
  while (Date.now() < end) {
    try {
      const ok = await check();
      if (ok) return ok;
      last = undefined;
    } catch (e) {
      last = e;
    }
    await sleep(1000);
  }
  throw new Error(`${what}: not within ${seconds} s ${last ?? ""}`);
}

const state = async (wanted) => (await api("GET", "/status")).state?.toLowerCase() === wanted;
const motd = async () => JSON.stringify((await mc.ping({ host: "127.0.0.1", port, version })).description);

const post = (path, body) => api("POST", path, body);
const rcon = async (command) => (await post("/rcon", { command })).message ?? "";
// a backup may follow the stop, until then McWOD refuses changes
const asleep = () =>
  until("asleep and idle", 240, async () => {
    const s = await api("GET", "/status");
    return s.state?.toLowerCase() === "asleep" && !s.busy && !s.backup_running;
  });
async function wake() {
  await post("/actions/wake");
  await until("server online", 420, () => state("online"));
}
async function stop() {
  await post("/actions/stop");
  await asleep();
}
async function play() {
  const { bot, kicked } = await until("join", 60, join);
  if (kicked) throw new Error("join: " + kicked);
  return bot;
}
async function expect(what, wanted, check) {
  const got = await check();
  if (!String(got).toLowerCase().includes(wanted.toLowerCase())) throw new Error(`${what}: wanted "${wanted}", got "${got}"`);
}

// resolves with the kick text, or with the bot once it stands in the world
function join() {
  return new Promise((resolve, reject) => {
    const bot = mineflayer.createBot({ host: "127.0.0.1", port, username: "TestBot", auth: "offline", version });
    const timer = setTimeout(() => (bot.end(), reject(new Error("join: no answer"))), 60000);
    const done = (f, v) => (clearTimeout(timer), f(v));
    bot.once("kicked", (reason) => done(resolve, { kicked: JSON.stringify(reason) }));
    bot.once("error", (e) => done(reject, e));
    bot.once("spawn", () => done(resolve, { bot }));
  });
}

step("setup: token, SSH and password");
const { token } = JSON.parse(readFileSync(dir + "/web-setup.json", "utf8"));
csrf = (await api("POST", "/setup/unlock", { token })).csrf;
const nic = Object.values(networkInterfaces()).flat().find((n) => n.family === "IPv4" && !n.internal);
const draft = { ip: nic.address, mac: nic.mac, ssh_user: "serverpc", update_auto: false };
await api("POST", "/setup/ssh", { draft, password: process.env.SSH_PASSWORD });
await until("ssh setup", 180, async () => {
  const job = await api("GET", "/setup/job");
  if (job.host_key) await api("POST", "/setup/trust", { trust: true });
  if (!job.running && job.error) {
    console.error(job.error);
    process.exit(1);
  }
  return !job.running;
});
await api("POST", "/setup/save", { draft, password });

step("one machine for both: other port, no suspend");
const config = readFileSync(dir + "/config.yml", "utf8");
if (!/mode: "?suspend/.test(config)) throw new Error("setup did not turn suspend on");
run("sed", "-i", "-E", `s/^( *listen_port:).*/\\1 ${port}/; s/^( *mode: )"?suspend"?/\\1stop/`, dir + "/config.yml");
run("systemctl", "restart", "mcwod");
csrf = await until("web UI after the setup", 60, async () => (await api("GET", "/auth")).csrf);

step("new world");
await until("server PC reachable", 60, () => api("GET", "/worlds"));
await api("POST", "/worlds/new", { name: "ci", seed: "1", type: "flat", structures: false, hardcore: false, version, server_type: "PAPER" });
// the bot has no account; the field is the switch "Cracked"
await until("server settings", 60, async () => (await api("GET", "/server")).fields?.length);
await api("POST", "/server/save", { values: { "online-mode": "true" } });

step("server list says asleep");
await until("asleep in the server list", 60, async () => (await motd()).includes("asleep"));

step("a join wakes the server");
const first = await join();
if (!first.kicked?.includes("waking")) throw new Error("first join: " + (first.kicked ?? "got in"));
await until("server online", 420, () => state("online"));

step("join, chat and walk");
const bot = await play();
const chat = new Promise((r) => bot.on("messagestr", (m) => m.includes("hello from the bot") && r()));
bot.chat("hello from the bot");
await Promise.race([chat, sleep(20000).then(() => Promise.reject(new Error("chat did not come back")))]);
const from = bot.entity.position.clone();
bot.setControlState("forward", true);
await until("bot moved", 20, () => bot.entity.position.distanceTo(from) > 3);
bot.clearControlStates();
await until("player in the web UI", 30, async () => (await api("GET", "/status")).players?.includes("TestBot"));
bot.quit();
await until("player gone", 30, async () => !(await api("GET", "/status")).players?.length);

step("sleep stops Minecraft");
await post("/actions/sleep");
await asleep();
const running = run("docker", "ps", "--filter", "name=^minecraft$", "--format", "{{.Names}}").trim();
if (running) throw new Error("minecraft still runs");

if (process.argv[2] === "extended") await extended();
step("ALL GOOD");
process.exit(0);

async function extended() {
  step("update from the last release keeps world and login");
  run("systemctl", "stop", "mcwod");
  run("install", "-m", "755", process.env.NEW_BINARY, "/opt/mcwod/mcwod");
  run("install", "-o", "serverpc", "-g", "serverpc", "-m", "755", "mcwod-wrapper.sh", "/home/serverpc/mcwod/mcwod-wrapper.sh");
  run("systemctl", "start", "mcwod");
  csrf = await until("web UI after the update", 60, async () => (await api("GET", "/auth")).csrf);
  const kept = await until("worlds after the update", 60, async () => (await api("GET", "/worlds")).worlds);
  if (!kept.some((w) => w.name === "ci" && w.selected)) throw new Error("world after the update: " + JSON.stringify(kept));

  step("settings, plugin and datapack for the world");
  await post("/server/save", { world: "ci", values: { difficulty: "hard" } });
  await post("/worlds/addons/add", { world: "ci", slug: "chunky" });
  writeFileSync("pack.mcmeta", JSON.stringify({ pack: { pack_format: 61, description: "test" } }));
  run("python3", "-m", "zipfile", "-c", "testpack.zip", "pack.mcmeta");
  const res = await fetch(web + "/worlds/packs/upload?world=ci&name=testpack.zip", {
    method: "POST",
    headers: { Cookie: Object.entries(cookies).map((c) => c.join("=")).join("; "), "X-CSRF-Token": csrf },
    body: readFileSync("testpack.zip"),
  });
  if (!res.ok) throw new Error("datapack upload: " + (await res.text()));
  await wake();
  await until("difficulty hard", 60, async () => (await rcon("difficulty")).includes("Hard"));
  await expect("plugins", "chunky", () => rcon("plugins"));
  await expect("datapacks", "testpack", () => rcon("datapack list enabled"));

  step("restart from the web UI");
  const started = () => run("docker", "inspect", "-f", "{{.State.StartedAt}}", "minecraft");
  const before = started();
  await post("/actions/restart");
  await until("online after the restart", 300, () => state("online"));
  if (started() === before) throw new Error("the container was not restarted");

  step("ban kicks and keeps out, pardon lets in");
  const banned = await play();
  const kick = new Promise((r) => banned.once("kicked", r));
  await post("/players/action", { action: "ban", name: "TestBot" });
  await Promise.race([kick, sleep(20000).then(() => Promise.reject(new Error("banned bot stays online")))]);
  const refused = await join();
  if (!refused.kicked) throw new Error("a banned bot got in");
  await post("/players/action", { action: "pardon", name: "TestBot" });
  (await play()).quit();

  step("backup, break something, restore");
  const block = () => rcon("execute if block 0 100 0 minecraft:diamond_block");
  await rcon("forceload add 0 0");
  await rcon("setblock 0 100 0 minecraft:diamond_block");
  await expect("block", "passed", block);
  await rcon("save-all flush");
  const backups = async () => (await api("GET", "/backups/list")).backups.filter((b) => b.auto).map((b) => b.backup.file);
  const old = await backups();
  await post("/actions/backup-now");
  const file = await until("new backup", 180, async () => (await backups()).find((f) => !old.includes(f)));
  await until("backup done", 180, async () => !(await api("GET", "/status")).backup_running);
  await rcon("setblock 0 100 0 minecraft:air");
  await expect("block is gone", "failed", block);
  await stop();
  await post("/backups/restore", { file, auto: true, world: "ci" });
  await sleep(2000);
  await until("restore done", 180, async () => !(await api("GET", "/status")).restoring);
  await wake();
  await expect("block is back", "passed", block);
  await stop();

  step("second world has its own settings, switch and back");
  await post("/worlds/new", { name: "second", seed: "2", type: "flat", structures: false, hardcore: false, version, server_type: "PAPER" });
  await wake();
  await expect("seed", "[2]", () => rcon("seed"));
  if ((await rcon("plugins")).toLowerCase().includes("chunky")) throw new Error("the plugin of the first world is loaded");
  (await play()).quit();
  await stop();
  await post("/worlds/use", { name: "ci" });
  await post("/worlds/delete", { name: "second" });

  step("rename, transfer sends the player straight to the server PC");
  await post("/mcwod/save", { values: { "transfer-host": nic.address, "transfer-port": "25565", idle: "1" } });
  await post("/server/save", { world: "ci", values: { "accepts-transfers": "true" } });
  await post("/worlds/rename", { name: "ci", to: "renamed" });
  await wake();

  step("the renamed world is the same one, with its plugin and settings");
  await expect("block after the rename", "passed", block);
  await expect("plugin after the rename", "chunky", () => rcon("plugins"));
  await expect("difficulty after the rename", "hard", () => rcon("difficulty"));
  const target = await new Promise((resolve, reject) => {
    const client = mc.createClient({ host: "127.0.0.1", port, username: "TestBot", auth: "offline", version });
    client.once("transfer", (p) => (client.end(), resolve(`${p.host}:${p.port}`)));
    client.once("disconnect", (p) => reject(new Error("transfer: " + JSON.stringify(p))));
    client.once("error", reject);
    setTimeout(() => reject(new Error("no transfer")), 30000);
  });
  if (target !== nic.address + ":25565") throw new Error("transfer to " + target);

  step("auto sleep after one empty minute");
  await until("auto sleep", 300, () => state("asleep"));
  await asleep();

  step("uninstall cleans both sides and keeps a backup");
  execFileSync("script", ["-qec", "/opt/mcwod/mcwod uninstall", "/dev/null"], { input: "uninstall\n", stdio: ["pipe", "inherit", "inherit"], timeout: 180000 });
  const left = run("sh", "-c", "ls -d /opt/mcwod /var/lib/mcwod /etc/systemd/system/mcwod.service 2>/dev/null; grep -c mcwod /home/serverpc/.ssh/authorized_keys || true").trim();
  if (left && left !== "0") throw new Error("uninstall left: " + left);
  run("sh", "-c", "ls /home/serverpc/mcwod/world-backups/renamed-*.tar.gz");
}
