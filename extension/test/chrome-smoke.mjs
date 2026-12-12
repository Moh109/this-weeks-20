import assert from "node:assert/strict";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const EXT_DIR = path.resolve(__dirname, "..");
const SMOKE_HTML = path.join(__dirname, "smoke.html");

function loadPlaywright() {
  const req = createRequire(import.meta.url);
  if (process.env.PLAYWRIGHT_PATH && fs.existsSync(process.env.PLAYWRIGHT_PATH)) {
    return req(process.env.PLAYWRIGHT_PATH);
  }
  const localCandidate = path.join(EXT_DIR, "node_modules/playwright");
  if (fs.existsSync(localCandidate)) {
    return req(localCandidate);
  }
  return req("playwright");
}

function findChromiumExecutable() {
  if (process.env.TW20_CHROMIUM_PATH && fs.existsSync(process.env.TW20_CHROMIUM_PATH)) {
    return process.env.TW20_CHROMIUM_PATH;
  }
  const localAppData = process.env.LOCALAPPDATA;
  if (!localAppData) return undefined;
  const root = path.join(localAppData, "ms-playwright");
  if (!fs.existsSync(root)) return undefined;
  const dirs = fs.readdirSync(root)
    .filter((d) => /^chromium-\d+$/.test(d))
    .sort()
    .reverse();
  for (const dir of dirs) {
    for (const rel of ["chrome-win64/chrome.exe", "chrome-win/chrome.exe"]) {
      const full = path.join(root, dir, rel);
      if (fs.existsSync(full)) return full;
    }
  }
  return undefined;
}

function startStaticServer() {
  return new Promise((resolve, reject) => {
    const html = fs.readFileSync(SMOKE_HTML, "utf8");
    const server = http.createServer((req, res) => {
      if (req.url === "/" || req.url === "/smoke.html") {
        res.writeHead(200, { "Content-Type": "text/html; charset=utf-8" });
        res.end(html);
        return;
      }
      res.writeHead(404);
      res.end("Not found");
    });
    server.on("error", reject);
    server.listen(0, "127.0.0.1", () => {
      const addr = server.address();
      resolve({ server, url: `http://127.0.0.1:${addr.port}/smoke.html` });
    });
  });
}

