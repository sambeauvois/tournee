// Petites fonctions navigateur appelées depuis le C# (IJSRuntime).
window.tournee = {
    /** Ouvre le menu de partage du téléphone. Renvoie "shared", "cancelled" ou "unavailable". */
    tryShare: async function (data) {
        if (!navigator.share || (navigator.canShare && !navigator.canShare(data))) return "unavailable";
        try {
            await navigator.share(data);
            return "shared";
        } catch (e) {
            return e && e.name === "AbortError" ? "cancelled" : "unavailable";
        }
    },

    /** Partage un message et un lien (SMS, WhatsApp…), ou les copie si le partage n'existe pas. */
    share: async function (title, text, url) {
        const result = await window.tournee.tryShare({ title, text, url });
        if (result !== "unavailable") return result;
        return (await window.tournee.copy(text + "\n" + url)) ? "copied" : "failed";
    },

    /** Copie un texte dans le presse-papiers. */
    copy: async function (text) {
        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            return false;
        }
    },

    /** Retire « #commande=… » de la barre d'adresse une fois la commande lue. */
    clearHash: function () {
        history.replaceState(history.state, "", location.pathname + location.search);
    },

    /** Sauvegarde JSON : sur téléphone via le menu de partage (Fichiers, Drive…), sinon téléchargement. */
    download: async function (fileName, content) {
        if (window.matchMedia("(pointer: coarse)").matches) {
            const file = new File([content], fileName, { type: "application/json" });
            if (await window.tournee.tryShare({ files: [file], title: fileName }) !== "unavailable") return;
        }
        const blob = new Blob([content], { type: "application/json" });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    }
};

// Demande au navigateur de ne pas effacer les données de l'app quand il manque de place
// (accordé en général aux apps installées sur l'écran d'accueil).
if (navigator.storage && navigator.storage.persist) {
    navigator.storage.persist().catch(() => { });
}

// Service worker (hors connexion) + bandeau « Nouvelle version » quand une mise à jour est prête.
if ("serviceWorker" in navigator) {
    let reloading = false;
    navigator.serviceWorker.addEventListener("controllerchange", () => {
        if (reloading) return;
        reloading = true;
        location.reload();
    });

    const showUpdateBanner = worker => {
        if (document.getElementById("update-banner")) return;
        const banner = document.createElement("div");
        banner.id = "update-banner";
        banner.className = "update-banner";
        banner.setAttribute("role", "status");
        banner.innerHTML = '<span>Nouvelle version disponible</span>'
            + '<button type="button" class="btn btn-primary">Mettre à jour</button>'
            + '<button type="button" class="icon-btn" aria-label="Plus tard">✕</button>';
        const [update, later] = banner.querySelectorAll("button");
        update.addEventListener("click", () => {
            update.disabled = true;
            update.textContent = "Mise à jour…";
            worker.postMessage({ type: "SKIP_WAITING" });
        });
        later.addEventListener("click", () => banner.remove());
        document.body.appendChild(banner);
    };

    // Proposée seulement si une version tourne déjà (pas au tout premier lancement).
    const watch = worker => {
        const check = () => {
            if (worker.state === "installed" && navigator.serviceWorker.controller) showUpdateBanner(worker);
        };
        check();
        worker.addEventListener("statechange", check);
    };

    navigator.serviceWorker.register("service-worker.js", { updateViaCache: "none" }).then(reg => {
        if (reg.waiting) watch(reg.waiting);
        reg.addEventListener("updatefound", () => watch(reg.installing));
        // Une app installée reste ouverte en arrière-plan : vérifier aussi quand on y revient.
        document.addEventListener("visibilitychange", () => {
            if (document.visibilityState === "visible") reg.update().catch(() => { });
        });
    });
}
