# C'est ma tournée

Application web installable (PWA) en **C# / Blazor WebAssembly** pour noter la commande
d'une tournée au bar et savoir à qui c'est le tour de payer. Inspirée de l'ancienne app
Android « Verre – Tu bois quoi ? », qui n'est plus sur le Play Store.

- 100 % locale : les données restent sur le téléphone (localStorage), pas de serveur, pas de compte.
- Sans pub, avec un bouton « Offrir un verre au développeur ».
- Carte groupée par sorte (Bières, Bières spéciales, Softs, Vins, Alcools, Boissons chaudes, + sortes libres).
- **Une carte par lieu** (buvette du foot, café du coin…), avec ses boissons et ses prix :
  créée à partir d'une copie, de la carte par défaut ou vide. Les amis et l'historique sont communs ;
  chaque tournée garde le nom du lieu. Chaque lieu garde sa propre tournée en cours.
- **Hors connexion** : après la première ouverture, le service worker met toute l'app en cache ;
  elle s'ouvre et fonctionne ensuite sans Internet (uniquement dans la version publiée :
  en développement, `service-worker.js` ne met rien en cache).
- **Envoyer la commande** à quelqu'un : QR code à scanner ou lien à envoyer par message.
  La commande est dans la partie « #commande=… » du lien : elle ne passe par aucun serveur.
  Celui qui l'ouvre peut la prendre, l'ajouter à sa tournée ou l'ignorer ; les boissons
  qu'il n'a pas sur sa carte y sont ajoutées.
  Le lien pointe vers l'adresse où l'app est hébergée : depuis `localhost`, il ne marche que sur le PC.
- **Partager une carte** avec un autre utilisateur (page Carte → « 📤 Partager la carte ») :
  même principe (QR code ou lien, « #carte=… », contenu compressé). Le destinataire l'ajoute comme
  nouveau lieu, ou remplace sa carte du même nom ; boissons, sortes, verres, couleurs et prix sont repris.

## Compatibilité

| Plateforme | Minimum | Installation |
|---|---|---|
| Android | Chrome 95+ (ou Edge, Samsung Internet récents) | Chrome → ⋮ → « Installer l'application » |
| iPhone / iPad | iOS 16.4+ (Safari ; sur iOS tous les navigateurs utilisent Safari) | Safari → Partager → « Sur l'écran d'accueil » |

- Le minimum vient de .NET 10 : WebAssembly SIMD (Safari 16.4) et gestion des exceptions WebAssembly,
  activés par défaut. Microsoft ne garantit officiellement que les versions *actuelles* des navigateurs.
- iPhone : utiliser l'app **depuis l'icône de l'écran d'accueil**. Ses données sont séparées de Safari
  et ne sont pas soumises à l'effacement des sites inutilisés depuis 7 jours.
- iPhone : un QR code scanné avec l'appareil photo s'ouvre dans Safari, pas dans l'app installée.
  La commande y est bien affichée (récap pour le serveur), mais dans les données de Safari.
- Android : quand l'app est installée, les liens de commande s'ouvrent en général directement dedans.
- Microsoft conseille de limiter la mémoire maximale pour Safari sur iOS (`EmccMaximumHeapSize`).
  Ce réglage demande les « outils de build WebAssembly .NET » (workload `wasm-tools`), non installés ici ;
  l'app consomme peu de mémoire, donc le risque est faible.
- Testé dans Chromium en taille téléphone ; **pas encore testé sur de vrais Android / iPhone**.

## Lancer en local

Ouvrir `Tournee.sln` dans Visual Studio 2022 (17.14+) ou 2026 et lancer (F5), ou :

```powershell
dotnet run --project Tournee --launch-profile http
```

Puis ouvrir http://localhost:5245.

> Windows limite les chemins à 260 caractères : si la compilation échoue avec
> « Could not copy the file … webcil … », placez le projet dans un dossier au chemin court.

## Configurer « Offrir un verre »

Dans `Tournee/wwwroot/appsettings.json`, renseigner votre lien Ko-fi, Buy Me a Coffee, PayPal.me… :

```json
{ "Soutien": { "Url": "https://ko-fi.com/votre-pseudo" } }
```

## Publier

Chaque `git push` sur `main` publie l'app sur GitHub Pages (`.github/workflows/deploy.yml`) :
`https://<compte>.github.io/<dépôt>/`. Le workflow adapte le `<base href>` au nom du dépôt
avant la compilation (indispensable pour le mode hors connexion), et ajoute `404.html` pour les liens directs.

Réglage à faire une seule fois sur GitHub : **Settings → Pages → Source : GitHub Actions**.

Pour un autre hébergeur : `dotnet publish Tournee -c Release`, puis servir le dossier `publish/wwwroot`
en HTTPS (si c'est dans un sous-dossier, changer `<base href="/" />` dans `Tournee/wwwroot/index.html`).

## Structure

| Dossier | Contenu |
|---|---|
| `Tournee/Models/` | Boissons, amis, tournées, données enregistrées |
| `Tournee/Services/AppState.cs` | Toute la logique : tournée en cours, à qui le tour, carte, historique, sauvegarde |
| `Tournee/Pages/` | Tournée (accueil), Carte, Amis, Historique, À propos |
| `Tournee/Components/` | Icônes de verres (SVG), message temporaire |
| `Tournee/wwwroot/` | CSS, manifeste PWA, icônes, petites fonctions JS (partage, téléchargement) |

## Idées pour la suite

- **Back-end de cartes à télécharger** : un serveur où trouver des cartes toutes prêtes
  (buvette du foot, café du coin…) et les importer comme nouveau lieu, avec leurs boissons et leurs prix.
  L'app doit rester utilisable sans connexion : le serveur ne sert qu'au moment du téléchargement.
- Mode « tour de table » : noter qui boit quoi.
- Thème clair.
