import assert from "node:assert/strict";
import { isDeepStrictEqual } from "node:util";
import { Script } from "node:vm";
import { crc32, inflateSync } from "node:zlib";

function checkIcon(png, size) {
    assert.equal(png.subarray(0, 8).toString("hex"), "89504e470d0a1a0a", "PNG inválido");
    assert.equal(png.readUInt32BE(16), size);
    assert.equal(png.readUInt32BE(20), size);
    // Los recursos de Voca son RGBA de 8 bits, sin entrelazar ni metadatos.
    assert.deepEqual([...png.subarray(24, 29)], [8, 6, 0, 0, 0]);
    const chunks = [];
    const image = [];
    for (let pos = 8; pos < png.length;) {
        const end = pos + 8 + png.readUInt32BE(pos);
        const type = png.toString("ascii", pos + 4, pos + 8);
        assert.equal(crc32(png.subarray(pos + 4, end)), png.readUInt32BE(end), "CRC de PNG inválido");
        chunks.push(type);
        if (type === "IDAT") image.push(png.subarray(pos + 8, end));
        pos = end + 4;
    }
    assert.match(chunks.join(""), /^IHDR(?:IDAT)+IEND$/);
    const length = size * (1 + 4 * size);
    assert.equal(inflateSync(Buffer.concat(image), { maxOutputLength: length }).length, length);
}

// Traducciones del manifiesto y del botón. Mismas claves en todos los idiomas, sin claves sin usar, sin
// marcadores, enlaces ni marcado. La descripción es también el resumen de la ficha: hasta 132 caracteres.
export function validateLocales(entries, worker) {
    const used = new Set(["extensionDescription", "actionTitle",
        ...[...worker.matchAll(/\btext\(\s*(?:[^)]*?\?\s*)?"(\w+)"(?:\s*:\s*"(\w+)")?\s*\)/g)].flatMap(m => m.slice(1).filter(Boolean))]);
    for (const [name, data] of entries) {
        assert.ok(data && data[0] !== 0xef, "Falta o tiene BOM: " + name);
        const messages = JSON.parse(data.toString("utf8"));
        assert.deepEqual(new Set(Object.keys(messages)), used, "Claves distintas de las que usa la extensión en " + name);
        for (const [key, entry] of Object.entries(messages)) {
            assert.ok(Object.keys(entry).every(k => k === "message" || k === "description"), `${name}: ${key}`);
            const text = entry.message;
            assert.ok(typeof text === "string" && text.trim() === text && text, `${name}: ${key} vacío`);
            assert.ok(!/[$<>]|https?:|www\./i.test(text), `${name}: ${key} con marcadores, marcado o enlaces`);
        }
        assert.ok([...messages.extensionDescription.message].length <= 132, "Descripción de más de 132 caracteres en " + name);
    }
}

// Perfil revisado de Voca. Cualquier permiso, recurso o punto de entrada nuevo exige revisar el perfil.
export function validateStoreFiles(files) {
    const manifest = JSON.parse(files.get("manifest.json"));
    const { version, ...profile } = manifest;
    assert.equal(typeof version, "string");
    assert.match(version, /^(?:0|[1-9]\d{0,4})(?:\.(?:0|[1-9]\d{0,4})){2}$/);
    assert.ok(version !== "0.0.0" && version.split(".").every(n => Number(n) <= 65535));
    const matches = ["https://music.youtube.com/*"];
    const icons = { 16: "icons/16.png", 32: "icons/32.png", 48: "icons/48.png", 128: "icons/128.png" };
    assert.ok(isDeepStrictEqual(profile, {
        manifest_version: 3,
        name: "Voca", short_name: "Voca",
        description: "__MSG_extensionDescription__",
        default_locale: "en",
        minimum_chrome_version: "111",
        permissions: ["nativeMessaging"],
        icons,
        action: { default_title: "__MSG_actionTitle__", default_icon: { 16: icons[16], 32: icons[32] } },
        background: { service_worker: "background.js" },
        options_page: "disclosure.html",
        content_scripts: [
            { matches, js: ["relay.js"], run_at: "document_start" },
            { matches, js: ["youtube-music.js"], world: "MAIN", run_at: "document_idle" }
        ]
    }), "El manifest difiere del perfil aprobado localmente en browser/store.mjs");
    // La página de divulgación y su único script. Sin código en línea ni recursos de otros orígenes.
    const page = manifest.options_page;
    const scripts = [manifest.background.service_worker, ...manifest.content_scripts.flatMap(s => s.js), "disclosure.js"];
    const locales = ["_locales/en/messages.json", "_locales/es/messages.json"];
    assert.deepEqual(new Set(files.keys()), new Set(["manifest.json", page, ...scripts, ...locales, ...Object.values(icons)]));
    validateLocales(locales.map(name => [name, files.get(name)]), files.get(manifest.background.service_worker).toString("utf8"));
    const html = files.get(page).toString("utf8");
    assert.deepEqual([...html.matchAll(/<script\b[^>]*>([\s\S]*?)<\/script>/gi)].map(m => m[0]),
        ['<script src="disclosure.js"></script>'], "La página solo puede cargar disclosure.js");
    assert.ok(!/\son\w+\s*=|javascript:|<(?:iframe|object|embed|form|base|meta\s+http-equiv)\b/i.test(html), "Revisar marcado activo en " + page);
    const legal = ["https://voca.lacasadelplan.com.ar/privacy", "https://voca.lacasadelplan.com.ar/terms"];
    assert.deepEqual([...html.matchAll(/https?:\/\/[^"'\s<>)]+/gi)].map(m => m[0]), legal, "Enlaces externos inesperados en " + page);
    assert.deepEqual([...html.matchAll(/\b(?:src|href)="([^"]+)"/gi)].map(m => m[1]),
        ["icons/32.png", "icons/128.png", ...legal, "disclosure.js"], "Recursos inesperados en " + page);
    for (const [size, name] of Object.entries(icons)) checkIcon(files.get(name), Number(size));
    for (const name of scripts) {
        const code = files.get(name).toString("utf8");
        assert.ok(code.trim(), name);
        new Script(code, { filename: name });
        // Indicadores comunes. Complementan la revisión del código fuente.
        const secret = /-----BEGIN [^\r\n]*PRIVATE KEY-----|\b(?:gh[pousr]_|github_pat_|AKIA|AIza)[\w-]{12,}/i;
        const credential = /(?:password|api[_-]?key|secret|token|authorization)\b["']?\s*[:=]\s*["'`]/i;
        assert.ok(!secret.test(code) && !credential.test(code), "Posible credencial en " + name);
        const dynamic = /\b(?:eval|Function|importScripts|import|fetch|XMLHttpRequest|WebSocket|WebAssembly)\b/;
        const remote = /https?:\/\/|createElement\s*\(\s*["']script/i;
        assert.ok(!dynamic.test(code) && !remote.test(code.replaceAll('"https://music.youtube.com/"', "")),
            "Revisar código dinámico o de red en " + name);
    }
}
