// Ficha de Chrome Web Store (store/): imágenes, textos por idioma y propuesta de privacidad.
import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync } from "node:fs";
import { runInNewContext } from "node:vm";
import { crc32 } from "node:zlib";

const root = new URL("../", import.meta.url);
const read = path => readFileSync(new URL(path, root), "utf8");
const languages = ["en", "es"];
const shots = ["01-letras.png", "02-solo-letra.png", "03-apariencia.png", "04-privacidad.png", "05-divulgacion.png"];
const messages = language => JSON.parse(read(`browser/_locales/${language}/messages.json`));
const listing = language => read(`store/listing/${language}.md`);
const description = language => {
    const blocks = [...listing(language).matchAll(/```text\r?\n([\s\S]*?)\r?\n```/g)];
    assert.equal(blocks.length, 1, `Una sola descripción en ${language}.md`);
    return blocks[0][1];
};

// PNG RGB de 8 bits, sin canal alfa ni transparencia, con CRC válidos.
function png(path) {
    const data = readFileSync(new URL(path, root));
    assert.equal(data.subarray(0, 8).toString("hex"), "89504e470d0a1a0a", path);
    const chunks = [];
    for (let pos = 8; pos < data.length;) {
        const end = pos + 8 + data.readUInt32BE(pos);
        assert.equal(crc32(data.subarray(pos + 4, end)), data.readUInt32BE(end), "CRC en " + path);
        chunks.push(data.toString("ascii", pos + 4, pos + 8));
        pos = end + 4;
    }
    assert.equal(chunks[0], "IHDR");
    assert.equal(chunks.at(-1), "IEND");
    assert.ok(!chunks.includes("tRNS"), "Transparencia en " + path);
    assert.deepEqual([data[24], data[25]], [8, 2], "Se esperaba RGB de 8 bits en " + path);
    return { width: data.readUInt32BE(16), height: data.readUInt32BE(20), data };
}

test("cinco capturas de 1280 x 800 por idioma y mosaicos con el tamaño de la tienda", () => {
    for (const language of languages) {
        assert.deepEqual(readdirSync(new URL(`store/images/${language}/`, root)).sort(), shots);
        for (const name of shots) {
            const { width, height } = png(`store/images/${language}/${name}`);
            assert.deepEqual([width, height], [1280, 800], `${language}/${name}`);
        }
    }
    // Las capturas se localizan: cada idioma tiene las suyas.
    for (const name of shots) assert.notDeepEqual(png(`store/images/en/${name}`).data, png(`store/images/es/${name}`).data, name);
    const promo = png("store/images/promo-440x280.png");
    assert.deepEqual([promo.width, promo.height], [440, 280]);
    const marquee = png("store/images/marquee-1400x560.png");
    assert.deepEqual([marquee.width, marquee.height], [1400, 560]);
});

