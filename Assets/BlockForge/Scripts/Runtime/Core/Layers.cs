using UnityEngine;

namespace BlockForge
{
    /// <summary>Couches physiques (par numéro : pas besoin de les nommer dans les réglages du projet).</summary>
    public static class Layers
    {
        public const int World = 0;   // terrain en cubes
        public const int Player = 8;  // corps du joueur (capsule) et zone de la tête
        public const int Hands = 9;   // mains physiques
        public const int Held = 10;   // objet tenu en main
        public const int Enemy = 11;  // ragdolls
        public const int Props = 12;  // objets libres (armes posées, caisses, TNT…)
        public const int Debris = 13; // petits éclats physiques
        public const int UI = 14;     // menus en VR (visés au laser)

        public const int WorldMask = 1 << World;
        public const int UIMask = 1 << UI;
        public const int GrabMask = (1 << Props) | (1 << Enemy) | (1 << Held) | (1 << Debris);

        public static void Setup()
        {
            Physics.IgnoreLayerCollision(Hands, Player, true);
            Physics.IgnoreLayerCollision(Hands, Hands, true);
            Physics.IgnoreLayerCollision(Held, Player, true);
            Physics.IgnoreLayerCollision(Held, Hands, true);
            Physics.IgnoreLayerCollision(Debris, Player, true);
            Physics.IgnoreLayerCollision(Debris, Debris, true);
            Physics.IgnoreLayerCollision(Debris, Hands, true);
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(UI, i, true);
        }

        public static void SetRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetRecursive(t.gameObject, layer);
        }
    }
}
