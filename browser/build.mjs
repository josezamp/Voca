import { stripTypeScriptTypes } from "node:module";
import { mkdirSync, readFileSync, writeFileSync } from "node:fs";

const source = new URL("./", import.meta.url);
const readText = name => readFileSync(new URL(name, source), "utf8").replaceAll("\r\n", "\n");
const manifest = JSON.parse(readText("manifest.json"));
const store = process.argv[2] === "--store";
if (store) delete manifest.key; // Solo la instalación descomprimida usa la clave de desarrollo.

// Lista cerrada compartida por los dos destinos. Nunca recorrer artifacts/ para armar un paquete.
const files = new Map([
    ["manifest.json", Buffer.from(JSON.stringify(manifest, null, 2) + "\n")],
    ["background.js", Buffer.from(readText("background.js"))],
    ["relay.js", Buffer.from(readText("relay.js"))],
    ["disclosure.html", Buffer.from(readText("disclosure.html"))],
    ["disclosure.js", Buffer.from(readText("disclosure.js"))],
    ["youtube-music.js", Buffer.from(stripTypeScriptTypes(readText("youtube-music.ts")))]
]);
for (const locale of ["en", "es"]) {
    const name = `_locales/${locale}/messages.json`;
    files.set(name, Buffer.from(readText(name)));
}
for (const size of [16, 32, 48, 128]) {
    const name = `icons/${size}.png`;
    files.set(name, readFileSync(new URL(name, source)));
}

if (store) {
    const { validateStoreFiles } = await import("./store.mjs");
    validateStoreFiles(files);
    // Canal ASCII para PowerShell, sin archivos intermedios ni cambios al perfil de desarrollo.
    console.log(JSON.stringify(Array.from(files, ([name, data]) => ({ name, data: data.toString("base64") }))));
} else {
    const target = new URL("../artifacts/extension/", source);
    mkdirSync(new URL("icons/", target), { recursive: true });
    for (const [name, data] of files) writeFileSync(new URL(name, target), data);
}
