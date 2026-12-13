import test from "node:test";
import assert from "node:assert/strict";
import vm from "node:vm";
import { readFileSync } from "node:fs";
import { stripTypeScriptTypes } from "node:module";

const source = name => readFileSync(new URL("../browser/" + name, import.meta.url), "utf8");
const eventHook = () => {
    const listeners = [];
    return { addListener(fn) { listeners.push(fn); }, fire(...args) { return listeners.map(fn => fn(...args)); } };
};
// Los objetos creados dentro de vm pertenecen a otro contexto: se comparan por valor.
const plain = value => value === undefined ? value : JSON.parse(JSON.stringify(value));
const tick = () => new Promise(resolve => setTimeout(resolve, 5));
const acceptedDisclosure = () => new Map([["disclosure", { version: 1, accepted: true }]]);

// IndexedDB mínimo: un único almacén clave-valor, con las devoluciones asincrónicas del real.
function fakeIndexedDb(data = new Map(), broken = false) {
    return { data, open() {
        const request = {};
        queueMicrotask(() => {
            if (broken) { request.onerror?.(); return; }
            const store = { get: key => ({ result: data.get(key) }), put(value, key) { data.set(key, value); return { result: key }; } };
            request.result = { close() {}, transaction() {
                const tx = { objectStore: () => store };
                queueMicrotask(() => tx.oncomplete?.());
                return tx;
            } };
            request.onsuccess?.();
        });
        return request;
    } };
}

// Entorno del service worker con la página de divulgación y pestañas simuladas.
function worker(indexedDB) {
    const connections = eventHook(), click = eventHook(), installed = eventHook(), messages = eventHook();
    const native = [], opened = [], badges = [];
    const chrome = {
        runtime: { id: "voca", onConnect: connections, onInstalled: installed, onMessage: messages,
            getURL: path => "chrome-extension://voca/" + path,
            connectNative() {
                const channel = { frames: [], closed: false, onDisconnect: eventHook(),
                    postMessage(frame) { this.frames.push(frame); }, disconnect() { this.closed = true; } };
                native.push(channel);
                return channel;
            } },
        tabs: { create: tab => opened.push(tab.url) },
        action: { onClicked: click, setBadgeText: ({ text }) => badges.push(text), setTitle() {} }
    };
    vm.runInNewContext(source("background.js"), { chrome, performance, indexedDB });
    const tab = (url = "https://music.youtube.com/") => {
        const port = { name: "youtube-music", sender: { frameId: 0, url }, received: [],
            onMessage: eventHook(), onDisconnect: eventHook(), postMessage(message) { this.received.push(message); } };
        connections.fire(port);
        return port;
    };
    // Mensaje de la página de divulgación (u otro remitente) al worker.
    const page = (message, sender = { id: "voca", url: "chrome-extension://voca/disclosure.html" }) =>
        new Promise(resolve => {
            if (messages.fire(message, sender, resolve)[0] !== true) resolve(undefined);
        });
    return { click, installed, native, opened, badges, tab, page };
}
const frame = (id, state) => ({ id, state, title: "t", artist: "a", positionMs: 1, rate: 1 });

