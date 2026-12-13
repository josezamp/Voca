import test from "node:test";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { createHash, createPublicKey } from "node:crypto";
import { copyFileSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";

const identity = JSON.parse(readFileSync(new URL("../scripts/chrome-web-store.json", import.meta.url)));
const local = JSON.parse(readFileSync(new URL("../browser/manifest.json", import.meta.url)));

test("la clave pública de Chrome produce el ID del borrador y es distinta de la local", () => {
    const der = Buffer.from(identity.publicKey, "base64");
    const key = createPublicKey({ key: der, type: "spki", format: "der" });
    assert.deepEqual(key.export({ type: "spki", format: "der" }), der);
    const id = createHash("sha256").update(der).digest("hex").slice(0, 32)
        .replace(/./g, digit => String.fromCharCode(97 + parseInt(digit, 16)));
    assert.equal(id, "hjgmcgedhgcahdnnefepliobgclidfif");
    assert.equal(identity.itemId, id);
    assert.notEqual(identity.publicKey, local.key);
});

test("el registro de tienda funciona sin extensión local y deja Edge aparte", {
    skip: process.platform !== "win32"
}, t => {
    const root = mkdtempSync(join(tmpdir(), "voca-chrome-test-"));
    t.after(() => rmSync(root, { recursive: true, force: true }));
    const scripts = join(root, "scripts");
    mkdirSync(scripts);
    const desktop = join(root, "artifacts", "desktop");
    mkdirSync(desktop, { recursive: true });
    writeFileSync(join(desktop, "Voca.exe"), "");
    const register = join(scripts, "Registrar-Voca.ps1");
    copyFileSync(new URL("../scripts/Registrar-Voca.ps1", import.meta.url), register);
    const config = join(scripts, "chrome-web-store.json");
    writeFileSync(config, JSON.stringify(identity));
    const preview = (...args) => execFileSync("powershell.exe",
        ["-NoProfile", "-NonInteractive", "-File", register, "-WhatIf", ...args],
        { encoding: "utf8", stdio: "pipe" });

    const store = preview("-ChromeWebStore");
    assert.ok(store.includes(identity.itemId));
    assert.ok(store.includes("ar.voca.desktop.chrome-store.json"));
    assert.ok(store.includes("Google\\Chrome\\NativeMessagingHosts"));
    assert.ok(!store.includes("Microsoft\\Edge"));
    for (const browser of ["Ambos", "Edge"])
        assert.throws(() => preview("-ChromeWebStore", "-Browser", browser));

    writeFileSync(config, JSON.stringify({ ...identity, publicKey: local.key }));
    assert.throws(() => preview("-ChromeWebStore"), /Item ID/);
    const extension = join(root, "artifacts", "extension");
    mkdirSync(extension);
    writeFileSync(join(extension, "manifest.json"), JSON.stringify(local));
    const dev = preview();
    assert.ok(dev.includes("jpopblnfnakijaigpjeleoibppebpegi"));
    assert.ok(dev.includes("ar.voca.desktop.json"));
    assert.ok(dev.includes("Google\\Chrome\\NativeMessagingHosts"));
    assert.ok(dev.includes("Microsoft\\Edge\\NativeMessagingHosts"));
    assert.ok(!dev.includes(identity.itemId));
});
