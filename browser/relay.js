// Content script aislado de music.youtube.com. Es el único que puede abrir un puerto de la extensión y el único
// que decide cuándo se lee el reproductor: la autorización, los temporizadores, los listeners y el armado de cada
// estado viven acá, fuera del alcance de la página. El script del mundo principal (youtube-music.ts) es una sonda
// pasiva y sin estado: no hay nada en la página que se pueda activar, reiniciar o dejar encendido.
(() => {
    let port;
    let retry;
    let active = true;
    // Autorización de la conexión actual. Solo la da el mensaje "snapshot" del service worker, que lo envía recién
    // con la divulgación aceptada. Se pierde con la conexión y nunca se hereda de una anterior.
    let allowed = false;
    let timer;
    let observedMedia = null;
    let waiting = false;
    let lastSnapshot = "";
    let lastSent = -Infinity;
    const watched = ["loadedmetadata", "durationchange", "playing", "pause", "waiting",
        "seeking", "seeked", "ratechange", "timeupdate", "ended", "emptied"];

    // Falso cuando la extensión se recargó, se deshabilitó o se desinstaló: este script quedó huérfano.
    function alive() {
        try { return Boolean(chrome.runtime?.id); } catch { return false; }
    }

    const text = value => typeof value === "string" ? value.slice(0, 500) : "";
    const seconds = (value, fallback) => typeof value === "number" && Number.isFinite(value) && value >= 0 ? value : fallback;

    // Pide a la sonda lo que solo se ve desde el mundo de la página (la API del reproductor). La respuesta se
    // acepta únicamente durante este pedido y se trata como dato no confiable: viene del mundo de la página.
    // null: la sonda no respondió.
    function probe() {
        let reply;
        const take = event => { if (typeof event.detail === "string" && event.detail.length <= 4096) reply = event.detail; };
        document.addEventListener("voca-probe-result", take);
        try { document.dispatchEvent(new Event("voca-probe")); }
        finally { document.removeEventListener("voca-probe-result", take); }
        if (reply === undefined) return null;
        try {
            const data = JSON.parse(reply);
            return data !== null && typeof data === "object" ? data : null;
        } catch {
            return null;
        }
    }

    function trackId(player, data) {
        if (typeof data.id === "string" && /^[\w-]{11}$/.test(data.id)) return data.id;
        // The page URL can refer to an album or a different video from the queue.
        const link = text(data.url) || player.querySelector("a.ytp-title-link")?.href;
        if (!link) return null;
        try {
            const value = new URL(link, location.origin).searchParams.get("v");
            return value && /^[\w-]{11}$/.test(value) ? value : null;
        } catch {
            return null;
        }
    }

    function sample(event, requested = false) {
        if (!allowed) return;
        if (!port || !alive()) { stop(); return; }
        const player = document.querySelector("#movie_player");
        const media = player?.querySelector("video.html5-main-video, audio, video") ?? null;
        if (media !== observedMedia) {
            observedMedia = media;
            waiting = false;
        }
        if (event?.target instanceof HTMLMediaElement && event.target !== media) return;
        if (event?.type === "waiting") waiting = true;
        if (["playing", "loadedmetadata", "emptied"].includes(event?.type ?? "")) waiting = false;

        let snapshot = { state: "idle" };
        if (player && media && media.readyState > 0 && !media.ended &&
            !player.matches(".ad-showing, .ad-interrupting") && Number.isFinite(media.currentTime)) {
            try {
                // Sin la sonda no se sabe qué tema suena ni su tiempo real: se informa «en espera».
                const data = probe();
                const id = data && trackId(player, data);
                if (id && data.live !== true && media.duration !== Infinity) {
                    const title = text(data.title) || text(data.sessionTitle) ||
                        document.querySelector("ytmusic-player-bar .content-info-wrapper .title")?.textContent;
                    const artist = text(data.author) || text(data.sessionArtist) ||
                        document.querySelector("ytmusic-player-bar .byline a")?.textContent;
                    const state = media.paused ? "paused" : media.seeking || waiting || media.readyState < 3 ? "waiting" : "playing";
                    // With gapless playback (repeat, continuous queue) the media element keeps counting across
                    // tracks, while the player reports the time within the current track.
                    const position = seconds(data.time, media.currentTime);
                    const duration = seconds(data.duration, media.duration) || media.duration;
                    snapshot = {
                        state, id, title: (title || id).trim().slice(0, 300),
                        artist: (artist || "").trim().slice(0, 300),
                        positionMs: Math.round(position * 1000), rate: media.playbackRate,
                        durationSeconds: Number.isFinite(duration) && duration > 0 ? duration : null
                    };
                }
            } catch {
                // The page may replace its player in the middle of an observation.
            }
        }

        const message = JSON.stringify(snapshot);
        if (!requested && (message === lastSnapshot ||
            (event?.type === "timeupdate" && performance.now() - lastSent < 500))) return;
        lastSnapshot = message;
        lastSent = performance.now();
        try { port.postMessage(snapshot); } catch { stop(); }
    }

    const observe = event => sample(event);
    const tick = () => sample();

    function start() {
        if (!allowed) {
            allowed = true;
            for (const type of watched) document.addEventListener(type, observe, true);
            document.addEventListener("yt-navigate-finish", observe);
            // Covers player replacement and metadata updates during SPA navigation and while paused.
            timer = setInterval(tick, 1000);
        }
        sample(undefined, true);
    }

    // Deja de leer en el acto: sin listeners, sin temporizador y sin estados guardados.
    function stop() {
        allowed = false;
        clearInterval(timer);
        timer = undefined;
        for (const type of watched) document.removeEventListener(type, observe, true);
        document.removeEventListener("yt-navigate-finish", observe);
        observedMedia = null;
        waiting = false;
        lastSnapshot = "";
        lastSent = -Infinity;
    }

    function connect() {
        retry = undefined;
        if (!active || port || !alive()) return;
        try {
            const channel = chrome.runtime.connect({ name: "youtube-music" });
            port = channel;
            channel.onDisconnect.addListener(() => {
                try { void chrome.runtime.lastError; } catch { /* Contexto invalidado. */ }
                if (port !== channel) return;
                port = undefined;
                // El service worker se suspendió, se reinició o la extensión se recargó. La autorización era de
                // esa conexión: se deja de leer ya, y la conexión nueva tiene que volver a recibirla.
                stop();
                if (active && alive()) retry = setTimeout(connect, 1000);
            });
            channel.onMessage.addListener(message => {
                if (port !== channel) return;
                if (message === "snapshot") start();
                else if (message === "stop") stop();
                // Cualquier otro mensaje se ignora: nunca activa la lectura.
            });
        } catch {
            // The browser invalidates the content script when the extension is reloaded.
            port = undefined;
            stop();
        }
    }

    window.addEventListener("pagehide", () => {
        active = false;
        clearTimeout(retry);
        retry = undefined;
        stop();
        try { port?.disconnect(); } catch { /* Contexto invalidado. */ }
        port = undefined;
    });
    window.addEventListener("pageshow", () => { active = true; connect(); });
    connect();
})();
