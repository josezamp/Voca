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
    assert.equal(files.size, 8);
    validateStoreFiles(files);
});

test("el perfil de tienda rechaza cambios de identidad, permisos y alcance", () => {
    for (const changes of [
        { manifest_version: 2 }, { version: "0.3.65536" }, { key: "" },
        { permissions: ["nativeMessaging", "tabs"] }, { host_permissions: ["<all_urls>"] },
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
        ["relay.js", "const apiKey = 'test'"], ["youtube-music.js", "const ="]
    ]) {
        const changed = new Map(files);
        changed.set(name, Buffer.from(value));
        assert.throws(() => validateStoreFiles(changed), name);
    }
});
