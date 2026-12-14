// Carga el paquete de tienda en un Chromium aislado (perfil temporal, sin red propia de Voca) y captura la pantalla
// de divulgación que la extensión abre al instalarse. También verifica, en el navegador real, que los textos del
// manifiesto y del botón salen de _locales en el idioma pedido.
// Uso: node capturar-divulgacion.mjs <chrome.exe> <carpeta de la extensión> <es|en> <salida.png>
import { spawn } from "node:child_process";
import { mkdtempSync, readFileSync, rmSync, writeFileSync, existsSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";

const [chrome, extension, language, output] = process.argv.slice(2);
if (!chrome || !extension || !["es", "en"].includes(language) || !output) {
    console.error("Uso: node capturar-divulgacion.mjs <chrome.exe> <extensión> <es|en> <salida.png>");
    process.exit(2);
}
const expected = JSON.parse(readFileSync(join(extension, "_locales", language, "messages.json"), "utf8"));
const profile = mkdtempSync(join(tmpdir(), "voca-store-"));
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const browser = spawn(chrome, [
    "--headless=new", `--user-data-dir=${profile}`, "--remote-debugging-port=0", "--no-first-run",
    "--no-default-browser-check", "--disable-sync", "--disable-background-networking", "--disable-component-update",
    "--disable-default-apps", "--disable-features=Translate,OptimizationHints,MediaRouter",
    `--lang=${language}`, `--accept-lang=${language}`, `--load-extension=${extension}`,
    `--disable-extensions-except=${extension}`, "--window-size=1280,900", "about:blank"
], { stdio: "ignore", env: { ...process.env, LANGUAGE: language } });

async function until(what, read, seconds = 20) {
    const end = Date.now() + seconds * 1000;
    while (Date.now() < end) {
        const value = await read().catch(() => undefined);
        if (value) return value;
        await sleep(150);
    }
    throw new Error("Tiempo agotado esperando " + what);
}

function session(url) {
    const socket = new WebSocket(url);
    let id = 0;
    const pending = new Map();
    socket.onmessage = event => {
        const message = JSON.parse(event.data);
        const waiting = pending.get(message.id);
        if (!waiting) return;
        pending.delete(message.id);
        if (message.error) waiting.reject(new Error(message.error.message));
        else waiting.resolve(message.result);
    };
    const opened = new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
    return {
        async send(method, params = {}) {
            await opened;
            const n = ++id;
            socket.send(JSON.stringify({ id: n, method, params }));
            return new Promise((resolve, reject) => pending.set(n, { resolve, reject }));
        },
        close: () => socket.close()
    };
}

async function evaluate(target, expression) {
    const result = await target.send("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true });
    if (result.exceptionDetails) throw new Error(result.exceptionDetails.text);
    return result.result.value;
}

try {
    const port = await until("DevToolsActivePort", async () => {
        const file = join(profile, "DevToolsActivePort");
        return existsSync(file) && readFileSync(file, "utf8").split("\n")[0].trim();
    });
    const list = () => fetch(`http://127.0.0.1:${port}/json/list`).then(r => r.json());
    // Chromium trae extensiones internas: la de Voca es la que abre su propia disclosure.html.
    const page = await until("la pantalla de divulgación", async () =>
        (await list()).find(t => t.type === "page" && /^chrome-extension:\/\/[a-p]{32}\/disclosure\.html$/.test(t.url)));
    const base = page.url.replace(/disclosure\.html$/, "");
    const worker = await until("el service worker", async () =>
        (await list()).find(t => t.type === "service_worker" && t.url === base + "background.js"));
    const sw = session(worker.webSocketDebuggerUrl);
    const seen = await evaluate(sw, `(async () => ({
        ui: chrome.i18n.getUILanguage(),
        description: chrome.i18n.getMessage("extensionDescription"),
        title: await chrome.action.getTitle({})
    }))()`);
    sw.close();
    if (!seen.ui.toLowerCase().startsWith(language)) throw new Error("Idioma del navegador inesperado: " + seen.ui);
    if (seen.description !== expected.extensionDescription.message) throw new Error("Descripción no localizada: " + seen.description);
    // Sin aceptación el botón pide aceptar: el título visible es el de actionPending, ya traducido.
    if (seen.title !== expected.actionPending.message) throw new Error("Título del botón no localizado: " + seen.title);

    const tab = session(page.webSocketDebuggerUrl);
    await tab.send("Emulation.setDeviceMetricsOverride", { width: 760, height: 900, deviceScaleFactor: 2, mobile: false });
    await until("los textos y el estado", () => evaluate(tab, `document.readyState === "complete" &&
        document.documentElement.lang === "${language}" && document.querySelector("#accept").textContent.length > 0 &&
        document.fonts.status === "loaded"`));
    await sleep(400);
    const box = await evaluate(tab, `(() => { const r = document.querySelector("main").getBoundingClientRect();
        return { x: r.x, y: r.y, width: r.width, height: r.height }; })()`);
    const shot = await tab.send("Page.captureScreenshot", {
        format: "png", captureBeyondViewport: true, clip: { ...box, scale: 1 }
    });
    tab.close();
    writeFileSync(output, Buffer.from(shot.data, "base64"));
    console.log(JSON.stringify({ language, ...seen, width: box.width, height: box.height }));
} catch (error) {
    console.error(error.message);
    process.exitCode = 1;
} finally {
    browser.kill();
    await sleep(500);
    rmSync(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 200 });
}
process.exit();
