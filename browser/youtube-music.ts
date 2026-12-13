// Runs in the page's main world so that the adapter can read the active player.
(() => {
    type MusicPlayer = HTMLElement & {
        getVideoData?: () => { video_id?: string; title?: string; author?: string; isLive?: boolean };
        getVideoUrl?: () => string;
        getCurrentTime?: () => number;
        getDuration?: () => number;
    };

    // With gapless playback (repeat, continuous queue) the media element keeps counting across tracks,
    // while the player reports the time within the current track.
    function trackSeconds(read: (() => number) | undefined, player: MusicPlayer, fallback: number) {
        try {
            const value = read?.call(player);
            if (typeof value === "number" && Number.isFinite(value) && value >= 0) return value;
        } catch {
            // The player API is not ready yet.
        }
        return fallback;
    }

    let observedMedia: HTMLMediaElement | null = null;
    let waiting = false;
    let lastSnapshot = "";
    let lastSent = -Infinity;

    function readTrackId(player: MusicPlayer, id?: string) {
        if (id && /^[\w-]{11}$/.test(id)) return id;
        // The page URL can refer to an album or a different video from the queue.
        const link = player.getVideoUrl?.() || player.querySelector<HTMLAnchorElement>("a.ytp-title-link")?.href;
        if (!link) return null;
        const value = new URL(link, location.origin).searchParams.get("v");
        return value && /^[\w-]{11}$/.test(value) ? value : null;
    }

    // Nothing is read from the player until the extension asks for it, which only happens after
    // the person accepted the disclosure. "voca-stop" withdraws that permission.
    let allowed = false;
    let timer: number | undefined;

    function sample(event?: Event) {
        if (event?.type === "voca-stop") {
            allowed = false;
            lastSnapshot = "";
            window.clearInterval(timer);
            timer = undefined;
            return;
        }
        if (event?.type === "voca-request-state" && !allowed) {
            allowed = true;
            // Covers player replacement and metadata updates during SPA navigation and while paused.
            timer = window.setInterval(sample, 1000);
        }
        if (!allowed) return;
        const player = document.querySelector<MusicPlayer>("#movie_player");
        const media = player?.querySelector<HTMLMediaElement>("video.html5-main-video, audio, video") ?? null;
        if (media !== observedMedia) {
            observedMedia = media;
            waiting = false;
        }
        if (event?.target instanceof HTMLMediaElement && event.target !== media) return;
        if (event?.type === "waiting") waiting = true;
        if (["playing", "loadedmetadata", "emptied"].includes(event?.type ?? "")) waiting = false;

        let snapshot: Record<string, unknown> = { state: "idle" };
        if (player && media && media.readyState > 0 && !media.ended &&
            !player.matches(".ad-showing, .ad-interrupting") && Number.isFinite(media.currentTime)) {
            try {
                const data = player.getVideoData?.();
                const id = readTrackId(player, data?.video_id);
                if (id && !data?.isLive && media.duration !== Infinity) {
                    const metadata = navigator.mediaSession?.metadata;
                    const title = data?.title || metadata?.title || document.querySelector("ytmusic-player-bar .content-info-wrapper .title")?.textContent;
                    const artist = data?.author || metadata?.artist || document.querySelector("ytmusic-player-bar .byline a")?.textContent;
                    const state = media.paused ? "paused" : media.seeking || waiting || media.readyState < 3 ? "waiting" : "playing";
                    const position = trackSeconds(player.getCurrentTime, player, media.currentTime);
                    const duration = trackSeconds(player.getDuration, player, media.duration) || media.duration;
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
        const requested = event?.type === "voca-request-state";
        if (!requested && (message === lastSnapshot ||
            (event?.type === "timeupdate" && performance.now() - lastSent < 500))) return;
        lastSnapshot = message;
        lastSent = performance.now();
        document.dispatchEvent(new CustomEvent("voca-playback", { detail: message }));
    }

    for (const type of ["loadedmetadata", "durationchange", "playing", "pause", "waiting",
        "seeking", "seeked", "ratechange", "timeupdate", "ended", "emptied"]) {
        document.addEventListener(type, sample, true);
    }
    for (const type of ["yt-navigate-finish", "voca-request-state", "voca-stop"]) document.addEventListener(type, sample);
    document.dispatchEvent(new Event("voca-ready"));
})();
