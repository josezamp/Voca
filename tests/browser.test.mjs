import test from "node:test";
import assert from "node:assert/strict";
import vm from "node:vm";
import { readFileSync } from "node:fs";
import { stripTypeScriptTypes } from "node:module";

const source = name => readFileSync(new URL("../browser/" + name, import.meta.url), "utf8");
const eventHook = () => {
    const listeners = [];
    return { addListener(fn) { listeners.push(fn); }, fire(...args) { for (const fn of listeners) fn(...args); } };
};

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
    let sample;
    const frames = [];
    document.addEventListener("voca-playback", event => frames.push(JSON.parse(event.detail)));
    vm.runInNewContext(stripTypeScriptTypes(source("youtube-music.ts")), {
        document, window: { setInterval: fn => { sample = fn; } }, HTMLMediaElement: Media,
        CustomEvent, URL, performance, navigator: {}, location: { origin: "https://music.youtube.com" }
    });
    const last = () => frames.at(-1);
    const fire = type => document.dispatchEvent(new Event(type));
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
});

test("el worker elige una pestaña, recupera la anterior y permite reabrir la ventana", () => {
    const connections = eventHook(), click = eventHook(), native = [];
    const chrome = {
        runtime: { onConnect: connections, connectNative() {
            const channel = { frames: [], onDisconnect: eventHook(), postMessage(frame) { this.frames.push(frame); } };
            native.push(channel);
            return channel;
        } },
        action: { onClicked: click, setBadgeText() {}, setTitle() {} }
    };
    vm.runInNewContext(source("background.js"), { chrome, performance });
    const tab = () => {
        const port = { name: "youtube-music", sender: { frameId: 0, url: "https://music.youtube.com/" },
            onMessage: eventHook(), onDisconnect: eventHook(), postMessage() {} };
        connections.fire(port);
        return port;
    };
    const a = tab(), b = tab();
    const frame = (id, state) => ({ id, state, title: "t", artist: "a", positionMs: 1, rate: 1 });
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
    assert.equal(native.length, 2);
    assert.equal(last().id, "aaaaaaaaaaa");
    a.onDisconnect.fire();
    assert.equal(last().state, "idle");
});