test("YouTube Music sigue tiempo, pausa, búfer, navegación y cambio de reproductor", () => {
    class Media {}
    const media = Object.assign(new Media(), {
        readyState: 4, currentTime: 0, playbackRate: 1, paused: false, duration: 200
    });
    const document = new EventTarget();
    let id = "aaaaaaaaaaa", activeMedia = media, ad = false;
    const player = {
        querySelector: () => activeMedia, getVideoData: () => ({ video_id: id, title: id, author: "Voca" }),
        matches: () => ad
    };
    document.querySelector = () => player;
    let sample, timers = 0, cleared = 0, ready = 0;
    const frames = [];
    document.addEventListener("voca-playback", event => frames.push(JSON.parse(event.detail)));
    document.addEventListener("voca-ready", () => ready++);
    vm.runInNewContext(stripTypeScriptTypes(source("youtube-music.ts")), {
        document, window: { setInterval: fn => { sample = fn; timers++; return timers; }, clearInterval: () => { cleared++; } },
        HTMLMediaElement: Media,
        CustomEvent, Event, URL, performance, navigator: {}, location: { origin: "https://music.youtube.com" }
    });
    const last = () => frames.at(-1);
    const fire = type => document.dispatchEvent(new Event(type));
    // Sin el pedido de la extensión (que llega solo tras aceptar la divulgación) no se lee el reproductor.
    fire("playing");
    fire("timeupdate");
    assert.deepEqual([frames.length, timers, ready], [0, 0, 1]);
    fire("voca-request-state");
    assert.equal(timers, 1);
    assert.equal(last().id, id);
    assert.equal(last().durationSeconds, 200);
    media.currentTime = 10;
    media.paused = true;
    fire("pause");
    assert.deepEqual([last().state, last().positionMs], ["paused", 10000]);
    media.currentTime = 3;
    fire("seeked");
    assert.deepEqual([last().state, last().positionMs], ["paused", 3000]);
    media.paused = false;
    media.playbackRate = 1.5;
    fire("playing");
    assert.equal(last().rate, 1.5);
    fire("waiting");
    assert.equal(last().state, "waiting");
    fire("playing");
    assert.equal(last().state, "playing");
    id = "bbbbbbbbbbb";
    activeMedia = Object.assign(new Media(), { ...media, currentTime: 0 });
    sample();
    assert.deepEqual([last().id, last().positionMs], [id, 0]);
    // Reproducción continua: el elemento de audio acumula tiempo y el reproductor informa el del tema.
    activeMedia.currentTime = 650;
    activeMedia.duration = 900;
    player.getCurrentTime = () => 12.5;
    player.getDuration = () => 221;
    sample();
    assert.deepEqual([last().positionMs, last().durationSeconds], [12500, 221]);
    player.getCurrentTime = () => NaN;
    player.getDuration = () => 0;
    sample();
    assert.deepEqual([last().positionMs, last().durationSeconds], [650000, 900]);
    delete player.getCurrentTime;
    delete player.getDuration;
    activeMedia.currentTime = 0;
    activeMedia.duration = 200;
    ad = true;
    sample();
    assert.deepEqual(last(), { state: "idle" });
    ad = false;
    activeMedia.ended = true;
    fire("ended");
    assert.deepEqual(last(), { state: "idle" });
    activeMedia.ended = false;
    id = "";
    sample();
    assert.deepEqual(last(), { state: "idle" });
    // Retirar la aceptación detiene la lectura hasta un nuevo pedido.
    id = "ccccccccccc";
    fire("voca-stop");
    const count = frames.length;
    fire("playing");
    sample();
    assert.deepEqual([frames.length, cleared], [count, 1]);
    fire("voca-request-state");
    assert.deepEqual([last().id, timers], [id, 2]);
});

test("el relay solo reenvía datos del reproductor con autorización de la extensión", () => {
    const document = new EventTarget(), window = new EventTarget();
    const seen = [];
    for (const type of ["voca-request-state", "voca-stop"]) document.addEventListener(type, () => seen.push(type));
    const port = { sent: [], onDisconnect: eventHook(), onMessage: eventHook(), postMessage(data) { this.sent.push(data); }, disconnect() {} };
    vm.runInNewContext(source("relay.js"), {
        document, window, Event, setTimeout, clearTimeout,
        chrome: { runtime: { id: "voca", connect: () => port } }
    });
    const playback = id => document.dispatchEvent(new CustomEvent("voca-playback", { detail: JSON.stringify({ id }) }));
    playback("antes");
    document.dispatchEvent(new Event("voca-ready"));
    assert.deepEqual([seen, port.sent], [[], []]);
    port.onMessage.fire("snapshot");
    playback("despues");
    document.dispatchEvent(new Event("voca-ready"));
    assert.deepEqual(seen, ["voca-request-state", "voca-request-state"]);
    assert.deepEqual(plain(port.sent), [{ id: "despues" }]);
    port.onMessage.fire("stop");
    playback("retirado");
    document.dispatchEvent(new Event("voca-ready"));
    assert.deepEqual(seen.at(-1), "voca-stop");
    assert.equal(port.sent.length, 1);
});

