// Runs in the page's main world, the only place where the player's own API is visible.
// Sonda pasiva: responde a cada pedido con los valores de esa API y nada más. No guarda estado, no tiene
// temporizadores ni observa eventos del reproductor, así que la página no puede «encenderla» ni dejarla leyendo.
// Un pedido emitido por la propia página solo le devuelve a la página datos que ya tiene. Cuándo se lee, qué se
// arma con esto y a dónde va lo decide relay.js desde el mundo aislado, al que la página no llega.
(() => {
    type MusicPlayer = HTMLElement & {
        getVideoData?: () => { video_id?: string; title?: string; author?: string; isLive?: boolean };
        getVideoUrl?: () => string;
        getCurrentTime?: () => number;
        getDuration?: () => number;
    };

    const text = (value: unknown) => typeof value === "string" ? value.slice(0, 500) : undefined;

    function seconds(read: (() => number) | undefined, player: MusicPlayer) {
        try {
            const value = read?.call(player);
            if (typeof value === "number" && Number.isFinite(value) && value >= 0) return value;
        } catch {
            // The player API is not ready yet.
        }
        return undefined;
    }

    document.addEventListener("voca-probe", () => {
        let result: Record<string, unknown> = {};
        try {
            const player = document.querySelector<MusicPlayer>("#movie_player");
            if (player) {
                const data = player.getVideoData?.();
                const metadata = navigator.mediaSession?.metadata;
                result = {
                    id: text(data?.video_id), title: text(data?.title), author: text(data?.author), live: data?.isLive === true,
                    url: text(player.getVideoUrl?.()),
                    time: seconds(player.getCurrentTime, player), duration: seconds(player.getDuration, player),
                    sessionTitle: text(metadata?.title), sessionArtist: text(metadata?.artist)
                };
            }
        } catch {
            // The page may replace its player in the middle of a read.
        }
        document.dispatchEvent(new CustomEvent("voca-probe-result", { detail: JSON.stringify(result) }));
    });
})();
