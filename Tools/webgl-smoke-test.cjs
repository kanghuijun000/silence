const { chromium } = require("playwright");
const { PNG } = require("pngjs");
const { spawn } = require("node:child_process");
const path = require("node:path");

const buildRoot = path.resolve(process.argv[2] || "builds/WebGL/SILENCE");
const port = 8765;
const url = `http://127.0.0.1:${port}/`;
const server = spawn("python3", ["-m", "http.server", String(port), "--bind", "127.0.0.1", "--directory", buildRoot], { stdio: "ignore" });

const delay = ms => new Promise(resolve => setTimeout(resolve, ms));

function changedPixelRatio(beforeBuffer, afterBuffer) {
  const before = PNG.sync.read(beforeBuffer);
  const after = PNG.sync.read(afterBuffer);
  if (before.width !== after.width || before.height !== after.height)
    throw new Error("Browser screenshot dimensions changed during the test.");
  let changed = 0;
  const pixels = before.width * before.height;
  for (let i = 0; i < before.data.length; i += 4) {
    const delta = Math.abs(before.data[i] - after.data[i]) +
      Math.abs(before.data[i + 1] - after.data[i + 1]) +
      Math.abs(before.data[i + 2] - after.data[i + 2]);
    if (delta > 60) changed++;
  }
  return changed / pixels;
}

(async () => {
  let browser;
  const errors = [];
  try {
    let serverReady = false;
    for (let i = 0; i < 40; i++) {
      try {
        const response = await fetch(url);
        if (response.ok) { serverReady = true; break; }
      } catch (_) {}
      await delay(250);
    }
    if (!serverReady) throw new Error("Local WebGL test server did not start.");

    browser = await chromium.launch({
      headless: true,
      args: ["--no-sandbox", "--enable-webgl", "--ignore-gpu-blocklist",
        "--use-gl=angle", "--use-angle=swiftshader", "--enable-unsafe-swiftshader",
        "--disable-dev-shm-usage"]
    });
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1 });
    page.on("pageerror", error => errors.push("pageerror: " + error.message));
    page.on("console", message => {
      if (message.type() === "error") errors.push("console: " + message.text());
    });
    page.on("requestfailed", request => {
      const failure = request.failure();
      if (!failure || !failure.errorText?.includes("ERR_ABORTED"))
        errors.push("requestfailed: " + request.url() + " " + (failure?.errorText || ""));
    });

    const response = await page.goto(url, { waitUntil: "domcontentloaded", timeout: 30000 });
    if (!response || !response.ok()) throw new Error("WebGL page returned a non-success HTTP status.");
    await page.waitForFunction(() => !!window.unityInstance, null, { timeout: 180000 });
    await page.waitForFunction(() => {
      const loading = document.querySelector("#loading");
      return loading && getComputedStyle(loading).display === "none";
    }, null, { timeout: 30000 });

    const canvas = page.locator("#unity-canvas");
    const bounds = await canvas.boundingBox();
    const dimensions = await canvas.evaluate(element => ({ width: element.width, height: element.height }));
    if (!bounds || dimensions.width < 640 || dimensions.height < 360)
      throw new Error("Unity canvas did not initialize at a usable resolution: " + JSON.stringify(dimensions));
    console.log("[WEBGL SMOKE] Unity runtime initialized; canvas " + dimensions.width + "x" + dimensions.height + ".");

    const titleScreen = await page.screenshot();
    await page.mouse.click(bounds.x + bounds.width * 0.5, bounds.y + bounds.height * 0.69);
    let gameScreen = null;
    let startChange = 0;
    for (let i = 0; i < 60; i++) {
      await delay(2000);
      const current = await page.screenshot();
      startChange = changedPixelRatio(titleScreen, current);
      if (startChange >= 0.08) { gameScreen = current; break; }
      if (errors.length) throw new Error("Browser error during game startup: " + errors.join("\n"));
    }
    if (!gameScreen) {
      await page.screenshot({ path: "silence-webgl-smoke-failure.png" });
      throw new Error("Start button did not transition into gameplay within 120 seconds. Pixel change: " +
        (startChange * 100).toFixed(2) + "%.");
    }
    console.log("[WEBGL SMOKE] Start button transitioned into gameplay; screen change " + (startChange * 100).toFixed(1) + "%.");

    await page.keyboard.down("w");
    await delay(1800);
    await page.keyboard.up("w");
    await delay(500);
    const afterMovement = await page.screenshot();
    const movementChange = changedPixelRatio(gameScreen, afterMovement);
    if (movementChange < 0.003) {
      await page.screenshot({ path: "silence-webgl-smoke-failure.png" });
      throw new Error("W-key movement did not produce a detectable gameplay view change (" +
        (movementChange * 100).toFixed(2) + "%).");
    }
    console.log("[WEBGL SMOKE] W-key movement produced a gameplay view change of " + (movementChange * 100).toFixed(2) + "%.");
    if (errors.length) throw new Error("Browser runtime errors:\n" + errors.join("\n"));
    console.log("[WEBGL SMOKE] PASS: runtime, title-screen start, and basic keyboard movement.");
  } catch (error) {
    console.error("[WEBGL SMOKE] FAIL:", error.stack || error.message || String(error));
    process.exitCode = 1;
  } finally {
    if (browser) await browser.close();
    server.kill("SIGTERM");
  }
})();
