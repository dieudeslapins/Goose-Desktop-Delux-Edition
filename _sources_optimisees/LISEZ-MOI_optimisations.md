# Optimisations des mods — DesktopGoose v0.31

Objectif : réduire fortement la charge CPU/RAM des mods **sans modifier `GooseDesktop.exe`**,
sans changer les dossiers d'images/sons/textes et sans lancer le programme.

## Sauvegarde et restauration

Les 6 DLL d'origine sont conservées dans :

```
_backup_optimisation\
  .OnePunchGoose\OnePunchGoose.dll
  AcidGoose\AcidGoose.dll
  Autumn\Autumn.dll
  HatGoos\HatGoos.dll
  hokeur\Honcker.dll
  VitesseEtCage\VitesseEtCage.dll
```

Pour tout remettre en état d'origine, copier ces fichiers vers leurs dossiers respectifs
dans `Assets\Mods\` (mêmes noms de fichiers), puis relancer GooseDesktop.

## Modifications apportées

### AcidGoose (`DefaultMod`)

- **Avant** : à chaque tick (~120 fois/s), 3 tâches étaient ajoutées au ThreadPool,
  chacune contenant une boucle infinie (`while(true)`), dont une sans aucun `Sleep`.
  Résultat : des milliers de threads et une saturation CPU.
- **Après** : rotation calculée directement à chaque tick (`Time.time * 720° % 360°`)
  et un honk toutes les 0,7 s. Aucun thread, aucune boucle infinie.
- Comportement conservé : la oie tourne en continu et honque régulièrement.

### OnePunchGoose

- **Avant** : pendant `ONEPUNCH`, un **nouveau thread était créé à chaque tick** (donc
  potentiellement des centaines de threads), et chaque particule allouait un
  `SolidBrush` blanc qui n'était jamais libéré (fuite GDI).
- **Après** :
  - un seul thread de coup de poing par `ONEPUNCH` (drapeau `punchStarted`) ;
  - une seule brosse blanche partagée par toutes les particules ;
  - plafond de sécurité de 2048 particules ;
  - culling des particules hors écran ;
  - suppression des allocations LINQ/tableaux inutiles dans le rendu ;
  - index des tâches `NabMouse` / `CustomMouseNab` mis en cache dans `Init` ;
  - correction de la coordonnée Y dans `LinearSmoothMove`
    (`val2.x` → `val2.y`, le déplacement initial utilisait X pour Y).
- La ressource audio `ONE_PUNCH` et le comportement visuel/sonore sont conservés.

### Autumn (`GooseAutumn`)

- **Avant** : `SetWindowLong` était appelé à chaque tick (~120 fois/s) pour appliquer
  le style de fenêtre, même quand rien ne changeait ; calculs inutiles dans
  `LeafPile.Init` ; toutes les feuilles étaient dessinées même hors écran.
- **Après** :
  - `SetWindowLong` n'est appelé que lorsque l'état (souris proche ou non) ou la
    fenêtre change ;
  - suppression du calcul de distance et des minima/maxima jamais utilisés ;
  - culling des feuilles et de l'ombre hors écran ;
  - normalisation du vecteur de coup de pied calculée une seule fois par `Kick`.
- Comportement conservé : mêmes tas de feuilles, mêmes couleurs, même animation.

### Honcker

- **Avant** : un booléen local était réinitialisé à chaque tick, donc le mod honquait
  **120 fois par seconde** tant que F était maintenu.
- **Après** : limitation à **5 honks par seconde** tant que F est maintenu, avec un
  honk immédiat au premier appui.

### HatGoos

- **Avant** : à chaque frame, `PostRenderEvent` recréait un tableau de `Vector2`,
  utilisait LINQ, puis un tableau de `Point` pour dessiner le chapeau.
- **Après** : tableau `Point[3]` réutilisé, calcul de rotation direct sans LINQ ni
  allocation par frame. La ressource image du chapeau est conservée.

### VitesseEtCage

- **Avant** : deux `Pen` étaient alloués (et libérés) à chaque frame d'affichage de
  la cage.
- **Après** : les deux `Pen` sont créés une seule fois et réutilisés.
- Le fichier `vitesse.txt`, la touche K et le rendu de la cage sont inchangés.

### CageCtrl (nouveau mod)

- **Raccourci** : `Ctrl + Maj + clic droit` enferme l'oie dans une cage visible,
  puis le même raccourci la libère.
- **Déplacement** : une fois l'oie en cage, maintenir le clic gauche dans la cage
  (sur le cadre ou sur l'oie) et déplacer la souris déplace la cage et l'oie.
  Le cadre passe en orange pendant la prise. Un clic hors de la cage est ignoré.
  La cage reste bloquée dans les limites de l'écran virtuel.
- Pendant la cage :
  - l'oie est bloquée sur place (`position`, `targetPos`, vitesse et accélération) ;
  - sa tâche en cours est remplacée par `Wander`, et elle y est ramenée à chaque tick ;
  - les attaques souris sont désactivées via `GooseConfig.settings.Task_CanAttackMouse`
    (accès par réflexion, sans référence dure à l'exécutable), réaffirmées à chaque
    tick avant la logique du jeu (le clic gauche de déplacement ne peut donc pas
    déclencher de morsure), puis restaurées à la sortie de cage ;
  - le curseur est libéré si l'oie était en train de le tirer ;
  - le cadre et les barreaux de la cage sont dessinés par-dessus l'oie.
- Le mod est complètement indépendant : il vit dans `Assets\Mods\CageCtrl\CageCtrl.dll`
  et n'altère pas les autres mods (la cage K de VitesseEtCage reste disponible).

### SilenceGoose (nouveau mod)

- **Raccourci** : `Ctrl + Maj + M` rend l'oie muette, puis le même raccourci
  réactive le son.
- Principe : le mod bascule `GooseConfig.settings.SilenceSounds` par réflexion
  (sans référence dure à l'exécutable). Le jeu relit ce réglage avant chaque son :
  honks, morsures (`CHOMP`), bruits de pattes (`PlayPat`) et boue (`PlayMudSquith`),
  y compris les honks déclenchés par les autres mods (Honcker, VitesseEtCage).
- À la mise en sourdine, les sons déjà en cours (honk / boue) sont coupés via
  `Sound.honkBiteSoundPlayer.Pause()` et `Sound.environmentSoundsPlayer.Pause()`.
  La musique de fond n'est pas touchée.
- Un petit badge « OIE MUETTE » / « OIE REACTIVEE » s'affiche 2,5 s au-dessus
  de l'oie pour confirmer le basculement.
- L'état de départ reprend la valeur de `SilenceSounds` présente dans `config.ini`
  (le fichier n'est jamais modifié : au redémarrage, le réglage de `config.ini`
  s'applique de nouveau).
- Aucun allocation par tick ; police et brosses du badge créées une seule fois.

### GoosePlus (mod principal, nouveau)

- **But** : fichier mod central qui regroupera les prochains ajouts de confort.
- **Bruit moins fréquent** : `config.ini` ne propose que `SilenceSounds` (couper ou non
  tous les sons). Les fréquences sont codées en dur : changements de tâche du jeu
  (toutes les 20 à 40 s, réglables via `MinWanderingTimeSeconds` /
  `MaxWanderingTimeSeconds`) et mods (`AcidGoose` honque toutes les 0,7 s, `Honcker`
  5 fois/s tant que F est maintenu). GoosePlus installe un limiteur sur
  `API.Goose.playHonckSound` : tous les honks lancés par les autres mods sont espacés
  d'au moins `HonkCooldownSeconds` (3 s par défaut).
- **Cacardement en poursuite** : quand l'oie poursuit la souris (`NabMouse`, ou
  `CustomMouseNab` de OnePunch), elle honque toutes les `ChaseHonkIntervalSeconds`
  (0,18 s par défaut) tant que la souris est à plus de `ChaseMinDistance` pixels.
  Les sons de base (`Honk1.mp3` à `Honk4.mp3`) sont réutilisés, aucun nouveau son.
- **Son du système** : `Ctrl + Maj + Haut` monte le son, `Ctrl + Maj + Bas` le baisse,
  par pas de `VolumeStepPercent` (5 % par défaut). Maintenir la touche enchaîne les pas.
  Le niveau est lu et réglé directement via CoreAudio (`IAudioEndpointVolume`), donc le
  vrai curseur Windows bouge. Si CoreAudio n'est pas disponible, repli sur les touches
  multimédia (`VK_VOLUME_UP` / `VK_VOLUME_DOWN`).
- **Luminosité de l'écran** : `Ctrl + Maj + Droite` augmente, `Ctrl + Maj + Gauche`
  diminue, par pas de `BrightnessStepPercent` (5 % par défaut), maintien = répétition.
  Passe par WMI (`root\wmi`, `WmiSetBrightness`) ; si l'écran ne l'expose pas, repli
  DDC/CI via `dxva2.dll`. Les appels lents (WMI/DDC) tournent dans un thread dédié
  `GoosePlusBrightness` (arrière-plan) pour ne jamais figer le jeu.
- **Petite animation** : à chaque réglage, une carte de 170 × 46 px apparaît au-dessus
  de l'oie pendant 1,7 s : icône (haut-parleur ou soleil), libellé « SON » / « LUMIERE »,
  pourcentage et barre qui glisse en douceur vers la nouvelle valeur, avec un léger
  rebond d'apparition. La carte est bornée à l'écran virtuel. Police, brosses, stylos et
  libellés de pourcentage sont mis en cache : aucune allocation par image.
- **Réglages** : `Assets\Mods\GoosePlus\GoosePlus.ini`, relu automatiquement toutes les
  2 s (modification à chaud sans redémarrer le jeu).
  - `HonkCooldownSeconds` : espacement minimal des honks des autres mods (3 s ; 0 = aucun limite).
  - `RapidChaseHonks`, `ChaseHonkIntervalSeconds`, `ChaseMinDistance` : cacardement en poursuite.
  - `VolumeHotkeys`, `VolumeStepPercent` : raccourcis et pas du son système.
  - `BrightnessHotkeys`, `BrightnessStepPercent` : raccourcis et pas de la luminosité.
  - `HotkeysNearGooseOnly`, `HotkeyRadius` : si `True`, les raccourcis ne réagissent que
    quand la souris est à moins de `HotkeyRadius` pixels de l'oie (évite les conflits
    avec les raccourcis des autres applications).
- Les honks de poursuite passent outre le limiteur, sinon ils seraient coupés.
- Les honks internes du jeu (changement de tâche) ne passent pas par l'API et ne sont
  donc pas limités ; pour les espacer, augmenter `MinWanderingTimeSeconds` et
  `MaxWanderingTimeSeconds` dans `config.ini`.
- Dépendance supplémentaire à la compilation : `System.Management.dll` (fourni avec
  .NET Framework, déjà présent sur Windows ; rien à copier à côté de la DLL).

### Mods non modifiés

- `RainbowStrobe.dll` et `Nett.dll` sont inchangés.
- `GooseDesktop.exe`, `config.ini`, `Assets\Images`, `Assets\Text`, `Assets\Sound`
  ne sont pas modifiés.

## Sources et recompilation

Les sources optimisées sont dans `_sources_optimisees\` (ce dossier n'est **pas**
scanné par le loader, qui ne lit que les sous-dossiers de `Assets\Mods`).

Pour recompiler :

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "_sources_optimisees\build.ps1"
```

