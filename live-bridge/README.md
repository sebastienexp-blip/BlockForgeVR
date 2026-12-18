# BlockForge VR — mode Live TikTok

Termux ne sert qu'à **relayer ton live** au casque. **Tous les réglages se font dans le jeu** : montre → onglet **Live**.

## Installation (une seule fois, dans Termux)

```
curl -sL https://raw.githubusercontent.com/sebastienexp-blip/BlockForgeVR/main/live-bridge/install-termux.sh | bash
```

## À chaque live

1. Téléphone et Quest sur **le même Wi-Fi**.
2. Dans Termux : `bfl` (ton pseudo TikTok est demandé la première fois, puis mémorisé).
3. Lance ton live TikTok, puis le jeu dans le casque : il trouve le pont tout seul (● LIVE au-dessus de la montre).

Autres commandes : `bfl --test` (faux commentaires et cadeaux pour essayer sans live), `bfl autre_pseudo`, `bfl maj` (mise à jour).

## Dans le jeu (montre → Live)

- **Fil** : commentaires, cadeaux, likes, abonnements avec photo de profil et pseudo. Touche un commentaire ou un cadeau pour créer une règle avec.
- **Règles** : « déclencheur → action » (cadeau précis ou n'importe lequel, mot-clé, tous les N likes, abonnement, partage, arrivée) avec quantité, puissance, durée, délai, délai par spectateur, probabilité, maximum, multiplication par combo, annonce en grand, pseudo + photo au-dessus de ce qui apparaît.
- **Affichage** : fil sur la montre / devant les yeux / masqué, nombre de lignes, taille, ce qu'on affiche, limite de PNJ, débit d'actions, distance d'apparition.
- **Tests** : chaque action d'un toucher, et simulation de cadeau / commentaire / likes / abonnement.

30 actions : zombie, horde, boss géant, PNJ, allié, animal, arme dans la main, pluie d'armes, objet, explosion, pluie de météores, foudre, pluie de TNT, pluie de blocs, météo, nuit, jour, gravité lunaire, ralenti, propulsion, soin, dégâts, tour, mur, cage, feu d'artifice, remerciement, tout supprimer, tout le monde au sol, téléportation.
