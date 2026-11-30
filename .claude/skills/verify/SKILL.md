---
name: verify
description: Vérifier « C'est ma tournée » (PWA Blazor WebAssembly, dossier Tournee/) en la lançant pour de vrai dans le navigateur, y compris la version publiée hors connexion.
---

# Vérifier l'app « C'est ma tournée »

Surface = le navigateur (pages Tournée `/`, Carte `/carte`, Amis `/amis`, Historique `/historique`, À propos `/a-propos`).
Toujours tester en taille téléphone (`resize_window` preset `mobile`).

## Lancer
- Dev : config `tournee-dev` de `.claude/launch.json` (`dotnet run --project Tournee\Tournee.csproj`, port 5245).
  `dotnet run` ne recharge pas à chaud : `preview_stop` puis `preview_start` après chaque modif C#/Razor.
- Si le projet est dans un dossier au chemin très long, la compilation échoue (« Could not copy the file
  …\obj\…\webcil\….wasm ») : compiler via une jonction au chemin court.

## Version publiée (ce qui part en ligne) et hors connexion
```powershell
dotnet publish Tournee -c Release -o publish
```
Puis config `tournee-publiee` (sert `publish\wwwroot` sur le port 5300 avec `.claude/skills/verify/serve.ps1`).
En dev, le service worker ne met rien en cache : le hors-ligne ne se teste que sur la version publiée.
Hors-ligne = `preview_stop` du serveur 5300 puis recharger.

En ligne (GitHub Pages), l'app est dans un sous-dossier `/<dépôt>/` : le workflow change le `<base href>`
avant `dotnet publish`. Pour simuler : copier le projet, remplacer `<base href="/" />` par `<base href="/tournee/" />`
(attention : `Get-Content` de PowerShell 5.1 lit en ANSI → utiliser `-Encoding utf8`), publier, servir un dossier
racine contenant `tournee\` (+ `index.html` = 404.html à la racine pour les liens directs).

Pièges :
- Après une nouvelle publication, l'ANCIENNE version reste servie (service worker « waiting ») tant qu'un
  onglet de l'app est ouvert. Pour forcer : `getRegistrations()` → `unregister()`, vider `caches`, recharger
  (localStorage conservé).
- Si `navigator.serviceWorker.register` échoue en local (« An unknown error occurred when fetching the script »,
  vu le 30/11/2026 dans le navigateur intégré, même sur un port neuf) : souci du navigateur, pas de l'app.
  Tester alors le hors-ligne et le bandeau « Nouvelle version » sur le site en ligne.
- Les boîtes `confirm()` (Vider, supprimer…) bloquent l'outil : `window.confirm = () => true` avant le clic.
- Données : `localStorage['tournee.data.v1']` (JSON, champ `Version`, actuellement 6). Sauvegarder dans
  `sessionStorage` avant une sonde destructive, restaurer après.

## Parcours utiles
- Lieux (Carte) : créer (copie / défaut / vide), renommer, supprimer → la liste `#venue` doit suivre sans recharger.
- Tournée : appuis en rafale (`button[aria-label="Ajouter : Bière"]`.click() ×N) → badge tuile, onglet et
  stockage identiques ; recharger → conservé ; changer de lieu (`#home-venue`) → tournées séparées par lieu.
- Récap → « ✓ Payée » → Historique affiche « 📍 lieu » (si plusieurs lieux).
- Liens de commande : « Envoyer » → intercepter `navigator.clipboard.writeText` puis « Copier le lien » ;
  ouvrir le lien ; sondes : lien abîmé (message « illisible »), base64 avec `=`.
- Migration : mettre un JSON ancien format (v1 : `Drinks` + `Current` à la racine) dans le localStorage,
  recharger → un lieu « Ma carte », tournée en cours conservée.
- Prix : « 3,50 € » accepté, « 3,5,0 » → message « Prix invalide ».
- Partage de carte entre deux utilisateurs : servir `publish\wwwroot` sur DEUX ports (5300 = émetteur,
  5301 = destinataire : origines différentes, donc données séparées comme deux téléphones). Carte →
  « 📤 Partager la carte » → copier le lien → l'ouvrir en remplaçant le port → « Ajouter ce lieu » ;
  rouvrir → « Remplacer… » / « Nouveau lieu » (→ « Nom (2) ») ; lien tronqué → « illisible ».
  `preview_start` peut garder une ancienne config : lancer `serve.ps1` soi-même en arrière-plan si besoin.
