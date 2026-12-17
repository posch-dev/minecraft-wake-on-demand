// usage: npm run dev, then OUT=<dir> [CHROME=<browser path>] npm run shots
import { chromium } from "playwright";

const base = process.env.URL ?? "http://localhost:5173";
const out = process.env.OUT ?? "shots";
const browser = await chromium.launch({ executablePath: process.env.CHROME });

async function shoot(name, width, height, url, act) {
  const page = await browser.newPage({ viewport: { width, height } });
  await page.goto(base + url);
  await page.waitForTimeout(300);
  if (act) await act(page);
  await page.waitForTimeout(500);
  await page.screenshot({ path: `${out}/${name}.png` });
  await page.close();
}

const desk = [1440, 900];
const phone = [390, 844];
await shoot("desktop-dashboard-online", ...desk, "/");
await shoot("desktop-dashboard-collapsed", ...desk, "/", (p) => p.getByLabel("Toggle sidebar").click());
await shoot("phone-dashboard-online", ...phone, "/");
await shoot("phone-menu-open", ...phone, "/", (p) => p.getByLabel("Open menu").click());
await shoot("desktop-collapsed-tip", ...desk, "/", async (p) => { await p.getByLabel("Toggle sidebar").click(); await p.locator("nav a").nth(2).hover(); await p.waitForTimeout(500); });
await shoot("phone360-dashboard", 360, 740, "/", async (p) => console.log("overflow360", await p.evaluate(() => document.documentElement.scrollWidth > 360)));
await browser.close();
