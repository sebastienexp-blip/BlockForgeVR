# BLOCKFORGE VR (nom provisoire)

Bac à sable VR pour **Meta Quest 3**, fait avec Unity 6 (URP + OpenXR) :
un monde en cubes façon Minecraft où l'on fait ce qu'on veut, avec des **mains physiques** façon Bonelab / Blade & Sorcery.

## Ce que contient la version 0.1

- **Monde en cubes** de 128 × 128 blocs (collines, déserts, montagnes enneigées, forêts, grottes, minerais), sauvegardé automatiquement.
- **Casser** les blocs en les frappant (poing, pioche, hache, pelle, masse… chaque outil a son bonus) ou au laser (main gauche).
- **Construire** au laser (main droite) avec 21 blocs (planches, pierre, briques, laine, or, TNT…).
- **Mains physiques** : elles ne traversent pas les murs, attrapent tout (le poids se ressent), lancent, frappent.
- **Grimper partout** : on s'agrippe à n'importe quel bloc avec le grip et on se hisse (on peut se propulser en lâchant).
- **Armes et objets** : épée, hache, pioche, pelle, masse, lance, lance-pierres automatique, TNT à allumer et lancer, caisse, ballon.
- **TNT** (bloc ou objet) : vraies explosions qui creusent des cratères, projettent tout et s'enchaînent.
- **Ennemis ragdoll actifs** : zombies et golems qui marchent vers toi et frappent ; on peut les frapper, les attraper,
  les lancer contre un mur, leur trancher un membre à l'épée (pas de sang, des nuages de poussière). Mannequin d'entraînement.
- **Eau** : mers et lacs avec plages, nage (A pour remonter), objets et corps qui flottent, vue bleutée sous l'eau.
- **Étuis** façon Bonelab : lâcher une arme près de la hanche (gauche/droite) ou du dos pour la ranger, l'attraper pour la reprendre.
- **Arc** : tenir l'arc, attraper la corde avec l'autre main (grip), tirer et lâcher ; les flèches se plantent.
- **Torches** qui éclairent la nuit.
- **46 espèces d'animaux** en cubes (modèles originaux) : ferme (vache, cochon, mouton, poule, cheval, âne, chèvre, lama…), sauvages
  (cerf, renard, loup, ours, panda, singe, lion, tigre, zèbre, girafe, éléphant, hippopotame, rhinocéros, chameau, kangourou, autruche…),
  amphibies (tortue, grenouille, crabe, crocodile, pingouin), volants (perroquet, abeille, chauve-souris, aigle) et marins
  (poissons, calamar, méduse, axolotl, dauphin, requin, orque, baleine, raie manta). Paisibles, neutres, prédateurs ou compagnon (le chien suit).
- **256 blocs** aux textures originales dessinées par code : pierres, minerais (jeu de base + mods), métaux, gemmes, 17 essences de bois,
  nature, terres, 16 couleurs de laine/béton/terre cuite/verre, décoration, mondes étranges, matériaux de mods.
- **Personnages** (18, designs originaux) : villageois (fermier, forgeron, bibliothécaire, marchand, boulanger, pêcheur,
  bûcheron, médecin) qui parlent et fuient le danger ; alliés (garde, chevalier et archère qui te suivent, roi) qui combattent ;
  ennemis (bandit, chef bandit, pirate, ninja, squelette archer qui tire des flèches, mage noir qui lance des orbes).
- **Village** généré près du départ : maisons, forge, puits, champ, chemins, lampadaires.
- **Physique façon Blade & Sorcery / Bonelab** : estoc (la lame s'enfonce et reste plantée, on la ressort d'un coup sec),
  décapitation et démembrement à la lame, membres arrachés en tirant fort, option « Sang ».
- **Météo** (soleil, nuages, pluie, orage, neige, brouillard) et **heure** réglables, cycle jour/nuit.
- Sons et textures générés par code (aucun fichier externe).

## Commandes (manettes Touch)

| Action | Commande |
|---|---|
| Marcher / courir | Joystick gauche (clic = courir) |
| Tourner | Joystick droit (crans de 45°) |
| Sauter | A (saut automatique sur une marche d'un bloc) |
| Attraper / grimper | Grip (gâchette du majeur) |
| Poser un bloc | Gâchette droite (main vide) : viser, relâcher |
| Retirer un bloc | Gâchette gauche (main vide) : viser, relâcher |
| Changer de bloc | B |
| Choisir objet / ennemi | Y |
| Faire apparaître | X |
| Utiliser l'objet tenu | Gâchette (allumer la TNT, tirer…) |
| Menu et options | Bouton Menu (manette gauche), viser au laser + gâchette |

## Menu (10 onglets)

Jeu (difficulté, invincible, ennemis automatiques, ralenti, gravité…), Déplacement (vitesse, rotation fluide ou par crans,
saut auto, vignette de confort, mode assis, taille), Mains & combat (force, poids ressenti, lancer, escalade, vibrations,
dégâts, démembrement, style des mains), Construction, Blocs (choix visuel), Créer (objets et ennemis), Graphismes
(résolution, MSAA, ombres, distance, particules, cycle jour/nuit, heure), Audio, Monde (type de monde, nouveau monde,
sauvegarde…), Infos (statistiques, FPS, commandes). Tout est sauvegardé automatiquement.

Le poignet gauche affiche le bloc choisi, l'objet à créer, la vie et le nombre d'ennemis vaincus.

## Construire l'APK (sans PC)

La compilation passe par le dépôt **SpinArena**, qui contient déjà la licence Unity :
1. https://github.com/sebastienexp-blip/SpinArena/actions → **BlockForge VR — APK Quest** → **Run workflow**.
2. Au bout d'environ 20 min, l'APK est ici :
   https://github.com/sebastienexp-blip/SpinArena/releases/download/blockforge-quest/BlockForgeVR.apk

(Le fichier `.github/workflows/build.yml` de ce dépôt fonctionne aussi si on y ajoute les secrets
`UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`.)

## Installer sur le Quest 3

Le casque doit être en **mode développeur** (appli Meta Horizon sur le téléphone → Appareils → Mode développeur).
Ensuite, au choix :
- avec le téléphone Android : une appli de sideload type « Bugjaeger » ou « Mobile VR Station » + câble USB-C vers USB-C ;
- avec SideQuest (sur un ordinateur emprunté).

Le jeu apparaît dans la bibliothèque du casque, rubrique **Sources inconnues**.

## Structure

- `Assets/BlockForge/Scripts/Editor/Builder.cs` : configuration automatique (URP, OpenXR + Meta Quest, Android) et construction.
- `Assets/BlockForge/Scripts/Runtime/` : le jeu (tout est construit par code au démarrage).
  - `Voxel/` monde en cubes, `Player/` corps VR et mains physiques, `Items/` armes et objets,
    `Enemies/` ragdolls, `FX/` sons, effets et explosions, `Core/` démarrage et règles du bac à sable.
