const sessions = new Map();
let host;
let lastSender;
let suspended = false;
let priority = 0;

// Divulgación: hasta que la persona acepte en disclosure.html no se lee el reproductor ni se abre Voca Desktop.
// La aceptación se guarda en IndexedDB, que no requiere ningún permiso. Subir DISCLOSURE vuelve a preguntar.
// DISCLOSURE es la versión de lo que informa esa página: no depende de la versión de la extensión.
const DISCLOSURE = 1;
// Solo pasa a true cuando la aceptación está confirmada en el almacenamiento (leída al iniciar o recién escrita).
let accepted = false;
// La última lectura o escritura del almacenamiento falló.
let storageFailed = false;
// Sube con cada decisión. Una lectura o una escritura anterior no pisa una decisión posterior.
let revision = 0;

// Una transacción de IndexedDB completa. Resuelve únicamente cuando la transacción terminó bien (oncomplete).
// Una falla al abrir, leer o escribir, o un aborto, la rechaza: nunca se da por hecho lo que no se confirmó.
function transact(mode, run) {
    return new Promise((resolve, reject) => {
        let request;
        try { request = indexedDB.open("voca", 1); } catch (error) { reject(error); return; }
        request.onupgradeneeded = () => {
            const db = request.result;
            if (!db.objectStoreNames.contains("settings")) db.createObjectStore("settings");
        };
        request.onerror = () => reject(request.error || new Error("open"));
        request.onsuccess = () => {
            const db = request.result;
            const fail = error => {
                try { db.close(); } catch { /* Ya estaba cerrada. */ }
                reject(error || new Error("transaction"));
            };
            try {
                const tx = db.transaction("settings", mode);
                const operation = run(tx.objectStore("settings"));
                tx.oncomplete = () => { db.close(); resolve(operation.result); };
                tx.onabort = tx.onerror = () => fail(tx.error);
            } catch (error) {
                fail(error);
            }
        };
    });
}

// Estructura exacta de lo guardado. Cualquier otra forma se trata como si no hubiera nada.
function valid(record) {
    return record !== null && typeof record === "object" && !Array.isArray(record) &&
        Number.isInteger(record.version) && record.version > 0 && typeof record.accepted === "boolean" &&
        typeof record.at === "string" && !Number.isNaN(Date.parse(record.at));
}

// Solo cuenta una aceptación bien formada y de la versión vigente de la divulgación.
async function load() {
    const saved = await transact("readonly", store => store.get("disclosure"));
    return valid(saved) && saved.version === DISCLOSURE && saved.accepted === true;
}

// Escribe la decisión y la vuelve a leer: se da por guardada solo si lo leído coincide.
async function save(accept) {
    const record = { version: DISCLOSURE, accepted: accept, at: new Date().toISOString() };
    await transact("readwrite", store => store.put(record, "disclosure"));
    const saved = await transact("readonly", store => store.get("disclosure"));
    if (!valid(saved) || saved.version !== DISCLOSURE || saved.accepted !== accept || saved.at !== record.at) throw new Error("verify");
}

async function remove() {
    await transact("readwrite", store => store.delete("disclosure"));
    if (await transact("readonly", store => store.get("disclosure")) !== undefined) throw new Error("verify");
}

function drop() {
    return new Promise((resolve, reject) => {
        let request;
        try { request = indexedDB.deleteDatabase("voca"); } catch (error) { reject(error); return; }
        request.onsuccess = () => resolve();
        request.onerror = request.onblocked = () => reject(request.error || new Error("delete"));
    });
}

// "saved": la decisión quedó guardada y verificada. "cleared": no se pudo guardar, pero tampoco queda ninguna
// aceptación anterior (la extensión volverá a preguntar). "failed": no se pudo guardar ni invalidar lo anterior.
async function persist(accept) {
    try { await save(accept); return "saved"; } catch { /* Sigue con la recuperación. */ }
    let cleared = false;
    // Una base dañada se descarta y se vuelve a crear. Descartarla también borra cualquier aceptación anterior.
    try {
        await drop();
        cleared = true;
        await save(accept);
        return "saved";
    } catch { /* Sigue con la invalidación. */ }
    if (!cleared) {
        try { await remove(); cleared = true; } catch { /* No queda otro mecanismo. */ }
    }
    return cleared ? "cleared" : "failed";
}

