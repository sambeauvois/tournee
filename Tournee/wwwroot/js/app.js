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
