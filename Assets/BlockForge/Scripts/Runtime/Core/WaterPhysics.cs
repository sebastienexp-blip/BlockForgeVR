using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Physique de l'eau pour tous les objets libres : poussée d'Archimède selon la partie immergée,
    /// freinage (linéaire et rotation), houle légère et éclaboussures à l'entrée. Les bois et objets légers
    /// flottent, la pierre et le métal coulent lentement, les corps flottent à fleur d'eau.
    /// </summary>
    public sealed class WaterPhysics : MonoBehaviour
    {
        public static WaterPhysics Instance { get; private set; }

        sealed class Body
        {
            public Rigidbody Rb;
            public float HalfH;     // demi-hauteur approximative
            public float Float;     // > 1 flotte, < 1 coule
            public bool Skip;       // animaux vivants, PNJ vivants (ils gèrent l'eau eux-mêmes)
            public RagdollEnemy Npc;
            public bool InWater;
        }

        readonly Dictionary<Rigidbody, Body> _bodies = new Dictionary<Rigidbody, Body>();
        readonly List<Rigidbody> _dead = new List<Rigidbody>();
        float _scan;
        int _splashBudget;
        float _splashReset;

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Physique de l'eau").AddComponent<WaterPhysics>();
        }

        void Rescan()
        {
            var all = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
            foreach (var rb in all)
            {
                if (rb == null || _bodies.ContainsKey(rb)) continue;
                int l = rb.gameObject.layer;
                if (l == Layers.Player || l == Layers.Hands || l == Layers.Held || l == Layers.UI) continue;
                var b = new Body { Rb = rb };
                var col = rb.GetComponent<Collider>();
                var size = col != null ? col.bounds.size : Vector3.one * 0.3f;
                var rbBounds = new Bounds(rb.worldCenterOfMass, Vector3.zero);
                foreach (var cc in rb.GetComponentsInChildren<Collider>()) if (cc.attachedRigidbody == rb && !cc.isTrigger) rbBounds.Encapsulate(cc.bounds);
                if (rbBounds.size.sqrMagnitude > 0.0001f) size = rbBounds.size;
                b.HalfH = Mathf.Clamp(Mathf.Min(size.y, Mathf.Max(size.x, size.z)) * 0.5f, 0.05f, 1.2f);
                b.Npc = rb.GetComponentInParent<RagdollEnemy>();
                bool animal = rb.GetComponentInParent<Animal>() != null;
                b.Skip = animal;
                var fs = rb.GetComponent<FallingStructure>();
                if (fs != null) b.Float = fs.FloatFactor;
                else if (b.Npc != null) b.Float = 1.06f;                       // corps humain : flotte à peine
                else if (l == Layers.Debris) b.Float = 0.72f;             // éclats de pierre : coulent
                else
                {
                    float vol = Mathf.Max(0.001f, size.x * size.y * size.z);
                    float dens = rb.mass / vol;                           // densité « jeu » (masses arbitraires)
                    b.Float = dens > 900f ? 0.75f : dens > 400f ? 0.95f : 1.35f;
                }
                _bodies[rb] = b;
            }
        }

        void FixedUpdate()
        {
            if (!Settings.WaterPhysics) return;
            var w = VoxelWorld.Instance;
            if (w == null) return;
            _scan -= Time.fixedDeltaTime;
            if (_scan <= 0f) { _scan = 0.6f; Rescan(); }
            if (Time.time > _splashReset) { _splashReset = Time.time + 0.5f; _splashBudget = 3; }

            float dt = Time.fixedDeltaTime, t = Time.time;
            var g = Physics.gravity;
            _dead.Clear();
            foreach (var kv in _bodies)
            {
                var b = kv.Value;
                var rb = b.Rb;
                if (rb == null) { _dead.Add(kv.Key); continue; }
                if (b.Skip || rb.isKinematic || rb.IsSleeping()) continue;
                if (b.Npc != null && b.Npc.Alive && !b.Npc.Swimming) { b.InWater = false; continue; }

                var com = rb.worldCenterOfMass;
                float bottom = com.y - b.HalfH;
                int bx = Mathf.FloorToInt(com.x), bz = Mathf.FloorToInt(com.z);
                int by = Mathf.FloorToInt(bottom);
                if (w.Get(bx, by, bz) != Block.Water) { b.InWater = false; continue; }
                int top = by;
                while (top < by + 6 && w.Get(bx, top + 1, bz) == Block.Water) top++;
                float surface = top + 1f - 0.12f + Mathf.Sin(t * 1.6f + com.x * 0.7f + com.z * 0.45f) * 0.035f;
                float sub = Mathf.Clamp01((surface - bottom) / (2f * b.HalfH));
                if (sub <= 0f) { b.InWater = false; continue; }

                var v = rb.linearVelocity;
                if (!b.InWater)
                {
                    b.InWater = true;
                    if (v.y < -2.2f && _splashBudget > 0)
                    {
                        _splashBudget--;
                        var sp = new Vector3(com.x, surface, com.z);
                        FX.Splash(sp);
                        Sfx.Play(Sfx.Splash, sp, Mathf.Clamp01(-v.y / 9f) * Mathf.Clamp(rb.mass, 0.3f, 1.5f), Random.Range(0.85f, 1.2f));
                        rb.linearVelocity = new Vector3(v.x * 0.7f, v.y * 0.45f, v.z * 0.7f);   // impact sur l'eau
                        v = rb.linearVelocity;
                    }
                }
                // Poussée d'Archimède (accélération, indépendante de la masse arbitraire)
                rb.AddForce(-g * (b.Float * sub), ForceMode.Acceleration);
                // Freinage hydrodynamique : quadratique + linéaire, plus fort à la verticale
                float k = (1.2f + 2.6f * sub);
                var drag = new Vector3(v.x * k, v.y * (k * 1.4f), v.z * k) + v * (v.magnitude * 0.25f * sub);
                rb.AddForce(-drag, ForceMode.Acceleration);
                rb.angularVelocity *= Mathf.Clamp01(1f - dt * (1.5f + 3f * sub));
                // Légère dérive (courant / houle)
                rb.AddForce(new Vector3(Mathf.Sin(t * 0.3f + com.z * 0.2f), 0f, Mathf.Cos(t * 0.27f + com.x * 0.2f)) * (0.12f * sub), ForceMode.Acceleration);
            }
            foreach (var d in _dead) _bodies.Remove(d);
        }
    }
}