// Lo que no se puede leer no cuenta como aceptación.
const ready = load().then(saved => { if (revision === 0) accepted = saved; }, () => { storageFailed = true; }).then(() => {
    if (revision !== 0) return;
    // Las pestañas ya conectadas reciben su pedido en onConnect, que espera esta lectura.
    if (accepted) setStatus("", "Abrir Voca");
    else pending();
});
// Las decisiones se aplican de a una, en el orden en que llegaron.
let queue = ready;

function pending(title = "Voca necesita tu aceptación para empezar. Hacé clic para ver qué datos usa.") {
    setStatus("!", title);
}

function tell(port, message) {
    try { port.postMessage(message); } catch { /* La pestaña se está cerrando. */ }
}

function allow() {
    setStatus("", "Abrir Voca");
    for (const port of sessions.keys()) tell(port, "snapshot");
}

// Corte inmediato, antes de tocar el almacenamiento: las pestañas dejan de leer, se descarta lo que había en
// memoria y Voca Desktop queda sin pista y desconectado. Los mensajes nuevos se ignoran porque accepted es false.
function block() {
    accepted = false;
    for (const [port, session] of sessions) {
        session.frame = undefined;
        session.received = undefined;
        tell(port, "stop");
    }
    lastSender = undefined;
    if (host) {
        const channel = host;
        host = undefined;
        try { channel.postMessage({ version: 1, source: "youtube-music", state: "idle" }); } catch { /* Ya se cerró. */ }
        channel.disconnect();
    }
    pending();
}

function openDisclosure() {
    chrome.tabs.create({ url: chrome.runtime.getURL("disclosure.html") });
}

function decide(accept) {
    const mine = ++revision;
    // Rechazar o retirar vale en el acto, sin esperar a decisiones anteriores ni al almacenamiento.
    if (!accept) block();
    const run = queue.then(() => apply(accept, mine));
    queue = run.catch(() => { });
    return run;
}

async function apply(accept, mine) {
    const stored = await persist(accept);
    storageFailed = stored !== "saved";
    // Llegó otra decisión mientras se guardaba esta: manda la última.
    if (mine !== revision) return { accepted, stored };
    if (!accept) {
        if (stored === "failed") pending("Voca dejó de leer, pero no se pudo guardar el retiro. Hacé clic para ver cómo asegurarlo.");
        return { accepted: false, stored };
    }
    // La lectura se habilita recién con la aceptación confirmada en el almacenamiento.
    if (stored !== "saved") {
        pending("No se pudo guardar tu aceptación: Voca sigue inactiva. Hacé clic para reintentar.");
        return { accepted: false, stored };
    }
    accepted = true;
    suspended = false;
    allow();
    return { accepted: true, stored };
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
    // Sin aceptación vigente nada llega a Voca Desktop, venga de donde venga la llamada.
    if (!accepted) return;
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
    // La pestaña solo empieza a leer el reproductor cuando recibe este pedido. Cada conexión nueva lo necesita:
    // la autorización de una conexión anterior no se reutiliza.
    ready.then(() => { if (accepted && sessions.has(port)) tell(port, "snapshot"); });
});

chrome.runtime.onInstalled.addListener(() => {
    ready.then(() => { if (!accepted) openDisclosure(); });
});

// Solo la página de divulgación de la propia extensión consulta o cambia la aceptación.
chrome.runtime.onMessage.addListener((message, sender, respond) => {
    if (sender.id !== chrome.runtime.id || sender.url?.split(/[?#]/)[0] !== chrome.runtime.getURL("disclosure.html")) return false;
    if (message?.type === "voca-disclosure-status") queue.then(() => respond({ accepted, stored: storageFailed ? "failed" : "saved" }));
    else if (message?.type === "voca-disclosure-decision" && typeof message.accepted === "boolean")
        decide(message.accepted).then(respond, () => respond({ accepted: false, stored: "failed" }));
    else return false;
    return true;
});

chrome.action.onClicked.addListener(async () => {
    await ready;
    if (!accepted) { openDisclosure(); return; }
    suspended = false;
    publish(undefined, true);
    for (const port of sessions.keys()) tell(port, "snapshot");
});
