import { stripTypeScriptTypes } from "node:module";
import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
const source = new URL("./", import.meta.url);
const target = new URL("../artifacts/extension/", source);
mkdirSync(target, { recursive: true });
for (const file of ["manifest.json", "background.js", "relay.js"]) {
    copyFileSync(new URL(file, source), new URL(file, target));
}
const ts = readFileSync(new URL("youtube-music.ts", source), "utf8");
writeFileSync(new URL("youtube-music.js", target), stripTypeScriptTypes(ts));
