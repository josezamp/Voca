const sessions = new Map();
let host;
let lastSender;
let suspended = false;
let priority = 0;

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
        const frame = sanitize(data);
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
    port.postMessage("snapshot");
});

chrome.action.onClicked.addListener(() => {
    suspended = false;
    publish(undefined, true);
    for (const port of sessions.keys()) port.postMessage("snapshot");
});