async function run() {
  const { chromium } = loadPlaywright();
  const executablePath = findChromiumExecutable();
  const { server, url } = await startStaticServer();
  const userDataDir = fs.mkdtempSync(path.join(os.tmpdir(), "tw20-ext-smoke-"));

  let context;
  try {
    context = await chromium.launchPersistentContext(userDataDir, {
      executablePath,
      headless: false,
      args: [
        `--disable-extensions-except=${EXT_DIR}`,
        `--load-extension=${EXT_DIR}`,
        "--window-position=-2400,-2400"
      ]
    });

    let [serviceWorker] = context.serviceWorkers();
    if (!serviceWorker) {
      serviceWorker = await context.waitForEvent("serviceworker", { timeout: 10000 });
    }
    const swUrl = serviceWorker.url();
    assert.ok(swUrl.startsWith("chrome-extension://"), `Expected extension SW, got ${swUrl}`);
    const extId = new URL(swUrl).host;

    const page = context.pages()[0] || (await context.newPage());
    await page.goto(url, { waitUntil: "domcontentloaded" });

    // 1. Verify content script presence attributes
    const extAttr = await page.evaluate(() => ({
      ext: document.documentElement.dataset.tw20ComposeExt,
      ver: document.documentElement.dataset.tw20ComposeVersion,
      providers: document.documentElement.dataset.tw20ComposeProviders
    }));
    assert.deepEqual(extAttr, { ext: "1", ver: "1", providers: "outlook,gmail" });

    // 2. Verify PING/PONG
    await page.click("#btn-ping");
    await page.waitForFunction(() => window.__lastSmokeResult?.type === "TW20_COMPOSE_PONG");
    const pong = await page.evaluate(() => window.__lastSmokeResult);
    assert.equal(pong.version, 1);
    assert.deepEqual(pong.providers, ["outlook", "gmail"]);
    assert.equal(pong.outlookAccount, "office");

    // 3. Verify recipient rejection guardrail
    await page.click("#btn-reject-recipient");
    await page.waitForFunction(() => window.__lastSmokeResult?.errorCode === "RECIPIENT_NOT_ALLOWED");
    const rejected = await page.evaluate(() => window.__lastSmokeResult);
    assert.equal(rejected.ok, false);
    assert.equal(rejected.errorCode, "RECIPIENT_NOT_ALLOWED");

    // 4. Verify Outlook Web (Microsoft 365) compose tab opens with blank To
    const [outlookOfficePage] = await Promise.all([
      context.waitForEvent("page"),
      page.click("#btn-outlook-office")
    ]);
    await page.waitForFunction(
      () => window.__lastSmokeResult?.type === "TW20_OPEN_COMPOSE_RESULT" && window.__lastSmokeResult?.outlookAccount === "office",
      undefined,
      { polling: 100 }
    );
    const outlookOfficeRes = await page.evaluate(() => window.__lastSmokeResult);
    assert.equal(outlookOfficeRes.ok, true);
    assert.equal(outlookOfficeRes.opened, true);
    assert.equal(outlookOfficeRes.recipientBlank, true);
    assert.equal(outlookOfficeRes.sent, false);
    assert.equal(outlookOfficeRes.provider, "outlook");

    const officeUrl = outlookOfficePage.url();
    console.log("Outlook Web (office) tab URL:", officeUrl.slice(0, 140));
    assert.ok(
      officeUrl.startsWith("https://outlook.office.com/mail/deeplink/compose") ||
        officeUrl.includes("login.microsoftonline.com") ||
        officeUrl.includes("outlook.cloud.microsoft"),
      `Unexpected Outlook office URL: ${officeUrl}`
    );
    assert.equal(officeUrl.includes("&to="), false);
    assert.equal(officeUrl.includes("?to="), false);
    await outlookOfficePage.close();

    // 5. Verify Outlook.com (Personal) compose tab opens with blank To
    await page.bringToFront();
    const [outlookLivePage] = await Promise.all([
      context.waitForEvent("page"),
      page.click("#btn-outlook-live")
    ]);
    await page.waitForFunction(
      () => window.__lastSmokeResult?.type === "TW20_OPEN_COMPOSE_RESULT" && window.__lastSmokeResult?.outlookAccount === "live",
      undefined,
      { polling: 100 }
    );
    const outlookLiveRes = await page.evaluate(() => window.__lastSmokeResult);
    assert.equal(outlookLiveRes.ok, true);
    assert.equal(outlookLiveRes.recipientBlank, true);
    assert.equal(outlookLiveRes.sent, false);

    const liveUrl = outlookLivePage.url();
    console.log("Outlook.com (live) tab URL:", liveUrl.slice(0, 140));
    assert.ok(
      liveUrl.startsWith("https://outlook.live.com/mail/0/deeplink/compose") ||
        liveUrl.includes("login.live.com") ||
        liveUrl.includes("login.microsoftonline.com"),
      `Unexpected Outlook live URL: ${liveUrl}`
    );
    assert.equal(liveUrl.includes("&to="), false);
    assert.equal(liveUrl.includes("?to="), false);
    await outlookLivePage.close();

    // 6. Verify Gmail compose tab opens with blank To
    await page.bringToFront();
    const [gmailPage] = await Promise.all([
      context.waitForEvent("page"),
      page.click("#btn-gmail")
    ]);
    await page.waitForFunction(
      () => window.__lastSmokeResult?.type === "TW20_OPEN_COMPOSE_RESULT" && window.__lastSmokeResult?.provider === "gmail",
      undefined,
      { polling: 100 }
    );
    const gmailRes = await page.evaluate(() => window.__lastSmokeResult);
    assert.equal(gmailRes.ok, true);
    assert.equal(gmailRes.opened, true);
    assert.equal(gmailRes.recipientBlank, true);
    assert.equal(gmailRes.sent, false);

    const gmailUrl = gmailPage.url();
    console.log("Gmail tab URL:", gmailUrl.slice(0, 140));
    assert.ok(
      gmailUrl.startsWith("https://mail.google.com/mail/") ||
        gmailUrl.includes("accounts.google.com"),
      `Unexpected Gmail URL: ${gmailUrl}`
    );
    assert.equal(gmailUrl.includes("&to="), false);
    assert.equal(gmailUrl.includes("?to="), false);
    await gmailPage.close();

    // 7. Verify popup setting toggle persists and reflects in PING
    const popupPage = await context.newPage();
    await popupPage.goto(`chrome-extension://${extId}/popup.html`, { waitUntil: "domcontentloaded" });
    await popupPage.click('input[name="outlookAccount"][value="live"]');
    await popupPage.waitForFunction(() => document.getElementById("status").textContent.includes("Personal"));
    await popupPage.close();

    await page.bringToFront();
    await page.click("#btn-ping");
    await page.waitForFunction(
      () => window.__lastSmokeResult?.type === "TW20_COMPOSE_PONG" && window.__lastSmokeResult?.outlookAccount === "live",
      undefined,
      { polling: 100 }
    );

    console.log("CHROME MV3 SMOKE TEST PASSED: DOM detection, PING/PONG, recipient guardrail, Outlook Web (M365 + Personal), Gmail, and popup preference verified.");
  } finally {
    if (context) await context.close();
    server.close();
    fs.rmSync(userDataDir, { recursive: true, force: true });
  }
}

run().catch((err) => {
  console.error(err);
  process.exit(1);
});
