// Pantalla de divulgación. Explica qué lee la extensión y a dónde va antes de que lea nada.
// La decisión la guarda y la aplica el service worker: esta página solo se la comunica.
(() => {
    const texts = {
        es: {
            title: "Antes de empezar con Voca",
            lead: "Voca muestra en una ventana de tu PC la letra de lo que suena en YouTube Music. Para eso necesita leer algunos datos del reproductor. No lee nada hasta que aceptes.",
            readsTitle: "Qué lee esta extensión",
            readsWhere: "<strong>Solo en music.youtube.com.</strong> No accede a ningún otro sitio ni a otras pestañas.",
            readsWhat: "<strong>Del reproductor:</strong> el identificador del video, el título, el artista, la duración, la posición, la velocidad y si está sonando, en pausa o cargando.",
            readsNot: "<strong>No lee</strong> el audio, tu cuenta de Google, contraseñas, correos ni tu historial de navegación.",
            goesTitle: "A dónde van esos datos",
            goesLocal: "<strong>A Voca Desktop, en esta PC.</strong> La extensión se los pasa por un canal local del navegador. No hace solicitudes de red.",
            goesDesktop: "<strong>Voca Desktop te pregunta aparte</strong> antes de buscar letras en línea. Solo si lo activás ahí, envía el identificador del video, el título, el artista y la duración a Voca Cloud, y el título, el artista y el identificador de la letra elegida a LRCLIB. La posición, la velocidad y el estado nunca salen de tu PC.",
            goesNever: "<strong>Sin publicidad ni venta de datos.</strong> Se usan únicamente para mostrar y buscar letras sincronizadas.",
            decline: "No aceptar",
            accept: "Aceptar y continuar",
            withdraw: "Retirar mi aceptación",
            legal: "Más detalle:",
            privacy: "Política de Privacidad",
            terms: "Términos de Uso",
            accepted: "Aceptaste. Voca ya puede leer el reproductor de YouTube Music. Podés cerrar esta pestaña. Para retirar tu aceptación, volvé a esta página desde las opciones de la extensión.",
            declined: "No aceptaste. La extensión queda inactiva y no lee nada. Podés volver a esta página con el icono de Voca, o desinstalar la extensión.",
            withdrawn: "Retiraste tu aceptación. La extensión dejó de leer el reproductor y se desconectó de Voca Desktop. Podés volver a aceptar desde esta página, o desinstalar la extensión.",
            acceptFailed: "No se pudo guardar tu aceptación, así que la extensión sigue inactiva y no lee nada. Probá de nuevo. Si vuelve a fallar, revisá que el navegador pueda guardar datos de extensiones en este perfil.",
            cleared: "La extensión dejó de leer el reproductor. No se pudo guardar tu decisión, pero tampoco queda ninguna aceptación guardada: la extensión va a seguir inactiva y te va a volver a preguntar.",
            unsaved: "La extensión dejó de leer el reproductor, pero no se pudo guardar tu decisión ni borrar la aceptación anterior: podría volver a activarse sola. Para asegurarte, deshabilitá o desinstalá la extensión desde la página de extensiones del navegador.",
            readFailed: "No se pudo leer si ya habías aceptado, así que la extensión está inactiva y no lee nada. Podés aceptar de nuevo.",
            unavailable: "No se pudo comunicar con la extensión. Recargá esta página."
        },
        en: {
            title: "Before you start with Voca",
            lead: "Voca shows the lyrics of what is playing on YouTube Music in a window on your PC. To do that it needs to read some data from the player. It reads nothing until you accept.",
            readsTitle: "What this extension reads",
            readsWhere: "<strong>Only on music.youtube.com.</strong> It does not access any other site or other tabs.",
            readsWhat: "<strong>From the player:</strong> the video identifier, title, artist, duration, position, speed and whether it is playing, paused or loading.",
            readsNot: "<strong>It does not read</strong> audio, your Google account, passwords, emails or your browsing history.",
            goesTitle: "Where that data goes",
            goesLocal: "<strong>To Voca Desktop, on this PC.</strong> The extension hands it over through a local browser channel. It makes no network requests.",
            goesDesktop: "<strong>Voca Desktop asks you separately</strong> before looking up lyrics online. Only if you turn it on there, it sends the video identifier, title, artist and duration to Voca Cloud, and the title, artist and the identifier of the chosen lyrics to LRCLIB. Position, speed and playback state never leave your PC.",
            goesNever: "<strong>No advertising and no sale of data.</strong> It is used only to show and look up synchronized lyrics.",
            decline: "Decline",
            accept: "Accept and continue",
            withdraw: "Withdraw my acceptance",
            legal: "More detail:",
            privacy: "Privacy Policy",
            terms: "Terms of Use",
            accepted: "You accepted. Voca can now read the YouTube Music player. You can close this tab. To withdraw your acceptance, come back to this page from the extension options.",
            declined: "You declined. The extension stays inactive and reads nothing. You can come back to this page with the Voca icon, or uninstall the extension.",
            withdrawn: "You withdrew your acceptance. The extension stopped reading the player and disconnected from Voca Desktop. You can accept again from this page, or uninstall the extension.",
            acceptFailed: "Your acceptance could not be saved, so the extension stays inactive and reads nothing. Try again. If it keeps failing, check that the browser can save extension data in this profile.",
            cleared: "The extension stopped reading the player. Your decision could not be saved, but no earlier acceptance is stored either: the extension stays inactive and will ask you again.",
            unsaved: "The extension stopped reading the player, but your decision could not be saved and the earlier acceptance could not be erased: it might become active again on its own. To be sure, disable or uninstall the extension from the browser's extensions page.",
            readFailed: "Could not read whether you had already accepted, so the extension is inactive and reads nothing. You can accept again.",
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
