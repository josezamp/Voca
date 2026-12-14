import test from "node:test";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { validateStoreFiles } from "../browser/store.mjs";

const build = fileURLToPath(new URL("../browser/build.mjs", import.meta.url));
const output = execFileSync(process.execPath, [build, "--store"], { encoding: "utf8" });
const files = new Map(JSON.parse(output).map(({ name, data }) => [name, Buffer.from(data, "base64")]));
const manifest = JSON.parse(files.get("manifest.json"));

test("el paquete conserva el manifiesto de desarrollo salvo la clave pública", () => {
    const { key, ...local } = JSON.parse(readFileSync(new URL("../browser/manifest.json", import.meta.url)));
    assert.ok(key);
    assert.deepEqual(manifest, local);
    assert.equal(files.size, 12);
    validateStoreFiles(files);
});

test("el perfil de tienda rechaza cambios de identidad, permisos y alcance", () => {
    for (const changes of [
        { manifest_version: 2 }, { version: "0.3.65536" }, { key: "" },
        { permissions: ["nativeMessaging", "tabs"] }, { permissions: ["nativeMessaging", "storage"] },
        { host_permissions: ["<all_urls>"] }, { options_page: "other.html" },
        { content_scripts: [{ ...manifest.content_scripts[0], matches: ["https://*/*"] }, manifest.content_scripts[1]] }
    ]) {
        const changed = new Map(files);
        changed.set("manifest.json", Buffer.from(JSON.stringify({ ...manifest, ...changes })));
        assert.throws(() => validateStoreFiles(changed));
    }
});

test("se rechazan archivos extra, faltantes, iconos incorrectos, código remoto y credenciales", () => {
    const missing = new Map(files);
    missing.delete("relay.js");
    assert.throws(() => validateStoreFiles(missing));
    for (const [name, value] of [
        ["desktop/Voca.exe", ""], ["icons/16.png", files.get("icons/32.png")],
        ["icons/48.png", files.get("icons/48.png").subarray(0, -12)],
        ["background.js", "importScripts('https://example.org/code.js')"],
        ["disclosure.js", "fetch('/x')"],
        ["disclosure.html", files.get("disclosure.html").toString().replace("</main>", '</main><script src="https://example.org/x.js"></script>')],
        ["disclosure.html", files.get("disclosure.html").toString().replace("<main>", "<main onclick=\"x()\">")],
        ["disclosure.html", files.get("disclosure.html").toString().replace("/privacy", "/privacy?next=https://example.org")],
        ["relay.js", "const apiKey = 'test'"], ["youtube-music.js", "const ="]
    ]) {
        const changed = new Map(files);
        changed.set(name, Buffer.from(value));
        assert.throws(() => validateStoreFiles(changed), name);
    }
});

test("las traducciones tienen las mismas claves, las que usa el worker y un resumen de hasta 132 caracteres", () => {
    const en = JSON.parse(files.get("_locales/en/messages.json"));
    const es = JSON.parse(files.get("_locales/es/messages.json"));
    assert.deepEqual(Object.keys(en).sort(), Object.keys(es).sort());
    for (const messages of [en, es]) assert.ok(messages.extensionDescription.message.includes("YouTube Music™"));
    const set = (name, messages) => {
        const changed = new Map(files);
        changed.set(name, Buffer.from(typeof messages === "string" ? messages : JSON.stringify(messages)));
        return changed;
    };
    const { actionReopen, ...partial } = es;
    for (const changed of [
        set("_locales/es/messages.json", partial),
        set("_locales/es/messages.json", { ...es, unused: { message: "x" } }),
        set("_locales/en/messages.json", { ...en, extensionDescription: { message: "x".repeat(133) } }),
        set("_locales/en/messages.json", { ...en, actionTitle: { message: "Open https://example.org" } }),
        set("_locales/en/messages.json", { ...en, actionTitle: { message: "Open $1" } }),
        set("_locales/en/messages.json", String.fromCharCode(0xfeff) + JSON.stringify(en)),
        set("background.js", files.get("background.js").toString() + '\ntext("actionMissing");')
    ]) assert.throws(() => validateStoreFiles(changed));
    const missing = new Map(files);
    missing.delete("_locales/es/messages.json");
    assert.throws(() => validateStoreFiles(missing));
});