# Nuance

<p align="center"><img src="images/banniere.png" alt="Nuance : lanceur GTA VI sur PC, compatible NVIDIA RTX et AMD Radeon" width="820"></p>

**Français** · [English](README.en.md)

**Nuance** est un lanceur pour GTA VI (version Xbox Series) sur PC avec [larp](https://github.com/larpcity/larp), la couche de compatibilité. Il regarde ton PC, choisit des réglages **sûrs** pour lui, puis les ajuste après chaque partie.

## Notre but : qualité maximum, stabilité maximum, sur chaque PC

Nuance a un seul objectif : **te faire profiter au maximum de l'expérience GTA VI sur PC**, quelle que soit ta configuration.

- **Qualité maximum** : la plus belle image que ton PC peut tenir, sans gaspiller sa puissance.
- **Stabilité maximum** : une image fluide et régulière, même dans les endroits les plus chargés du jeu, et le moins de plantages possible.
- **Pour toutes les configurations** : petites et grandes cartes, NVIDIA comme AMD. Nuance trouve le meilleur équilibre pour la tienne, puis l'affine après chaque partie.

Le projet continue d'avancer : chaque version mesure, corrige et améliore, toujours avec ce même but.

## Compatible avec ton PC : NVIDIA RTX et AMD Radeon

Nuance **s'adapte tout seul à chaque PC** : il reconnaît ta carte, lance le bon build de larp et choisit un réglage **sûr** pour elle. Tu n'as rien à régler.

| Ta carte | Build lancé | Image et génération d'images | À l'écran |
|---|---|---|---|
| **NVIDIA RTX 50** | build NVIDIA | DLSS Qualité + génération DLSS 3x | **jusqu'à 90 images/s** |
| **NVIDIA RTX 40** | build NVIDIA | DLSS + génération DLSS 2x | jusqu'à 60 images/s |
| **NVIDIA RTX 20 / 30** | build NVIDIA | DLSS + génération FSR 2x | jusqu'à 60 images/s |
| **AMD Radeon RX 6000 / 7000 / 9000** | **build AMD** (larp 4.6 AMD) | FSR + génération FSR 2x | jusqu'à 70 images/s (35 × 2) |

- **Mesuré dans le jeu** sur une **RTX 5080** et sur une **Radeon RX 7900 XTX**. Les autres cartes reçoivent un réglage estimé **avec une marge de sécurité**, que Nuance corrige après tes parties.
- **Processeur, mémoire, écran, disque** : Nuance en tient compte aussi (par exemple, il réduit un peu la distance d'affichage si le processeur limite).
- **Cartes sans ray tracing matériel** (GTX, Radeon RX 5000 et plus anciennes) : le jeu ne tourne pas dessus ; Nuance le dit clairement au lieu de lancer pour rien.


## 90 images/s avec DLSS

Sur les cartes **RTX 50**, Nuance active tout seul la **génération d'images DLSS 3x** (Multi Frame Generation) :

1. le jeu calcule **30 images/s stables**, avec DLSS Qualité ;
2. pour chaque image, DLSS en fabrique **2 de plus** ;
3. résultat : **90 images/s à l'écran**, fluides, **même dans la zone la plus chargée du jeu** (mesuré sur RTX 5080).

| Carte | Génération d'images | À l'écran |
|---|---|---|
| **RTX 50** | DLSS 3x | **90 images/s** |
| RTX 40 | DLSS 2x | 60 images/s |
| Autres cartes | FSR 2x | 60 images/s |

Les images générées rendent le mouvement plus fluide. La réactivité à la manette reste celle des 30 images calculées, réduite au mieux par NVIDIA Reflex, qui est activé.

> Ce dépôt contient le code du lanceur. Le paquet complet (`Nuance.zip` : Nuance + larp) est dans les [versions](https://github.com/MaxarrH/Nuance/releases/latest). Il ne contient ni le jeu, ni aucun fichier NVIDIA : à l'installation, Nuance télécharge les fichiers officiels NVIDIA depuis le GitHub de NVIDIA.

## Installer

1. Télécharge `Nuance.zip` dans les [versions](https://github.com/MaxarrH/Nuance/releases/latest) et extrais-le où tu veux (un SSD de préférence).
2. Lance `Nuance.exe`, puis suis les étapes : dossier du jeu (ta propre copie de la version Xbox Series), sauvegardes (facultatif), réglage NVIDIA, fichiers NVIDIA (ces deux dernières étapes ne concernent pas les cartes AMD).
3. La toute première partie prépare les shaders : 10 à 30 minutes, une seule fois.

Nuance parle français et anglais : il suit la langue de Windows, et le bouton **FR | EN** en haut de la fenêtre la change à tout moment.

Les fichiers NVIDIA téléchargés à l'installation, comme le fait VODKA :

| Fichier | Source officielle |
|---|---|
| DLSS 310.9.16 (`nvngx_dlss.dll`, `nvngx_dlssd.dll` et sa licence) | [github.com/NVIDIA/DLSS](https://github.com/NVIDIA/DLSS) |
| Streamline 2.14.16 (`sl.*.dll`, `nvngx_dlssg.dll` et leurs licences) | [github.com/NVIDIA-RTX/Streamline](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16) |

Chaque fichier est vérifié par son empreinte SHA-256 avant d'être utilisé. Pour Streamline, Nuance lit seulement les fichiers utiles dans le kit officiel (environ 10 Mo au lieu de 276 Mo).

## Ce que fait Nuance

- **Il détecte ton PC** : carte graphique et sa mémoire, processeur (cœurs rapides et lents), mémoire vive, écran (taille et fréquence), disque du jeu (SSD ou disque dur).
- **Il choisit un réglage recommandé sûr** parmi 8 crans, de « Très fluide » (Xbox Series S) à « Maximum » (Xbox Series X en pleine résolution). Le réglage recommandé reste fluide même dans les endroits les plus chargés du jeu ; pour les cartes qui n'ont pas été mesurées, il garde une marge de sécurité.
- **Il s'ajuste après chaque partie** (au moins 3 minutes dans le monde) :
  - si 30 images/s n'ont pas tenu et que la carte était au bout, il redescend d'un cran ;
  - si c'est le processeur qui limitait, il peut réduire un peu la distance d'affichage (case à décocher si tu préfères toute la distance) ;
  - il ajuste l'attente des pipelines (2 à 5 ms) selon les objets que le jeu a dû sauter ;
  - il ne monte jamais tout seul, sauf si tu l'autorises.
- **Il adapte la génération d'images** : DLSS 3x sur RTX 50, DLSS 2x sur RTX 40, FSR 2x sinon (dont toutes les cartes AMD). Sur RTX 20/30, si MFG-Unlocker est déjà sur le PC, une case permet d'utiliser la génération DLSS (coupée par défaut, et coupée toute seule après une erreur DLSS).
- **Il reprend un larp déjà utilisé** : shaders déjà préparés (copiés, ou partagés s'il manque de place), sauvegardes et dossier du jeu. L'ancien dossier n'est jamais modifié. Sur une Radeon, il propose d'abord le dernier dossier larp AMD 4.6 joué, dont les shaders vont avec le build AMD.
- **Il importe des sauvegardes** d'un autre larp (ou d'un dossier `saves`) : les tiennes sont d'abord mises de côté dans `sauvegardes-gardees`, rien n'est effacé, et le dossier d'origine n'est pas modifié.
- **Il peut lancer un autre larp ou VODKA** tel quel, avec ses propres réglages ; ou les régler à sa façon si tu le demandes (une copie de leurs réglages est gardée).
- **Il parle français et anglais** : bouton FR | EN en haut de la fenêtre.
- **Il se met à jour tout seul** depuis ce dépôt : il prévient, et n'installe rien sans un clic.

## Sécurité

- Nuance **ne touche ni à Windows, ni au BIOS, ni aux pilotes**. Il écrit seulement dans son dossier (et dans les réglages d'un autre larp, uniquement si tu le demandes, avec une copie gardée).
- La seule exception, sur une carte NVIDIA et seulement si tu cliques Oui : le réglage officiel de larp contre le plantage `0x887A0005` (taille du cache de shaders du pilote).
- Pour VODKA, Nuance lance seulement `vodka.exe`, **jamais `vodka-launcher.exe`** (sa page « PC Setup » modifie Windows).
- Les mises à jour viennent uniquement de ce dépôt (`github.com`), en HTTPS, et leur empreinte **SHA-256** est vérifiée avant l'installation. L'ancienne version est gardée (`Nuance.old.exe`).
- Nuance ne télécharge et ne fournit jamais de fichier non officiel (MFG-Unlocker, etc.) : il utilise seulement ce qui est déjà sur le PC.
- Les fichiers NVIDIA viennent uniquement des dépôts officiels de NVIDIA sur GitHub, et chacun est vérifié par son empreinte SHA-256.

Pour couper la recherche de mises à jour : crée un fichier vide `pas-de-mise-a-jour.txt` à côté de `Nuance.exe`.

## Compatibilité

| Carte | Réglage recommandé |
|---|---|
| NVIDIA RTX 5080 | mesuré dans le jeu |
| Autres NVIDIA RTX 20/30/40/50 | estimé, avec une marge de sécurité, puis corrigé après les parties |
| AMD Radeon RX 7900 XTX | build AMD de Nuance ; réglage du profil Best Balance, mesuré dans le jeu |
| Autres AMD Radeon RX 6000, 7000 et 9000 | build AMD de Nuance ; réglage estimé, avec une marge de sécurité, puis corrigé après les parties |
| AMD RX 5000 et plus anciennes | sans ray tracing matériel : le jeu risque de ne pas tourner |
| Puce graphique intégrée (Ryzen, Intel) | ignorée s'il y a une vraie carte ; seule, déconseillée |
| Intel Arc | démarre avec le build NVIDIA ; des défauts d'image sont possibles |
| GTX et plus anciennes | sans ray tracing matériel : le jeu risque de ne pas tourner |

Windows 10 ou 11, avec .NET Framework 4.8 (déjà inclus dans Windows). Rien à installer.

## Configuration de test

- RTX 5080 16 Go, Intel Core i7-14700K, 32 Go de DDR5, écran 2560 × 1440 à 240 Hz, Windows 11.
- larp v1.3.0 avec les correctifs LarpMH, limite de 30 images/s, génération d'images DLSS 3x.
- Dans la zone la plus chargée du jeu (allers-retours, 12/12) : DLSS Qualité tient 30 images/s ; Ultra Qualité oscille entre 27 et 29 ; natif descend à 25. C'est ce qui fixe le réglage recommandé.

Pour les cartes AMD :

- RX 7900 XTX 24 Go, AMD Ryzen 7 9700X, 32 Go de RAM, écran 2560 × 1440 à 180 Hz, Windows 11, pilote Adrenalin 26.11.2.
- larp 4.6 AMD (profil Best Balance) : 2560 × 1440, FSR Équilibré, génération d'images FSR 2x, limite de 35 images/s, attente des pipelines 7 ms, Anti-Lag 2.
- 12 parties d'environ 3 heures au total avec le même build hors de Nuance (12/12) : 35 images/s en médiane, et dans 93 à 98 % des tranches de 5 secondes l'image la plus lente reste sous 30 ms. Pertes de la carte graphique (`0x887A0006`, `0x887A0005`, `0x887A0004`) dans 3 parties sur 12.
- Lancé par Nuance (12/12, essai court) : protections AMD actives, FSR chargé, shaders repris prêts, 35 images/s en médiane dans le monde, aucune erreur.

## Compiler

Double-clic sur `build.cmd` : il utilise le compilateur C# de .NET Framework 4.8 inclus dans Windows. Les scripts de `scripts\` sont mis dans `Nuance.exe`, qui les réécrit dans `bin\` au démarrage.

## Code de larp

`bin\larp.exe` (dans le paquet) est un build de [larp](https://github.com/larpcity/larp) v1.3.0 avec les correctifs LarpMH et les couleurs Nuance. Son code source : [MaxarrH/LarpMH, branche `larpmh/nuance`](https://github.com/MaxarrH/LarpMH/tree/larpmh/nuance). `bin\larp-officiel-v1.3.0.exe` est l'exe officiel de LarpCity, sans modification.

`bin\amd\larp.exe` (dans le paquet, utilisé seulement sur une carte AMD Radeon RX 6000 ou plus récente) est un build de larp 4.6 AMD avec les correctifs du profil Best Balance. Son code source : [MaxarrH/Nuance, branche `larp-amd-46`](https://github.com/MaxarrH/Nuance/tree/larp-amd-46) (GPL-3). Il est accompagné de ses propres `fsr`, `D3D12`, `shader-replace` et `bindings.ini`. Sur NVIDIA, il n'est jamais utilisé.

## Licence

GPL-3.0-or-later (voir `LICENSE`), comme larp. Les fichiers NVIDIA téléchargés à l'installation restent sous la licence de NVIDIA, fournie avec eux.
