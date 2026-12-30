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
  let page = null;
  let stage = "page-load";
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
    page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1 });
    page.on("pageerror", error => errors.push("[" + stage + "] pageerror: " + (error.stack || error.message)));
    page.on("console", message => {
      const messageText = message.text();
      const location = message.location();
      const source = location && location.url
        ? " @ " + location.url + ":" + location.lineNumber + ":" + location.columnNumber
        : "";
      if (message.type() === "error") {
        errors.push("[" + stage + "] console: " + messageText + source);
      } else if (messageText.includes("[SILENCE MATERIAL TRACE]") ||
                 messageText.includes("[SILENCE STARTUP TRACE]") ||
                 messageText.includes("[SILENCE URP") ||
                 messageText.includes("[SILENCE RUNTIME URP")) {
        console.log("[WEBGL UNITY TRACE] [" + stage + "] " + messageText + source);
      }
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

    stage = "title-screen";
    const canvas = page.locator("#unity-canvas");
    const bounds = await canvas.boundingBox();
    const dimensions = await canvas.evaluate(element => ({ width: element.width, height: element.height }));
    if (!bounds || dimensions.width < 640 || dimensions.height < 360)
      throw new Error("Unity canvas did not initialize at a usable resolution: " + JSON.stringify(dimensions));
    console.log("[WEBGL SMOKE] Unity runtime initialized; canvas " + dimensions.width + "x" + dimensions.height + ".");

    // Let the initial Unity frame settle before recording the actual title screen.
    await delay(1500);
    const titleScreen = await page.screenshot();
    // Capture the managed lifecycle/log bridge before failing on browser errors.
    // The previous ordering aborted here and discarded the only diagnostics
    // capable of identifying which runtime subsystem emitted the null shader.
    const titleDiagnostics = await page.evaluate(() =>
      Array.isArray(window.__silenceDiagnostics)
        ? window.__silenceDiagnostics.slice(-120) : null);
    console.log("[WEBGL DIAGNOSTICS] Title-screen managed bridge:",
      JSON.stringify(titleDiagnostics));
    if (errors.length)
      throw new Error("Browser errors before Start was pressed:\\n" +
        errors.join("\\n") + "\\nManaged diagnostics: " +
        JSON.stringify(titleDiagnostics));
    const startX = bounds.x + bounds.width * 0.5;
    const startY = bounds.y + bounds.height * 0.69;
    console.log("[WEBGL SMOKE] Start-button target: " + JSON.stringify({
      x: Math.round(startX), y: Math.round(startY),
      canvas: { x: Math.round(bounds.x), y: Math.round(bounds.y),
        width: Math.round(bounds.width), height: Math.round(bounds.height) }
    }));

    // Record the browser-side pointer path independently from Unity's managed
    // callback. The C# -> .jslib bridge provides the authoritative managed trace.
    await page.evaluate(() => {
      window.__silenceBrowserInputTrace = [];
      const canvasElement = document.querySelector("#unity-canvas");
      for (const eventName of ["pointerdown", "pointerup", "mousedown", "mouseup", "click"]) {
        canvasElement.addEventListener(eventName, event => {
          window.__silenceBrowserInputTrace.push({
            type: event.type,
            x: event.clientX,
            y: event.clientY,
            target: event.target && event.target.id || event.target && event.target.tagName || "<unknown>"
          });
        }, true);
      }
    });
    const preClickDiagnostics = await page.evaluate(() =>
      Array.isArray(window.__silenceDiagnostics) ? window.__silenceDiagnostics.slice(-30) : null);
    console.log("[WEBGL DIAGNOSTICS] Pre-click managed bridge:", JSON.stringify(preClickDiagnostics));
    if (!preClickDiagnostics || !preClickDiagnostics.some(item => item.includes("MENU|READY"))) {
      throw new Error("Managed-to-browser diagnostic bridge was not verified before the Start click.");
    }

    // Wait for an actual managed confirmation that EventSystem has activated
    // its input module. A fixed browser delay is not evidence of Unity readiness.
    await page.waitForFunction(() =>
      Array.isArray(window.__silenceDiagnostics) &&
      window.__silenceDiagnostics.some(item => item.includes("MENU|INPUT_READY")),
      null, { timeout: 20000 });
    const inputReadyDiagnostics = await page.evaluate(() =>
      window.__silenceDiagnostics.filter(item =>
        item.includes("MENU|INPUT_READY") || item.includes("MENU|INPUT_NOT_READY")));
    console.log("[WEBGL DIAGNOSTICS] Unity input readiness:", JSON.stringify(inputReadyDiagnostics));
    if (inputReadyDiagnostics.some(item => item.includes("MENU|INPUT_NOT_READY"))) {
      throw new Error("Unity EventSystem did not activate an input module: " +
        JSON.stringify(inputReadyDiagnostics));
    }

    // Simulate one real user gesture. Repeated synthetic clicks during the
    // loading transition obscure the actual startup path and pointer-lock timing.
    stage = "start-click";
    await page.mouse.click(startX, startY);
    await delay(750);

    const clickDiagnostics = await page.evaluate(() => ({
      managed: Array.isArray(window.__silenceDiagnostics)
        ? window.__silenceDiagnostics.slice(-100) : null,
      browserInput: window.__silenceBrowserInputTrace || []
    }));
    console.log("[WEBGL DIAGNOSTICS] After Start click:", JSON.stringify(clickDiagnostics));
    const beginGameReached = clickDiagnostics.managed &&
      clickDiagnostics.managed.some(item => item.includes("INPUT|BeginGame|ENTER"));
    if (!beginGameReached) {
      await page.screenshot({ path: "silence-webgl-smoke-failure.png" });
      throw new Error("Start click did not reach SilencePrototypeMainMenu.BeginGame. " +
        "Browser input and managed traces: " + JSON.stringify(clickDiagnostics) +
        (errors.length ? " Browser errors: " + errors.join("\\n") : ""));
    }
    if (errors.length) {
      await page.screenshot({ path: "silence-webgl-smoke-failure.png" });
      throw new Error("Browser errors immediately after BeginGame was reached: " +
        errors.join("\\n") + " Managed trace: " + JSON.stringify(clickDiagnostics.managed));
    }

    stage = "game-startup";
    let gameScreen = null;
    let startChange = 0;
    let consecutiveGameplayFrames = 0;
    for (let i = 0; i < 60; i++) {
      await delay(1000);
      const current = await page.screenshot();
      startChange = changedPixelRatio(titleScreen, current);
      if (startChange >= 0.08) {
        consecutiveGameplayFrames++;
        if (consecutiveGameplayFrames >= 3) {
          gameScreen = current;
          break;
        }
      } else {
        consecutiveGameplayFrames = 0;
      }
      if (errors.length) throw new Error("Browser error during game startup: " + errors.join("\\n"));
    }
    if (!gameScreen) {
      await page.screenshot({ path: "silence-webgl-smoke-failure.png" });
      throw new Error("A stable gameplay screen did not appear within 60 seconds after Start. " +
        "Last full-screen pixel change: " + (startChange * 100).toFixed(2) +
        "%; consecutive changed frames: " + consecutiveGameplayFrames + ".");
    }
    console.log("[WEBGL SMOKE] Stable gameplay screen confirmed across three consecutive frames; screen change " +
      (startChange * 100).toFixed(1) + "%.");
    stage = "movement";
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
    if (typeof page !== "undefined" && page) {
      try {
        await page.screenshot({ path: "silence-webgl-smoke-failure.png", fullPage: false });
        console.error("[WEBGL SMOKE] Failure screenshot saved.");
      } catch (screenshotError) {
        console.error("[WEBGL SMOKE] Failure screenshot could not be saved:", screenshotError.message);
      }
    }
    process.exitCode = 1;
  } finally {
    if (browser) await browser.close();
    server.kill("SIGTERM");
  }
})();
