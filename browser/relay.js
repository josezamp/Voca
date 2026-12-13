// Only this isolated content script can open an extension port.
(() => {
    let port;
    let retry;
    let active = true;
    // La extensión autoriza la lectura solo después de que la persona aceptó la divulgación.
    let allowed = false;

    function connect() {
        if (!active || port || !chrome.runtime?.id) return;
        try {
            const channel = chrome.runtime.connect({ name: "youtube-music" });
            port = channel;
            channel.onDisconnect.addListener(() => {
                void chrome.runtime.lastError;
                if (port !== channel) return;
                port = undefined;
                if (active && chrome.runtime?.id) retry = setTimeout(connect, 1000);
            });
            channel.onMessage.addListener(message => {
                allowed = message !== "stop";
                document.dispatchEvent(new Event(allowed ? "voca-request-state" : "voca-stop"));
            });
        } catch {
            // The browser invalidates the content script when the extension is reloaded.
        }
    }

    // El adaptador carga después que este script: si ya hay autorización, se la repite.
    document.addEventListener("voca-ready", () => {
        if (allowed) document.dispatchEvent(new Event("voca-request-state"));
    });
    document.addEventListener("voca-playback", event => {
        if (!port || !allowed || typeof event.detail !== "string" || event.detail.length > 4096) return;
        try { port.postMessage(JSON.parse(event.detail)); } catch { /* Port is closing. */ }
    });
    window.addEventListener("pagehide", () => {
        active = false;
        clearTimeout(retry);
        port?.disconnect();
        port = undefined;
    });
    window.addEventListener("pageshow", () => { active = true; connect(); });
    connect();
})();