Les DLL produites vont dans `_sources_optimisees\bin\`. Il faut ensuite les copier
dans `Assets\Mods` en respectant les noms de fichiers actuels :

| DLL compilée        | Destination                              |
|---------------------|------------------------------------------|
| `DefaultMod.dll`    | `Assets\Mods\AcidGoose\AcidGoose.dll`    |
| `GooseAutumn.dll`   | `Assets\Mods\Autumn\Autumn.dll`          |
| `Honcker.dll`       | `Assets\Mods\hokeur\Honcker.dll`         |
| `HatGoos.dll`       | `Assets\Mods\HatGoos\HatGoos.dll`        |
| `OnePunchGoose.dll` | `Assets\Mods\.OnePunchGoose\OnePunchGoose.dll` |
| `VitesseEtCage.dll` | `Assets\Mods\VitesseEtCage\VitesseEtCage.dll` |
| `CageCtrl.dll`      | `Assets\Mods\CageCtrl\CageCtrl.dll`      |
| `SilenceGoose.dll`  | `Assets\Mods\SilenceGoose\SilenceGoose.dll` |
| `GoosePlus.dll`     | `Assets\Mods\GoosePlus\GoosePlus.dll`    |

`build.ps1` ajoute automatiquement la référence `System.Management.dll` (fournie avec
.NET Framework) pour `GoosePlus`, et compile en C# 7.3 / x86 comme le jeu.

## Mode d'emploi rapide (raccourcis ajoutés)

| Raccourci                  | Effet                                          |
|----------------------------|------------------------------------------------|
| `Ctrl + Maj + clic droit`  | CageCtrl : enfermer / libérer l'oie            |
| Clic gauche maintenu       | CageCtrl : déplacer la cage et l'oie (sans morsure) |
| `Ctrl + Maj + M`           | SilenceGoose : oie muette / son réactivé       |
| `Ctrl + Maj + Haut / Bas`  | GoosePlus : monter / baisser le son du système |
| `Ctrl + Maj + Droite / Gauche` | GoosePlus : luminosité de l'écran          |

## Vérifications effectuées (sans exécuter GooseDesktop)

- compilation réussie des 9 DLL avec Roslyn (`csc.exe`, C# 7.3, .NET Framework) ;
- noms d'assembly, types `IMod` et `GooseTaskInfo` vérifiés par réflexion ;
- ressources `ONE_PUNCH` et `Default` (chapeau) relues avec succès ;
- analyse IL : plus aucun `QueueUserWorkItem` ; création de `Thread` uniquement
  pour les événements ponctuels de OnePunchGoose ; une seule `SolidBrush` partagée ;
  `SetWindowLong` présent uniquement dans la fonction d'Autumn prévue pour cela ;
  aucun `System.Linq` dans le rendu de HatGoos ;
- `CageCtrl` : harnais x86 dédié, 14 contrôles OK (enfermement, déplacement, bornes
  écran, anti-morsure réaffirmé, cadre de prise, libération) ;
- `SilenceGoose` : harnais x86 dédié OK (bascule du réglage, coupure des sons en cours,
  badge, restauration) ;
- `GoosePlus` v1.1 : harnais x86 dédié, 23 contrôles OK — version, création et relecture
  du `.ini`, lecture du son via CoreAudio, `ChangeVolume(0)` neutre, animation « SON »
  dessinée, lecture de la luminosité (WMI), `ChangeBrightness(0)` neutre, animation
  « LUMIERE » dessinée, appui/répétition/relâchement des raccourcis, relecture à chaud
  de `VolumeStepPercent`, `BrightnessStepPercent`, `HotkeysNearGooseOnly`, `HotkeyRadius`.
  Les tests utilisent des pas de 0 : le son et l'écran réels n'ont pas été modifiés ;
- DLL installées comparées à `_sources_optimisees\bin` (SHA-256 identiques) ;
- `GooseDesktop.exe` et `config.ini` inchangés (hash d'origine) ; aucun processus
  `GooseDesktop` lancé pendant tout le travail.
