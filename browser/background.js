const sessions = new Map();
let host;
let lastSender;
let suspended = false;
let priority = 0;

// Divulgación: hasta que la persona acepte en disclosure.html no se lee el reproductor ni se abre Voca Desktop.
// La aceptación se guarda en IndexedDB, que no requiere ningún permiso. Subir DISCLOSURE vuelve a preguntar.
const DISCLOSURE = 1;
let accepted = false;

function settings(mode, run) {
    return new Promise(resolve => {
        let request;
        try { request = indexedDB.open("voca", 1); } catch { resolve(undefined); return; }
        request.onupgradeneeded = () => request.result.createObjectStore("settings");
        request.onerror = () => resolve(undefined);
        request.onsuccess = () => {
            const db = request.result;
            try {
                const tx = db.transaction("settings", mode);
                const result = run(tx.objectStore("settings"));
                tx.oncomplete = () => { db.close(); resolve(result.result); };
                tx.onabort = () => { db.close(); resolve(undefined); };
            } catch {
                db.close();
                resolve(undefined);
            }
        };
    });
}

// Lo que no se puede leer no cuenta como aceptación.
const ready = settings("readonly", store => store.get("disclosure")).then(saved => {
    accepted = saved?.version === DISCLOSURE && saved.accepted === true;
    // Las pestañas ya conectadas reciben su pedido en onConnect, que espera esta lectura.
    if (accepted) setStatus("", "Abrir Voca");
    else pending();
});

function pending() {
    setStatus("!", "Voca necesita tu aceptación para empezar. Hacé clic para ver qué datos usa.");
}

function allow() {
    setStatus("", "Abrir Voca");
    for (const port of sessions.keys()) port.postMessage("snapshot");
}

function openDisclosure() {
    chrome.tabs.create({ url: chrome.runtime.getURL("disclosure.html") });
}

async function decide(accept) {
    accepted = accept;
    await settings("readwrite", store => store.put({ version: DISCLOSURE, accepted: accept, at: new Date().toISOString() }, "disclosure"));
    if (accept) {
        suspended = false;
        allow();
        return;
    }
    // Retirar la aceptación: las pestañas dejan de leer y Voca Desktop queda sin pista.
    for (const [port, session] of sessions) {
        session.frame = undefined;
        port.postMessage("stop");
    }
    if (host) {
        host.postMessage({ version: 1, source: "youtube-music", state: "idle" });
        const channel = host;
        host = undefined;
        lastSender = undefined;
        channel.disconnect();
    }
    pending();
}

function sanitize(data) {
    if (data?.state === "idle") return { state: "idle" };
    if (!data || !["playing", "paused", "waiting"].includes(data.state) ||
        typeof data.id !== "string" || !/^[\w-]{11}$/.test(data.id) ||
        typeof data.title !== "string" || typeof data.artist !== "string" ||
        !Number.isSafeInteger(data.positionMs) || data.positionMs < 0 ||
        !Number.isFinite(data.rate) || data.rate <= 0 || data.rate > 16) return null;
    return { state: data.state, id: data.id, title: data.title.slice(0, 300),
        artist: data.artist.slice(0, 300), positionMs: data.positionMs, rate: data.rate,
        durationSeconds: Number.isFinite(data.durationSeconds) && data.durationSeconds > 0
            ? data.durationSeconds : null };
}

function setStatus(badge, title) {
    chrome.action.setBadgeText({ text: badge });
    chrome.action.setTitle({ title });
}

function publish(changed, force = false) {
    const candidates = [...sessions.values()].filter(s => s.frame?.state !== "idle" && s.frame);
    candidates.sort((a, b) => Number(b.frame.state === "playing") - Number(a.frame.state === "playing") ||
        b.priority - a.priority);
    const selected = candidates[0];
    if (!host && !suspended && (selected || force)) {
        const channel = chrome.runtime.connectNative("ar.voca.desktop");
        host = channel;
        channel.onDisconnect.addListener(() => {
            const failure = chrome.runtime.lastError;
            if (host !== channel) return;
            host = undefined;
            lastSender = undefined;
            suspended = true;
            setStatus("!", failure ? "Voca desconectado. Verificá el registro y hacé clic para reintentar." :
                "Volver a abrir Voca");
        });
        setStatus("", "Abrir Voca");
        force = true;
    }
    if (!host || (!force && changed !== selected && lastSender === selected)) return;
    lastSender = selected;
    let frame = selected?.frame || { state: "idle" };
    if (selected && frame.state === "playing") {
        frame = { ...frame, positionMs: frame.positionMs + Math.round((performance.now() - selected.received) * frame.rate) };
    }
    host.postMessage({ version: 1, source: "youtube-music", ...frame });
}

chrome.runtime.onConnect.addListener(port => {
    if (port.name !== "youtube-music" || port.sender?.frameId !== 0 ||
        !port.sender.url?.startsWith("https://music.youtube.com/")) return;
    const session = { priority: 0 };
    sessions.set(port, session);
    port.onMessage.addListener(data => {
        const frame = accepted ? sanitize(data) : null;
        if (!frame) return;
        if ((!session.frame || session.frame.state === "idle" || session.frame.id !== frame.id ||
            (frame.state === "playing" && session.frame.state !== "playing")) && frame.state !== "idle") {
            session.priority = ++priority;
        }
        session.frame = frame;
        session.received = performance.now();
        publish(session);
    });
    port.onDisconnect.addListener(() => {
        sessions.delete(port);
        publish(session);
    });
    // La pestaña solo empieza a leer el reproductor cuando recibe este pedido.
    ready.then(() => { if (accepted && sessions.has(port)) port.postMessage("snapshot"); });
});

chrome.runtime.onInstalled.addListener(() => {
    ready.then(() => { if (!accepted) openDisclosure(); });
});

// Solo la página de divulgación de la propia extensión consulta o cambia la aceptación.
chrome.runtime.onMessage.addListener((message, sender, respond) => {
    if (sender.id !== chrome.runtime.id || sender.url?.split(/[?#]/)[0] !== chrome.runtime.getURL("disclosure.html")) return false;
    if (message?.type === "voca-disclosure-status") ready.then(() => respond({ accepted }));
    else if (message?.type === "voca-disclosure-decision" && typeof message.accepted === "boolean")
        ready.then(() => decide(message.accepted)).then(() => respond({ accepted }));
    else return false;
    return true;
});

chrome.action.onClicked.addListener(async () => {
    await ready;
    if (!accepted) { openDisclosure(); return; }
    suspended = false;
    publish(undefined, true);
    for (const port of sessions.keys()) port.postMessage("snapshot");
});
