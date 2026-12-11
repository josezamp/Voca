// Runs in the page's main world so that the adapter can read the active player.
(() => {
    type MusicPlayer = HTMLElement & {
        getVideoData?: () => { video_id?: string; title?: string; author?: string; isLive?: boolean };
        getVideoUrl?: () => string;
    };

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

    function sample(event?: Event) {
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
                    snapshot = {
                        state, id, title: (title || id).trim().slice(0, 300),
                        artist: (artist || "").trim().slice(0, 300),
                        positionMs: Math.round(media.currentTime * 1000), rate: media.playbackRate,
                        durationSeconds: Number.isFinite(media.duration) ? media.duration : null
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
    for (const type of ["yt-navigate-finish", "voca-request-state"]) document.addEventListener(type, sample);
    // Covers player replacement and metadata updates during SPA navigation and while paused.
    window.setInterval(sample, 1000);
    sample();
})();