test("el worker elige una pestaña, recupera la anterior y permite reabrir la ventana", async () => {
    const { click, native, tab, opened } = worker(fakeIndexedDb(acceptedDisclosure()));
    const a = tab(), b = tab();
    await tick();
    assert.deepEqual([a.received, b.received, opened], [["snapshot"], ["snapshot"], []]);
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    b.onMessage.fire(frame("bbbbbbbbbbb", "playing"));
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    const last = () => native.at(-1).frames.at(-1);
    assert.equal(last().id, "bbbbbbbbbbb");
    b.onDisconnect.fire();
    assert.equal(last().id, "aaaaaaaaaaa");
    a.onMessage.fire(frame("aaaaaaaaaaa", "paused"));
    assert.equal(last().state, "paused");
    native[0].onDisconnect.fire();
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    assert.equal(native.length, 1);
    click.fire();
    await tick();
    assert.equal(native.length, 2);
    assert.equal(last().id, "aaaaaaaaaaa");
    a.onDisconnect.fire();
    assert.equal(last().state, "idle");
});

test("sin aceptar la divulgación no se lee el reproductor ni se abre Voca Desktop", async () => {
    const db = fakeIndexedDb();
    const { click, installed, native, opened, badges, tab, page } = worker(db);
    const a = tab();
    installed.fire({ reason: "install" });
    await tick();
    const url = "chrome-extension://voca/disclosure.html";
    assert.deepEqual([a.received, opened, badges.at(-1)], [[], [url], "!"]);
    // Un mensaje que llegue igual desde la pestaña se descarta.
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    click.fire();
    await tick();
    assert.deepEqual([native.length, opened], [0, [url, url]]);
    assert.deepEqual(plain(await page({ type: "voca-disclosure-status" })), { accepted: false });

    // Solo la página de divulgación de la extensión puede decidir.
    const decision = { type: "voca-disclosure-decision", accepted: true };
    assert.equal(await page(decision, { id: "otra", url }), undefined);
    assert.equal(await page(decision, { id: "voca", url: "https://music.youtube.com/" }), undefined);
    assert.equal(await page({ type: "voca-disclosure-decision", accepted: "yes" }), undefined);
    assert.equal(await page({ type: "otro" }), undefined);
    await tick();
    assert.deepEqual([a.received, db.data.size], [[], 0]);

    // Rechazar deja constancia y no habilita nada.
    assert.deepEqual(plain(await page({ type: "voca-disclosure-decision", accepted: false })), { accepted: false });
    assert.equal(db.data.get("disclosure").accepted, false);
    assert.deepEqual([a.received, native.length], [["stop"], 0]);

    // Aceptar habilita en el acto las pestañas abiertas, sin recargarlas.
    assert.deepEqual(plain(await page(decision)), { accepted: true });
    const saved = db.data.get("disclosure");
    assert.deepEqual([saved.version, saved.accepted, typeof saved.at, badges.at(-1)], [1, true, "string", ""]);
    assert.deepEqual(a.received, ["stop", "snapshot"]);
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    assert.equal(native.at(-1).frames.at(-1).id, "aaaaaaaaaaa");
    const b = tab();
    await tick();
    assert.deepEqual(b.received, ["snapshot"]);

    // Retirar la aceptación detiene las pestañas y deja a Voca Desktop sin pista.
    assert.deepEqual(plain(await page({ type: "voca-disclosure-decision", accepted: false })), { accepted: false });
    assert.deepEqual([a.received.at(-1), b.received.at(-1), badges.at(-1)], ["stop", "stop", "!"]);
    assert.deepEqual([native[0].frames.at(-1).state, native[0].closed], ["idle", true]);
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    click.fire();
    await tick();
    assert.deepEqual([native.length, opened.length], [1, 3]);
});

test("una aceptación ilegible, de otra versión o rechazada no habilita la lectura", async () => {
    for (const db of [
        fakeIndexedDb(new Map(), true),
        fakeIndexedDb(new Map([["disclosure", { version: 0, accepted: true }]])),
        fakeIndexedDb(new Map([["disclosure", { version: 1, accepted: false }]])),
        fakeIndexedDb(new Map([["disclosure", { version: 1, accepted: "true" }]])),
        { open() { throw new Error("bloqueado"); } }
    ]) {
        const { native, tab, installed, opened } = worker(db);
        const a = tab();
        installed.fire({ reason: "update" });
        await tick();
        a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
        assert.deepEqual([a.received, native.length, opened.length], [[], 0, 1]);
    }
});
