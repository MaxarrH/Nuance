# Nuance

<p align="center"><img src="images/banniere.png" alt="Nuance : lanceur GTA VI sur PC pour VODKA" width="820"></p>

**Français** · [English](README.en.md)

**Nuance** est un lanceur pour GTA VI (version Xbox Series) sur PC. Son moteur principal est **[VODKA](https://github.com/skuza-oss/vodka)**, la couche de compatibilité de **skuza** (logiciel libre, GPL-3). Nuance regarde ton PC, choisit des réglages **sûrs** pour lui, lance VODKA avec, puis ajuste ces réglages après chaque partie.

Nuance lance aussi les **builds larp** (compatibilité) : un dossier larp de ton PC, ou le larp intégré d'une ancienne installation de Nuance, qui marche comme avant.

> **Merci à VODKA.** Le jeu tourne grâce à VODKA, de skuza ([github.com/skuza-oss/vodka](https://github.com/skuza-oss/vodka), GPL-3). Nuance ne contient pas VODKA et ne le modifie pas : il lance son programme `vodka.exe` avec des réglages choisis pour ton PC. Pour tout ce qui concerne VODKA lui-même, c'est son dépôt qui fait foi.

## Notre but : qualité maximum, stabilité maximum, sur chaque PC

- **Qualité maximum** : la plus belle image que ton PC peut tenir, sans gaspiller sa puissance.
- **Stabilité maximum** : une image fluide et régulière, même dans les endroits les plus chargés du jeu.
- **Pour toutes les configurations** : Nuance part d'un réglage sûr pour ta carte, puis l'affine après chaque partie.

## Installer

1. Télécharge `Nuance.zip` dans les [versions](https://github.com/MaxarrH/Nuance/releases/latest) et extrais-le où tu veux.
2. Télécharge **VODKA** sur sa [page officielle](https://github.com/skuza-oss/vodka/releases/latest) et extrais-le où tu veux (à côté de Nuance, sur le Bureau, dans Documents ou Téléchargements : Nuance le trouve tout seul).
3. Lance `Nuance.exe`. S'il ne trouve pas VODKA, il te le dit et te laisse choisir son dossier (celui qui contient `vodka.exe`).
4. Choisis le dossier du jeu si Nuance ne le connaît pas (ta propre copie de la version Xbox Series), puis appuie sur **JOUER**.
5. La toute première partie prépare les shaders : c'est plus long, une seule fois.

Nuance parle français et anglais : il suit la langue de Windows, et le bouton **FR | EN** en haut de la fenêtre la change à tout moment.

## Les fichiers officiels, vérifiés

Le paquet de Nuance ne contient **ni le jeu, ni VODKA, ni aucun fichier NVIDIA ou Microsoft**. À côté de `vodka.exe`, VODKA a besoin de fichiers officiels. S'ils manquent, Nuance affiche **une seule demande** avec la liste des fichiers, leurs sites et la taille totale ; si tu acceptes, il les télécharge chez leur éditeur :

| Fichiers | Pour | Source officielle |
|---|---|---|
| Direct3D 12 Agility SDK 1.620.2 (`D3D12\D3D12Core.dll` et ses licences) | toutes les cartes | paquet `Microsoft.Direct3D.D3D12` sur [api.nuget.org](https://www.nuget.org/packages/Microsoft.Direct3D.D3D12/1.620.2) |
| DLSS 310.9.16 (`nvngx_dlss.dll`, `nvngx_dlssd.dll` et sa licence) | NVIDIA | [github.com/NVIDIA/DLSS](https://github.com/NVIDIA/DLSS) |
| Streamline 2.14.16 (`sl.*.dll`, `nvngx_dlssg.dll` et leurs licences) | NVIDIA | [github.com/NVIDIA-RTX/Streamline](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16) |

- Chaque fichier est vérifié par son **empreinte SHA-256** (les mêmes que celles de VODKA). Au moindre écart, **rien n'est gardé**.
- Un fichier déjà présent n'est jamais remplacé.
- Nuance ne télécharge **jamais rien de non officiel** (ni MFG-Unlocker, ni dlssg_sm86, ni OptiScaler).

## Ce que fait Nuance

- **Il trouve VODKA** sur ton PC et prend le plus récent ; tu peux en choisir un autre, ou un larp, en haut à droite (« Moteur »).
- **Il détecte ton PC** : carte graphique et sa mémoire, processeur, mémoire vive, écran, disque du jeu.
- **Il choisit un réglage recommandé sûr** parmi 8 crans, de « Très fluide » (Xbox Series S) à « Maximum » (Xbox Series X en pleine résolution), avec une marge de sécurité pour les cartes qui n'ont pas été mesurées.
- **Il règle VODKA pour toi** (par défaut, réversible) :
  - dans son `settings.ini` : mode DLSS/FSR, textures, ombres, distance d'affichage (l'upscaler et la limite de 30 images/s seulement s'ils ne sont pas déjà choisis) ;
  - au lancement : la résolution de sortie, le modèle DLSS (L sur RTX 40/50, K sur RTX 20/30) et la console (Series X ou S) ;
  - la génération d'images et Reflex restent ceux de VODKA ; sur RTX 40/50, jamais MFG-Unlocker ;
  - une copie de ses réglages d'origine est gardée, et « Rendre ses réglages » la remet.
- **Il s'ajuste après chaque partie** (au moins 3 minutes dans le monde) : il redescend d'un cran si 30 images/s n'ont pas tenu et que la carte était au bout (avec VODKA, qui ne donne pas la charge de la carte : une seule fois, pour essayer), peut réduire un peu la distance d'affichage si le processeur limite, et ne monte jamais tout seul sauf si tu l'autorises.
- **Il vérifie ton PC** (lecture seule) et le dit dans un encadré orange s'il y a un souci :
  - **mémoire virtuelle** trop petite pour le jeu (environ 26 Go, 18 en Series S, plus la mémoire de la carte) : un clic propose de la régler, après ton accord (voir Sécurité) ;
  - **Resizable BAR** coupé (cartes NVIDIA) : le budget de streaming du jeu passe un cran plus bas ; l'activer se fait dans le BIOS, par toi ;
  - **cache de shaders du pilote NVIDIA** trop gros pour ta mémoire vive : un clic propose de le mettre de côté (renommé en `.old`).
- **Il nettoie les restes** (**Plus ▾ → Nettoyer les restes…**) : les caches du pilote NVIDIA que ton moteur n'utilise plus (restes d'anciens builds), avec la liste et la taille ; rien n'est supprimé sans ton « Oui ».
- **Il importe des sauvegardes** d'un autre dossier : les tiennes sont d'abord mises de côté, rien n'est effacé.
- **Il montre les serveurs multijoueur** (onglet **Serveurs**) d'[AmericasM](https://americasm.tech), un programme à part, avec leurs joueurs et une recherche. « Rejoindre » ouvre AmericasM, s'il est installé, sur le serveur choisi ; Nuance ne le télécharge pas et n'en contient rien. La liste est demandée à americasm.tech seulement quand tu ouvres l'onglet.
- **Il se met à jour tout seul** depuis ce dépôt : il prévient, et n'installe rien sans un clic.

## Sécurité

- Nuance **ne touche jamais au BIOS ni aux pilotes**. Dans Windows, une seule chose, et **seulement si tu cliques et acceptes** : remettre le fichier d'échange « géré par le système » quand la mémoire virtuelle est trop petite pour le jeu (Windows demande la permission, tes anciens réglages sont gardés et **Plus ▾ → Fichier d'échange : remettre comme avant** les remet).
- Il lance seulement `vodka.exe`, **jamais `vodka-launcher.exe`** (sa page « PC Setup » modifie Windows).
- Il écrit dans son propre dossier, dans le `settings.ini` de VODKA quand il le règle (copie gardée), et dans le dossier de VODKA seulement les fichiers officiels que tu as acceptés. Dans le cache du pilote NVIDIA, il ne met de côté ou ne supprime rien sans ton accord.
- Les mises à jour de Nuance viennent uniquement de ce dépôt (`github.com`), en HTTPS, avec une empreinte **SHA-256** vérifiée. L'ancienne version est gardée (`Nuance.old.exe`).

Pour couper la recherche de mises à jour : crée un fichier vide `pas-de-mise-a-jour.txt` à côté de `Nuance.exe`.

## Compatibilité

| Carte | Réglage recommandé par Nuance |
|---|---|
| NVIDIA RTX 5080 | réglage mesuré dans le jeu |
| Autres NVIDIA RTX 20/30/40/50 | estimé, avec une marge de sécurité, puis corrigé après les parties |
| AMD Radeon RX 6000, 7000, 9000 | estimé, avec une marge de sécurité ; VODKA sur Radeon n'a pas été mesuré par nous |
| GTX, AMD RX 5000 et plus anciennes | sans ray tracing matériel : le jeu risque de ne pas tourner |

Windows 10 ou 11, avec .NET Framework 4.8 (déjà inclus dans Windows). Rien à installer pour Nuance lui-même.

## Configuration de test

- RTX 5080 16 Go, Intel Core i7-14700K, 32 Go de DDR5, écran 2560 × 1440 à 240 Hz, Windows 11.
- VODKA 0.7.0 (13/12) : 2560 × 1440, DLSS Qualité, génération d'images DLSS, Reflex, limite de 30 images/s, ombres moyennes. Sur cette session, l'image a été plus régulière qu'avec notre build larp aux mêmes réglages (écart entre images plus faible, aucun accroc relevé).
- Le réglage recommandé pour la RTX 5080 vient des mesures faites dans la zone la plus chargée du jeu (12/12) : DLSS Qualité tient 30 images/s.
- Les autres cartes, et VODKA sur Radeon, n'ont pas été mesurés par nous.

## Ancienne installation (avec le larp intégré)

Une installation de Nuance qui contient encore `bin\larp.exe` (ou `bin\amd\larp.exe`) garde « Nuance (intégré) » : il marche exactement comme avant, et VODKA est proposé à côté.

## Compiler

Double-clic sur `build.cmd` : il utilise le compilateur C# de .NET Framework 4.8 inclus dans Windows. Les scripts de `scripts\` sont mis dans `Nuance.exe`, qui les réécrit dans `bin\` au démarrage.

## Licence

Nuance : GPL-3.0-or-later (voir `LICENSE`). VODKA : GPL-3, de skuza ([github.com/skuza-oss/vodka](https://github.com/skuza-oss/vodka)). Les fichiers NVIDIA et Microsoft téléchargés restent sous la licence de leur éditeur, fournie avec eux.
