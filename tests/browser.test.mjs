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
const acceptedDisclosure = () => new Map([["disclosure", { version: 1, accepted: true, at: "2026-12-13T12:00:00.000Z" }]]);

// IndexedDB mínimo: un único almacén clave-valor, con las devoluciones asincrónicas del real y fallas a pedido.
// fail.throws: abrir lanza. fail.open: la apertura falla. fail.read / write / remove: la transacción aborta.
// fail.lost: la escritura «termina bien» pero no queda guardada. fail.drop: no se puede borrar la base.
function fakeIndexedDb(data = new Map(), fail = {}) {
    const later = fn => queueMicrotask(fn);
    return { data, fail, writes: 0, drops: 0,
        open() {
            if (fail.throws) throw new Error("bloqueado");
            const request = {};
            later(() => {
                if (fail.open) { request.error = new Error("open"); request.onerror?.(); return; }
                request.result = { objectStoreNames: { contains: () => true }, close() {}, transaction: () => {
                    const tx = {};
                    let aborted = false;
                    const store = {
                        get: key => { aborted ||= Boolean(fail.read); return { result: fail.read ? undefined : data.get(key) }; },
                        put: (value, key) => {
                            aborted ||= Boolean(fail.write);
                            if (!fail.write && !fail.lost) { data.set(key, structuredClone(value)); this.writes++; }
                            return { result: key };
                        },
                        delete: key => { aborted ||= Boolean(fail.remove); if (!fail.remove) data.delete(key); return { result: undefined }; }
                    };
                    tx.objectStore = () => store;
                    later(() => { if (aborted) { tx.error = new Error("abort"); tx.onabort?.(); } else tx.oncomplete?.(); });
                    return tx;
                } };
                request.onsuccess?.();
            });
            return request;
        },
        deleteDatabase() {
            const request = {};
            later(() => {
                if (fail.drop) { request.error = new Error("drop"); request.onerror?.(); return; }
                data.clear();
                this.drops++;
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
        i18n: { getMessage: key => key },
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
            if (messages.fire(message, sender, value => resolve(plain(value)))[0] !== true) resolve(undefined);
        });
    const decide = accepted => page({ type: "voca-disclosure-decision", accepted });
    const status = () => page({ type: "voca-disclosure-status" });
    const sent = () => native.flatMap(channel => channel.frames);
    return { click, installed, native, opened, badges, tab, page, decide, status, sent };
}
const frame = (id, state) => ({ id, state, title: "t", artist: "a", positionMs: 1, rate: 1 });

// Una pestaña de YouTube Music: el relay aislado, la sonda del mundo principal y un reproductor simulado.
// Los temporizadores no corren solos: la prueba decide cuándo pasa el tiempo y cuándo se reintenta la conexión.
function musicPage({ probe = true } = {}) {
    class Media {}
    const document = new EventTarget(), window = new EventTarget();
    const state = { id: "aaaaaaaaaaa", ad: false,
        media: Object.assign(new Media(), { readyState: 4, currentTime: 0, playbackRate: 1, paused: false, duration: 200 }) };
    const player = {
        querySelector: () => state.media, matches: () => state.ad,
        getVideoData: () => ({ video_id: state.id, title: state.id, author: "Voca" })
    };
    document.querySelector = () => player;
    const intervals = new Map(), reconnects = [], ports = [];
    let handle = 0;
    const runtime = { id: "voca", connect() {
        const port = { sent: [], closed: false, onDisconnect: eventHook(), onMessage: eventHook(),
            postMessage(data) { if (this.broken) throw new Error("cerrado"); this.sent.push(plain(data)); }, disconnect() { this.closed = true; } };
        ports.push(port);
        return port;
    } };
    const probed = [];
    document.addEventListener("voca-probe", () => probed.push("pedido"));
    vm.runInNewContext(source("relay.js"), {
        document, window, Event, CustomEvent, URL, performance, HTMLMediaElement: Media,
        location: { origin: "https://music.youtube.com" }, chrome: { runtime },
        setInterval: fn => { intervals.set(++handle, fn); return handle; }, clearInterval: id => intervals.delete(id),
        setTimeout: fn => { reconnects.push(fn); return ++handle; }, clearTimeout() { reconnects.length = 0; }
    });
    if (probe) vm.runInNewContext(stripTypeScriptTypes(source("youtube-music.ts")), { document, CustomEvent, navigator: {} });
    return { document, window, state, player, Media, runtime, ports, intervals, probed,
        port: () => ports.at(-1),
        sent: () => ports.flatMap(port => port.sent),
        last: () => ports.flatMap(port => port.sent).at(-1),
        fire: type => document.dispatchEvent(new Event(type)),
        tick: () => { for (const fn of [...intervals.values()]) fn(); },
        reconnect: () => { for (const fn of reconnects.splice(0)) fn(); } };
}

test("YouTube Music sigue tiempo, pausa, búfer, navegación y cambio de reproductor", () => {
    const { state, player, Media, intervals, port, sent, last, fire, tick } = musicPage();
    const media = state.media;
    // Sin el pedido de la extensión (que llega solo tras aceptar la divulgación) no se lee el reproductor.
    fire("playing");
    fire("timeupdate");
    assert.deepEqual([sent().length, intervals.size], [0, 0]);
    port().onMessage.fire("snapshot");
    assert.equal(intervals.size, 1);
    assert.equal(last().id, state.id);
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
    state.id = "bbbbbbbbbbb";
    state.media = Object.assign(new Media(), { ...media, currentTime: 0 });
    tick();
    assert.deepEqual([last().id, last().positionMs], [state.id, 0]);
    // Reproducción continua: el elemento de audio acumula tiempo y el reproductor informa el del tema.
    state.media.currentTime = 650;
    state.media.duration = 900;
    player.getCurrentTime = () => 12.5;
    player.getDuration = () => 221;
    tick();
    assert.deepEqual([last().positionMs, last().durationSeconds], [12500, 221]);
    player.getCurrentTime = () => NaN;
    player.getDuration = () => 0;
    tick();
    assert.deepEqual([last().positionMs, last().durationSeconds], [650000, 900]);
    delete player.getCurrentTime;
    delete player.getDuration;
    // Sin ID en los datos del reproductor se usa el de su enlace; en vivo no se informa.
    const data = player.getVideoData;
    player.getVideoData = () => ({ title: "Enlace", author: "Voca" });
    player.getVideoUrl = () => "https://music.youtube.com/watch?v=ddddddddddd&list=x";
    tick();
    assert.deepEqual([last().id, last().title], ["ddddddddddd", "Enlace"]);
    player.getVideoData = () => ({ video_id: state.id, isLive: true });
    tick();
    assert.deepEqual(last(), { state: "idle" });
    player.getVideoData = data;
    delete player.getVideoUrl;
    tick();
    assert.equal(last().id, state.id);
    state.media.currentTime = 0;
    state.media.duration = 200;
    state.ad = true;
    tick();
    assert.deepEqual(last(), { state: "idle" });
    state.ad = false;
    state.media.ended = true;
    fire("ended");
    assert.deepEqual(last(), { state: "idle" });
    state.media.ended = false;
    state.id = "";
    tick();
    assert.deepEqual(last(), { state: "idle" });
    // Retirar la aceptación detiene la lectura hasta un nuevo pedido.
    state.id = "ccccccccccc";
    port().onMessage.fire("stop");
    const count = sent().length;
    fire("playing");
    tick();
    assert.deepEqual([sent().length, intervals.size], [count, 0]);
    port().onMessage.fire("snapshot");
    assert.deepEqual([last().id, intervals.size], [state.id, 1]);
});

test("sin la sonda del mundo principal el relay informa «en espera» y no inventa datos", () => {
    const { port, last, fire } = musicPage({ probe: false });
    port().onMessage.fire("snapshot");
    fire("playing");
    assert.deepEqual(last(), { state: "idle" });
});

test("el relay solo lee con autorización de la conexión actual y acepta únicamente mensajes conocidos", () => {
    const { ports, port, sent, intervals, probed, fire, tick } = musicPage();
    fire("playing");
    tick();
    assert.deepEqual([sent(), intervals.size, probed], [[], 0, []]);
    // Un mensaje inesperado nunca activa la lectura.
    for (const message of ["start", "allow", true, 1, null, { type: "snapshot" }, ["snapshot"], "SNAPSHOT", ""]) {
        port().onMessage.fire(message);
        fire("playing");
    }
    assert.deepEqual([sent(), intervals.size, probed], [[], 0, []]);
    port().onMessage.fire("snapshot");
    assert.deepEqual([sent().length, intervals.size], [1, 1]);
    // Tampoco la detiene ni la altera.
    port().onMessage.fire("otro");
    assert.equal(intervals.size, 1);
    port().onMessage.fire("stop");
    fire("playing");
    tick();
    assert.deepEqual([sent().length, intervals.size, ports.length], [1, 0, 1]);
});

test("una desconexión detiene la lectura y la conexión nueva tiene que volver a autorizarla", () => {
    const { ports, port, sent, intervals, probed, state, fire, tick, reconnect, window, runtime } = musicPage();
    const first = port();
    first.onMessage.fire("snapshot");
    assert.deepEqual([sent().length, intervals.size], [1, 1]);
    // El service worker se suspendió o se reinició: el puerto se cierra.
    first.onDisconnect.fire();
    const read = probed.length;
    state.media.currentTime = 50;
    fire("playing");
    fire("timeupdate");
    tick();
    assert.deepEqual([sent().length, intervals.size, probed.length], [1, 0, read]);
    // Reconecta, pero la autorización anterior no vale: espera un nuevo pedido del worker.
    reconnect();
    assert.equal(ports.length, 2);
    fire("playing");
    tick();
    assert.deepEqual([sent().length, intervals.size, probed.length], [1, 0, read]);
    // Un mensaje tardío de la conexión vieja no activa nada.
    first.onMessage.fire("snapshot");
    assert.deepEqual([sent().length, intervals.size], [1, 0]);
    port().onMessage.fire("snapshot");
    assert.deepEqual([port().sent.length, intervals.size], [1, 1]);

    // El puerto deja de aceptar mensajes (worker caído): se deja de leer.
    port().broken = true;
    state.media.currentTime = 60;
    fire("seeked");
    assert.equal(intervals.size, 0);

    // Salir de la página (o guardarla en caché) corta todo; al volver hay que autorizar de nuevo.
    port().broken = false;
    port().onMessage.fire("snapshot");
    window.dispatchEvent(new Event("pagehide"));
    assert.deepEqual([intervals.size, port().closed], [0, true]);
    window.dispatchEvent(new Event("pageshow"));
    assert.equal(ports.length, 3);
    fire("playing");
    assert.deepEqual([port().sent.length, intervals.size], [0, 0]);

    // La extensión se recargó o se desinstaló: el script queda huérfano y no vuelve a leer ni a conectarse.
    port().onMessage.fire("snapshot");
    assert.equal(intervals.size, 1);
    runtime.id = undefined;
    const before = probed.length;
    fire("playing");
    tick();
    port().onDisconnect.fire();
    reconnect();
    assert.deepEqual([intervals.size, probed.length, ports.length], [0, before, 3]);
});

test("los eventos DOM emitidos por la página no activan la lectura ni llegan a la extensión", () => {
    const { document, port, sent, intervals, probed, state, fire, tick } = musicPage();
    const replies = [];
    document.addEventListener("voca-probe-result", event => replies.push(JSON.parse(event.detail)));
    const forged = JSON.stringify({ id: "zzzzzzzzzzz", title: "Falso", author: "Página", time: 1, duration: 2 });
    const playback = JSON.stringify(frame("zzzzzzzzzzz", "playing"));
    const emit = () => {
        // Los eventos del protocolo anterior y los del actual, como los emitiría la página.
        for (const type of ["voca-request-state", "voca-ready", "voca-stop"]) fire(type);
        document.dispatchEvent(new CustomEvent("voca-playback", { detail: playback }));
        document.dispatchEvent(new CustomEvent("voca-probe-result", { detail: forged }));
        fire("voca-probe");
        fire("playing");
        fire("timeupdate");
    };
    emit();
    tick();
    // La sonda le responde a la página con datos que la página ya tiene; el relay no lee ni envía nada.
    assert.deepEqual([sent(), intervals.size, probed.length, replies.at(-1).id], [[], 0, 1, state.id]);

    // Con autorización, una respuesta falsa emitida fuera del pedido del relay se descarta.
    port().onMessage.fire("snapshot");
    document.dispatchEvent(new CustomEvent("voca-probe-result", { detail: forged }));
    document.dispatchEvent(new CustomEvent("voca-playback", { detail: playback }));
    tick();
    assert.ok(sent().length > 0 && sent().every(item => item.id === state.id));

    // Después del retiro la página no puede reiniciar la lectura.
    port().onMessage.fire("stop");
    const count = sent().length, asked = probed.length;
    emit();
    tick();
    assert.deepEqual([sent().length, intervals.size, probed.length], [count, 0, asked + 1]);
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
    const { click, installed, native, opened, badges, tab, page, decide, status } = worker(db);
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
    assert.deepEqual(await status(), { accepted: false, stored: "saved" });

    // Solo la página de divulgación de la extensión puede decidir.
    const decision = { type: "voca-disclosure-decision", accepted: true };
    assert.equal(await page(decision, { id: "otra", url }), undefined);
    assert.equal(await page(decision, { id: "voca", url: "https://music.youtube.com/" }), undefined);
    assert.equal(await page({ type: "voca-disclosure-decision", accepted: "yes" }), undefined);
    assert.equal(await page({ type: "otro" }), undefined);
    await tick();
    assert.deepEqual([a.received, db.data.size], [[], 0]);

    // Rechazar deja constancia y no habilita nada.
    assert.deepEqual(await decide(false), { accepted: false, stored: "saved" });
    assert.equal(db.data.get("disclosure").accepted, false);
    assert.deepEqual([a.received, native.length], [["stop"], 0]);

    // Aceptar habilita en el acto las pestañas abiertas, sin recargarlas.
    assert.deepEqual(await decide(true), { accepted: true, stored: "saved" });
    const saved = db.data.get("disclosure");
    assert.deepEqual([saved.version, saved.accepted, typeof saved.at, badges.at(-1)], [1, true, "string", ""]);
    assert.deepEqual(a.received, ["stop", "snapshot"]);
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    assert.equal(native.at(-1).frames.at(-1).id, "aaaaaaaaaaa");
    const b = tab();
    await tick();
    assert.deepEqual(b.received, ["snapshot"]);

    // Retirar la aceptación detiene las pestañas y deja a Voca Desktop sin pista.
    assert.deepEqual(await decide(false), { accepted: false, stored: "saved" });
    assert.deepEqual([a.received.at(-1), b.received.at(-1), badges.at(-1)], ["stop", "stop", "!"]);
    assert.deepEqual([native[0].frames.at(-1).state, native[0].closed], ["idle", true]);
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    click.fire();
    await tick();
    assert.deepEqual([native.length, opened.length], [1, 3]);
});

test("una aceptación ilegible, mal formada, de otra versión o rechazada no habilita la lectura", async () => {
    const at = "2026-12-13T12:00:00.000Z";
    for (const db of [
        fakeIndexedDb(new Map(), { open: true }),
        fakeIndexedDb(acceptedDisclosure(), { read: true }),
        fakeIndexedDb(new Map(), { throws: true }),
        ...[
            { version: 0, accepted: true, at }, { version: 2, accepted: true, at }, { version: "1", accepted: true, at },
            { version: 1.5, accepted: true, at }, { version: 1, accepted: false, at }, { version: 1, accepted: "true", at },
            { version: 1, accepted: 1, at }, { version: 1, accepted: true }, { version: 1, accepted: true, at: "ayer" },
            { accepted: true, at }, [1, true, at], "aceptado", true, null
        ].map(record => fakeIndexedDb(new Map([["disclosure", record]])))
    ]) {
        const { native, tab, installed, opened, click } = worker(db);
        const a = tab();
        installed.fire({ reason: "update" });
        await tick();
        a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
        click.fire();
        await tick();
        assert.deepEqual([a.received, native.length, opened.length], [[], 0, 2], JSON.stringify(db.data.get("disclosure") ?? db.fail));
    }
});

test("una falla al leer el almacenamiento deja la extensión inactiva y permite aceptar de nuevo", async () => {
    const db = fakeIndexedDb(acceptedDisclosure(), { read: true });
    const { native, tab, status, decide } = worker(db);
    const a = tab();
    await tick();
    assert.deepEqual([await status(), a.received, native.length], [{ accepted: false, stored: "failed" }, [], 0]);
    db.fail.read = false;
    assert.deepEqual(await decide(true), { accepted: true, stored: "saved" });
    assert.deepEqual(a.received, ["snapshot"]);
});

test("si no se puede guardar la aceptación la extensión sigue inactiva", async () => {
    for (const fail of [{ write: true }, { lost: true }, { write: true, drop: true, remove: true }, { open: true }]) {
        const db = fakeIndexedDb(new Map(), {});
        const { native, tab, badges, decide, status, click, opened } = worker(db);
        const a = tab();
        await tick();
        Object.assign(db.fail, fail);
        const reply = await decide(true);
        assert.equal(reply.accepted, false, JSON.stringify(fail));
        assert.notEqual(reply.stored, "saved");
        a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
        click.fire();
        await tick();
        assert.deepEqual([a.received, native.length, badges.at(-1), db.data.size, opened.length], [[], 0, "!", 0, 1]);
        assert.equal((await status()).accepted, false);
        // Un worker nuevo (reinicio) tampoco encuentra nada aceptado.
        for (const key of Object.keys(db.fail)) delete db.fail[key];
        const again = worker(db);
        const b = again.tab();
        await tick();
        assert.deepEqual(b.received, []);
        // Con el almacenamiento otra vez disponible, aceptar funciona.
        assert.deepEqual(await decide(true), { accepted: true, stored: "saved" });
        assert.deepEqual(a.received, ["snapshot"]);
    }
});

test("una base dañada se descarta y la aceptación se guarda en una nueva", async () => {
    const db = fakeIndexedDb(new Map([["disclosure", "basura"]]), {});
    const { tab, decide } = worker(db);
    const a = tab();
    await tick();
    // La primera escritura falla; al descartar la base el almacenamiento vuelve a responder.
    db.fail.write = true;
    const drop = db.deleteDatabase;
    db.deleteDatabase = function () { db.fail.write = false; return drop.call(this); };
    assert.deepEqual(await decide(true), { accepted: true, stored: "saved" });
    assert.deepEqual([db.drops, db.data.get("disclosure").accepted, a.received], [1, true, ["snapshot"]]);
});

test("retirar durante la reproducción corta en el acto aunque no se pueda guardar", async () => {
    // Se puede invalidar la aceptación anterior (borrando la base o el registro), o no se puede nada.
    for (const [fail, stored, left] of [
        [{ write: true }, "cleared", 0], [{ write: true, drop: true }, "cleared", 0],
        [{ lost: true, drop: true }, "cleared", 0], [{ write: true, drop: true, remove: true }, "failed", 1],
        [{ open: true, drop: true }, "failed", 1]
    ]) {
        const db = fakeIndexedDb(acceptedDisclosure(), {});
        const { native, tab, badges, decide, status, click, sent } = worker(db);
        const a = tab(), b = tab();
        await tick();
        a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
        b.onMessage.fire(frame("bbbbbbbbbbb", "paused"));
        assert.equal(native[0].frames.at(-1).id, "aaaaaaaaaaa");
        Object.assign(db.fail, fail);
        const pending = decide(false);
        // Antes de que termine (o falle) la escritura: todas las pestañas detenidas y Voca Desktop desconectado.
        assert.deepEqual([a.received.at(-1), b.received.at(-1), native[0].frames.at(-1).state, native[0].closed],
            ["stop", "stop", "idle", true], JSON.stringify(fail));
        const frames = sent().length;
        a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
        assert.deepEqual(await pending, { accepted: false, stored }, JSON.stringify(fail));
        // Sigue bloqueada: los mensajes nuevos se descartan y el icono no reabre Voca Desktop.
        a.onMessage.fire(frame("ccccccccccc", "playing"));
        click.fire();
        const late = tab();
        await tick();
        assert.deepEqual([native.length, sent().length, late.received, badges.at(-1), db.data.size], [1, frames, [], "!", left]);
        assert.equal((await status()).accepted, false);
        // Reinicio del service worker con el almacenamiento otra vez sano.
        for (const key of Object.keys(db.fail)) delete db.fail[key];
        const again = worker(db);
        const c = again.tab();
        await tick();
        // Solo cuando no se pudo guardar ni invalidar nada queda la aceptación anterior: por eso la página avisa
        // que la extensión podría reactivarse y recomienda deshabilitarla o desinstalarla.
        assert.deepEqual(c.received, stored === "failed" ? ["snapshot"] : [], JSON.stringify(fail));
    }
});

test("el reinicio del service worker conserva la última decisión guardada", async () => {
    const db = fakeIndexedDb();
    let current = worker(db);
    assert.equal((await current.decide(true)).accepted, true);
    current = worker(db);
    const a = current.tab();
    await tick();
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    assert.deepEqual([a.received, current.native[0].frames.at(-1).id, current.opened], [["snapshot"], "aaaaaaaaaaa", []]);
    assert.deepEqual(await current.decide(false), { accepted: false, stored: "saved" });
    current = worker(db);
    const b = current.tab();
    current.installed.fire({ reason: "update" });
    await tick();
    b.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    assert.deepEqual([b.received, current.native.length, current.opened.length], [[], 0, 1]);
});

test("las decisiones simultáneas se aplican en orden y manda la última", async () => {
    const db = fakeIndexedDb();
    const { tab, decide, native, status } = worker(db);
    const a = tab();
    await tick();
    // Aceptar y retirar sin esperar: el retiro corta ya y la aceptación en curso no reactiva nada.
    const first = decide(true), second = decide(false);
    assert.deepEqual([(await first).accepted, await second], [false, { accepted: false, stored: "saved" }]);
    a.onMessage.fire(frame("aaaaaaaaaaa", "playing"));
    assert.deepEqual([a.received, native.length, db.data.get("disclosure").accepted, db.writes], [["stop"], 0, false, 2]);
    // Retirar y volver a aceptar: queda aceptado, y cada decisión se guardó.
    const third = decide(false), fourth = decide(true);
    assert.deepEqual([(await third).accepted, await fourth], [false, { accepted: true, stored: "saved" }]);
    assert.deepEqual([a.received.at(-1), db.data.get("disclosure").accepted, db.writes, (await status()).accepted], ["snapshot", true, 4, true]);
    // Una decisión que llega antes de terminar la lectura inicial no es pisada por esa lectura.
    const early = worker(fakeIndexedDb(acceptedDisclosure()));
    const b = early.tab();
    assert.deepEqual(await early.decide(false), { accepted: false, stored: "saved" });
    await tick();
    assert.deepEqual(b.received, ["stop"]);
});

test("con varias pestañas, ninguna envía nada a Voca Desktop antes de aceptar ni después de retirar", async () => {
    const db = fakeIndexedDb();
    const { tab, decide, native, sent, click } = worker(db);
    const tabs = [tab(), tab(), tab()];
    await tick();
    for (const [index, port] of tabs.entries()) port.onMessage.fire(frame("pestana000" + index, "playing"));
    click.fire();
    await tick();
    assert.deepEqual([native.length, sent(), tabs.map(port => port.received)], [0, [], [[], [], []]]);
    await decide(true);
    assert.deepEqual(tabs.map(port => port.received), [["snapshot"], ["snapshot"], ["snapshot"]]);
    tabs[0].onMessage.fire(frame("pestana0000", "paused"));
    tabs[1].onMessage.fire(frame("pestana0001", "playing"));
    tabs[2].onMessage.fire(frame("pestana0002", "paused"));
    assert.equal(native[0].frames.at(-1).id, "pestana0001");
    // Cerrar la pestaña activa pasa a otra; una pestaña ajena a YouTube Music no cuenta.
    tabs[1].onDisconnect.fire();
    assert.equal(native[0].frames.at(-1).id, "pestana0002");
    assert.deepEqual(tab("https://example.org/").received, []);
    await decide(false);
    const frames = sent().length;
    for (const port of [tabs[0], tabs[2]]) {
        assert.equal(port.received.at(-1), "stop");
        port.onMessage.fire(frame("pestana0009", "playing"));
    }
    assert.deepEqual([sent().length, sent().at(-1).state, native.length], [frames, "idle", 1]);
});
