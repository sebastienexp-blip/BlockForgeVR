using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Enemies
{
    /// <summary>
    /// Finitions d'animation des personnages importés, appliquées aux os après la physique :
    /// - pieds : à plat au sol pendant l'appui, talon qui se lève et orteils qui poussent au décollage,
    ///   pointe relevée pendant le passage de la jambe (au lieu d'un pied figé au bout du tibia) ;
    /// - colonne : les vertèbres entre le bassin et le haut du dos se partagent la flexion et la torsion
    ///   (le tronc se plie en douceur au lieu de casser à un seul endroit).
    /// Rien n'est appliqué quand le corps est en ragdoll (mort, saisi, assommé).
    /// </summary>
    public sealed class ModelAnim : MonoBehaviour
    {
        public RagdollEnemy Owner;
        public Transform FootL, FootR;
        public Transform Pelvis, Chest;
        Quaternion _footBindL, _footBindR, _pelvisBind, _chestBind;
        readonly List<Transform> _spine = new List<Transform>();
        readonly List<Quaternion> _spineBind = new List<Quaternion>();
        float _w;

        /// <summary>À appeler une fois, personnage debout dans sa pose de départ (après le rattachement des os).</summary>
        public void Bind(float yaw, List<Transform> spine)
        {
            var inv = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f));
            if (FootL != null) _footBindL = inv * FootL.rotation;
            if (FootR != null) _footBindR = inv * FootR.rotation;
            _pelvisBind = Pelvis.rotation; _chestBind = Chest.rotation;
            _spine.Clear(); _spineBind.Clear();
            if (spine != null) foreach (var b in spine) if (b != null) { _spine.Add(b); _spineBind.Add(b.rotation); }
        }

        void LateUpdate()
        {
            if (Owner == null) { enabled = false; return; }
            float want = Owner.Crawling ? 0f : Owner.AnimWeight;
            _w = Mathf.MoveTowards(_w, want, Time.deltaTime * 4f);
            if (_w <= 0.001f) return;
            var root = Quaternion.Euler(0f, Owner.RootYaw, 0f);
            float walk = Mathf.Clamp01(Owner.MoveSpeed / 1.1f);
            float phi = Owner.WalkPhase;
            Foot(FootL, _footBindL, root, phi, walk);
            Foot(FootR, _footBindR, root, phi + Mathf.PI, walk);
            Spine();
        }

        /// <summary>Angle du pied (degrés, + = pointe vers le bas) selon la phase de la jambe.</summary>
        static float FootPitch(float ph)
        {
            float u = Mathf.Repeat(ph, Mathf.PI * 2f) / (Mathf.PI * 2f); // 0.25 = attaque du talon, 0.75 = décollage
            if (u >= 0.25f && u < 0.62f) return 0f;                                        // appui : à plat
            if (u >= 0.62f && u < 0.75f) return Mathf.SmoothStep(0f, 24f, (u - 0.62f) / 0.13f); // talon qui se lève
            if (u >= 0.75f && u < 0.88f) return Mathf.SmoothStep(24f, -8f, (u - 0.75f) / 0.13f); // la pointe se relève
            float v = u >= 0.88f ? (u - 0.88f) / 0.37f : (u + 0.12f) / 0.37f;                  // passage puis attaque
            return Mathf.SmoothStep(-8f, -3f, Mathf.Clamp01(v));
        }

        void Foot(Transform foot, Quaternion bind, Quaternion root, float ph, float walk)
        {
            if (foot == null) return;
            var right = root * Vector3.right;
            var flat = Quaternion.AngleAxis(FootPitch(ph) * walk, right) * root * bind;
            foot.rotation = Quaternion.Slerp(foot.rotation, flat, _w);
        }

        void Spine()
        {
            int n = _spine.Count;
            if (n == 0 || Pelvis == null || Chest == null) return;
            var dp = Pelvis.rotation * Quaternion.Inverse(_pelvisBind);
            var dc = Chest.rotation * Quaternion.Inverse(_chestBind);
            for (int i = 0; i < n; i++)
            {
                var b = _spine[i]; if (b == null) continue;
                float f = (i + 1f) / (n + 1f);
                var want = Quaternion.Slerp(dp, dc, f) * _spineBind[i];
                b.rotation = Quaternion.Slerp(b.rotation, want, _w);
            }
        }
    }
}
