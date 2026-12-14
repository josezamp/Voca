// Pantalla de divulgación. Explica qué lee la extensión y a dónde va antes de que lea el reproductor.
// La decisión la guarda y la aplica el service worker: esta página solo se la comunica.
(() => {
    const texts = {
        es: {
            title: "Antes de empezar con Voca",
            lead: "Hasta que aceptes, la extensión no lee el reproductor ni abre Voca Desktop. Tu decisión se guarda en este navegador. Podés retirar tu aceptación desde las opciones de la extensión.",
            readsTitle: "Qué lee la extensión y dónde",
            readsWhere: "<strong>Solo en music.youtube.com.</strong> Lee el reproductor de cada pestaña, incluso en segundo plano.",
            readsWhat: "<strong>Para sincronizar la letra en tu PC,</strong> lee el identificador del video, el título, el artista, la duración, la posición, la velocidad y si está sonando, en pausa o cargando.",
            goesLocal: "<strong>Envía una sola sesión por vez a Voca Desktop</strong> por un canal local. Prioriza la que suena. La posición, la velocidad y el estado se quedan en tu PC.",
            readsNot: "La extensión no hace solicitudes de red ni lee el audio, tu cuenta de Google, contraseñas o el historial de navegación.",
            goesTitle: "Qué puede enviar Voca Desktop",
            goesDesktop: "<strong>Las búsquedas en línea vienen desactivadas.</strong> Elegí los servicios en Privacidad o usá archivos .lrc sin activarlos.",
            lrclib: "<strong>LRCLIB</strong> recibe el título y el artista o tu búsqueda, y el ID de la letra al descargarla. La búsqueda automática requiere LRCLIB y un permiso aparte.",
            cloud: "<strong>Voca Cloud</strong> recibe el ID del video, el título, el artista y la duración disponible si activás ambos servicios. La primera búsqueda puede guardar esos datos en el catálogo compartido, visible para otras personas. El servidor consulta LRCLIB.",
            goesNever: "Sin publicidad ni venta de datos.",
            decline: "No aceptar",
            accept: "Aceptar y continuar",
            withdraw: "Retirar mi aceptación",
            legal: "Más detalle:",
            privacy: "Política de Privacidad",
            terms: "Términos de Uso",
            accepted: "Aceptaste. Voca ya puede leer el reproductor de YouTube Music. Podés cerrar esta pestaña. Para retirar tu aceptación, volvé a esta página desde las opciones de la extensión.",
            declined: "No aceptaste. La extensión queda inactiva y no lee el reproductor. Podés volver a esta página con el icono de Voca, o desinstalar la extensión.",
            withdrawn: "Retiraste tu aceptación. La extensión dejó de leer el reproductor y se desconectó de Voca Desktop. Podés volver a aceptar desde esta página, o desinstalar la extensión.",
            acceptFailed: "No se pudo guardar tu aceptación, así que la extensión sigue inactiva y no lee el reproductor. Probá de nuevo. Si vuelve a fallar, revisá que el navegador pueda guardar datos de extensiones en este perfil.",
            cleared: "La extensión dejó de leer el reproductor. No se pudo guardar tu decisión, pero tampoco queda ninguna aceptación guardada: la extensión va a seguir inactiva y te va a volver a preguntar.",
            unsaved: "La extensión dejó de leer el reproductor, pero no se pudo guardar tu decisión ni borrar la aceptación anterior: podría volver a activarse sola. Para asegurarte, deshabilitá o desinstalá la extensión desde la página de extensiones del navegador.",
            readFailed: "No se pudo leer si ya habías aceptado, así que la extensión está inactiva y no lee el reproductor. Podés aceptar de nuevo.",
            unavailable: "No se pudo comunicar con la extensión. Recargá esta página."
        },
        en: {
            title: "Before you start with Voca",
            lead: "Until you accept, the extension does not read the player or open Voca Desktop. Your choice is saved in this browser. You can withdraw consent in the extension options.",
            readsTitle: "What the extension reads and where",
            readsWhere: "<strong>Only on music.youtube.com.</strong> It reads the player in each tab, including background tabs.",
            readsWhat: "<strong>To sync the lyrics,</strong> it reads the video identifier, title, artist, duration, position, speed and whether playback is active, paused or loading.",
            goesLocal: "<strong>It sends one session at a time to Voca Desktop</strong> over a local connection, prioritizing playback. Position, speed and playback state stay on your PC.",
            readsNot: "The extension makes no network requests and does not read audio, your Google account, passwords or browsing history.",
            goesTitle: "What Voca Desktop can send",
            goesDesktop: "<strong>Online searches are off by default.</strong> Choose services under Privacidad (Privacy) or use .lrc files with all services off.",
            lrclib: "<strong>LRCLIB</strong> receives the title and artist or your search text, plus the lyrics ID when you download a version. Automatic search requires LRCLIB and separate permission.",
            cloud: "<strong>Voca Cloud</strong> receives the video ID, title, artist and available duration if you enable both services. The first lookup may save these details in the shared catalog where other people can see them. The server also queries LRCLIB.",
            goesNever: "No ads or sale of data.",
            decline: "Decline",
            accept: "Accept and continue",
            withdraw: "Withdraw my acceptance",
            legal: "More detail:",
            privacy: "Privacy Policy",
            terms: "Terms of Use",
            accepted: "You accepted. Voca can now read the YouTube Music player. You can close this tab. To withdraw your acceptance, come back to this page from the extension options.",
            declined: "You declined. The extension stays inactive and does not read the player. You can come back to this page with the Voca icon, or uninstall the extension.",
            withdrawn: "You withdrew your acceptance. The extension stopped reading the player and disconnected from Voca Desktop. You can accept again from this page, or uninstall the extension.",
            acceptFailed: "Your acceptance could not be saved, so the extension stays inactive and does not read the player. Try again. If it keeps failing, check that the browser can save extension data in this profile.",
            cleared: "The extension stopped reading the player. Your decision could not be saved, but no earlier acceptance is stored either: the extension stays inactive and will ask you again.",
            unsaved: "The extension stopped reading the player, but your decision could not be saved and the earlier acceptance could not be erased: it might become active again on its own. To be sure, disable or uninstall the extension from the browser's extensions page.",
            readFailed: "Could not read whether you had already accepted, so the extension is inactive and does not read the player. You can accept again.",
            unavailable: "Could not reach the extension. Reload this page."
        }
    };
    const language = (navigator.language || "es").toLowerCase().startsWith("es") ? "es" : "en";
    const text = texts[language];
    document.documentElement.lang = language;
    document.title = "Voca · " + text.title;
    // Los textos son constantes de este archivo: el único marcado que llevan es <strong>.
    for (const element of document.querySelectorAll("[data-text]")) element.innerHTML = text[element.dataset.text];

    const status = document.getElementById("status");
    const accept = document.getElementById("accept");
    const decline = document.getElementById("decline");
    const withdraw = document.getElementById("withdraw");

    // Lo que se muestra sale de la respuesta del service worker: nunca se informa como guardado lo que no lo está.
    function show(reply, decision, wasAccepted) {
        accept.hidden = decline.hidden = reply.accepted;
        withdraw.hidden = !reply.accepted;
        status.textContent = reply.accepted ? text.accepted
            : decision === true ? text.acceptFailed
            : decision === false ? (reply.stored === "saved" ? (wasAccepted ? text.withdrawn : text.declined)
                : reply.stored === "cleared" ? text.cleared : text.unsaved)
            : reply.stored === "failed" ? text.readFailed : "";
    }

    async function send(message) {
        const wasAccepted = !withdraw.hidden;
        accept.disabled = decline.disabled = withdraw.disabled = true;
        try {
            const reply = await chrome.runtime.sendMessage(message);
            if (typeof reply?.accepted !== "boolean") throw new Error("reply");
            show(reply, message.accepted, wasAccepted);
        } catch {
            status.textContent = text.unavailable;
        }
        accept.disabled = decline.disabled = withdraw.disabled = false;
    }

    accept.addEventListener("click", () => send({ type: "voca-disclosure-decision", accepted: true }));
    decline.addEventListener("click", () => send({ type: "voca-disclosure-decision", accepted: false }));
    withdraw.addEventListener("click", () => send({ type: "voca-disclosure-decision", accepted: false }));
    send({ type: "voca-disclosure-status" });
})();