test("las fichas citan el resumen del paquete, sin otro enlace que el sitio y con la atribución de la marca", () => {
    for (const language of languages) {
        const text = listing(language);
        assert.ok(text.includes("> " + messages(language).extensionDescription.message), `Resumen de ${language}`);
        const body = description(language);
        assert.ok(body.length > 400 && body.length < 4000, `Largo de la descripción en ${language}`);
        assert.ok(body.includes("YouTube Music™"));
        assert.match(body, language === "en"
            ? /YouTube Music is a trademark of Google LLC\. Voca is not affiliated with, or endorsed by, Google or YouTube\./
            : /YouTube Music es una marca comercial de Google LLC\. Voca no está afiliada a Google ni a YouTube, ni cuenta con su respaldo\./);
        // Sin enlaces inventados ni promesas que el proyecto no decidió.
        const hosts = [...body.matchAll(/\b[\w-]+(?:\.[\w-]+)+\.(?:com|net|org|ar|io)\b/g)].map(m => m[0]);
        assert.deepEqual([...new Set(hosts)].sort(), ["music.youtube.com", "voca.lacasadelplan.com.ar"].sort());
        assert.ok(!/https?:\/\//.test(body));
        assert.ok(!/\b(?:free|gratis|gratuit[oa]|official|oficial|best|mejor)\b/i.test(body), "Afirmación no verificada en " + language);
        // Lo que lee la extensión coincide con la pantalla de divulgación.
        assert.ok(body.includes(language === "en"
            ? "video identifier, title, artist, duration, position, speed"
            : "identificador del video, el título, el artista, la duración, la posición, la velocidad"));
    }
    assert.ok(description("en").includes("The Voca Desktop interface is in Spanish."));
});

test("los textos de las capturas son los que dibuja el generador", () => {
    const script = read("store/scripts/Generar-Ficha.ps1");
    for (const language of languages) {
        const block = script.match(new RegExp(`\\b${language} = @\\(([\\s\\S]*?)\\n\\s*\\)`))[1];
        const captions = [...block.matchAll(/'([^']+)'/g)].map(m => m[1]);
        const rows = [...listing(language).matchAll(/^\| `(0\d-[\w-]+\.png)` \| (.+?) \|$/gm)].map(m => [m[1], m[2]]);
        assert.deepEqual(rows.map(r => r[0]), shots);
        assert.deepEqual(rows.map(r => r[1]), captions, `Textos de ${language}`);
    }
    // El generador no descarga herramientas ni toca la carpeta real de Voca.
    assert.ok(!/Invoke-WebRequest|Invoke-RestMethod|Start-BitsTransfer|npx |npm (?:i|install)|playwright install/i.test(script));
    assert.ok(/VOCA_LYRICS_DIRECTORY/.test(script));
});

test("las canciones de demostración son originales de Voca y sin enlaces", () => {
    for (const name of readdirSync(new URL("store/demo/", root))) {
        const lrc = read(`store/demo/${name}`);
        assert.match(lrc, /^\[ar:Voca Demo\]$/m, name);
        assert.match(lrc, /^\[by:Voca · /m, name);
        assert.ok((lrc.match(/^\[\d\d:\d\d\.\d\d\]/gm) || []).length >= 8, name);
        assert.ok(!/https?:|www\./.test(lrc), name);
    }
});

test("la propuesta de privacidad coincide con el paquete y marca la política pendiente", () => {
    const text = read("store/privacy-practices.md");
    const manifest = JSON.parse(read("browser/manifest.json"));
    assert.deepEqual(manifest.permissions, ["nativeMessaging"]);
    assert.equal(manifest.host_permissions, undefined);
    assert.ok(text.includes("**nativeMessaging**"));
    assert.ok(text.includes("`https://music.youtube.com/*`"));
    assert.ok(text.includes("**No, I am not using remote code**"));
    const legal = read("web/src/config/legal.ts");
    assert.ok(text.includes("`https://voca.lacasadelplan.com.ar/privacy`"));
    // Mientras la política sea un borrador, la propuesta y la guía lo marcan como bloqueante.
    if (/privacy: \{\s*approved: false/.test(legal)) {
        assert.ok(text.includes("**Bloqueante.**"));
        assert.ok(read("store/README.md").includes("**Bloqueante:** borrador sin aprobar"));
    }
});

function disclosure(language) {
    const fields = [...read("browser/disclosure.html").matchAll(/data-text="(\w+)"/g)]
        .map(([, text]) => ({ dataset: { text } }));
    const document = {
        documentElement: {},
        querySelectorAll: selector => {
            assert.equal(selector, "[data-text]");
            return fields;
        },
        getElementById: () => ({ addEventListener() {} })
    };
    runInNewContext(read("browser/disclosure.js"), {
        document, navigator: { language },
        chrome: { runtime: { sendMessage: async () => ({ accepted: false, stored: "saved" }) } }
    });
    assert.equal(document.documentElement.lang, language);
    for (const field of fields) assert.ok(field.innerHTML?.trim(), field.dataset.text);
    return fields.map(field => field.innerHTML.replace(/<\/?strong>/g, "")).join(" ");
}

test("la ficha y la divulgación explican las pestañas, la sesión local y las búsquedas opcionales en ambos idiomas", () => {
    for (const language of languages) {
        const spanish = language === "es";
        const summary = messages(language).extensionDescription.message;
        assert.match(summary, spanish ? /Requiere Voca Desktop para Windows/ : /Requires Voca Desktop for Windows/);
        assert.ok(read("docs/chrome-web-store.md").includes(summary));
        const listingText = description(language);
        assert.match(listingText, /Chrome 111/);
        assert.match(listingText, /nativeMessaging/);
        const consent = disclosure(language);
        for (const text of [listingText, consent]) {
            assert.doesNotMatch(text, /ni (?:a )?otras pestañas|or other tabs|reads nothing|no lee nada/i);
            assert.match(text, spanish ? /cada pestaña.*segundo plano/ : /each tab.*background tabs/);
            assert.match(text, spanish ? /una sola sesión por vez/ : /one session at a time/);
            assert.match(text, spanish ? /hasta que aceptes/i : /until you accept/i);
            assert.match(text, spanish ? /retirar tu aceptación/i : /withdraw consent/i);
            assert.match(text, spanish ? /la posición, la velocidad y el estado se quedan en tu PC/i : /position, speed and playback state stay on your PC/i);
            assert.match(text, spanish ? /vienen desactivad[oa]s/ : /off by default/);
            assert.match(text, spanish ? /búsqueda automática/i : /automatic search/i);
            assert.match(text, /LRCLIB/);
            assert.match(text, /Voca Cloud/);
            assert.match(text, spanish ? /catálogo compartido.*otras personas/ : /shared catalog.*other people/);
        }
        const draft = read(`web/src/locales/legal.${language}.ts`);
        assert.match(draft, spanish ? /cada pestaña de music\.youtube\.com, incluso en segundo plano/ : /each music\.youtube\.com tab, including background tabs/);
        assert.match(draft, spanish ? /una sola sesión por vez/ : /one session at a time/);
    }
});

test("las prácticas documentan el tratamiento local sin certificar automáticamente las respuestas del panel", () => {
    const text = read("store/privacy-practices.md");
    for (const category of ["Website content", "Web history"])
        assert.ok(text.includes(`| ${category} | **Marcar**`));
    assert.match(text, /User activity \| \*\*Revisar/);
    assert.match(text, /IndexedDB/);
    assert.match(text, /background tabs/);
    assert.match(text, /shared catalog visible to others/);
    assert.doesNotMatch(text, /marcar las tres|no other site, tab/i);
});

test("la guía permite reproducir la prueba local en ambos idiomas sin omitir alertas de Windows", () => {
    const guide = read("docs/chrome-web-store-review.md");
    const sample = read("examples/prueba.lrc").split(/\r?\n/).slice(1, 4).join("\n");
    assert.equal(guide.replaceAll("\r", "").split(sample).length, 3);
    assert.doesNotMatch(guide, /run anyway|ejecutar de todas formas/i);
    assert.equal(guide.match(/Vincular \.lrc/g)?.length, 2);
});
