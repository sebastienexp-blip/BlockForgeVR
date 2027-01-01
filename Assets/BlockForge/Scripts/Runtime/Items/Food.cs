using BlockForge.Enemies;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Items
{
    public enum FoodKind { Fruit, Vegetable, Bread, Meat }

    /// <summary>
    /// Nourriture : on la porte à la bouche pour croquer dedans (une vraie bouchée est arrachée au fruit,
    /// la vie remonte). On peut aussi la tendre devant la gueule d'un animal ou la bouche d'un PNJ :
    /// il mange dans la main, se soigne et devient amical.
    /// </summary>
    public sealed class Food : MonoBehaviour
    {
        public FoodKind Kind = FoodKind.Fruit;
        public float Nutrition = 12f;   // points de vie rendus au total
        public int Bites = 3;
        public bool Crunchy = true;
        public Color Inside = new Color(0.97f, 0.93f, 0.75f);
        public string Label = "fruit";

        Grabbable _grab;
        float _nextBite, _nextScan;
        int _bitesLeft;

        void Awake()
        {
            _grab = GetComponent<Grabbable>();
            _bitesLeft = Mathf.Max(1, Bites);
        }

        /// <summary>Recopie les réglages (pour les morceaux d'un fruit coupé).</summary>
        public void CopyFrom(Food o, float share)
        {
            Kind = o.Kind; Crunchy = o.Crunchy; Inside = o.Inside; Label = o.Label;
            Nutrition = o.Nutrition * share;
            _bitesLeft = Bites = Mathf.Max(1, Mathf.RoundToInt(o._bitesLeft * share));
        }

        Bounds WorldBounds()
        {
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(transform.position, Vector3.one * 0.05f);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        void Update()
        {
            if (_grab == null || _grab.Holders == 0) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            var head = rig.Head;
            var mouth = head.position - head.up * 0.075f + head.forward * 0.05f;
            var b = WorldBounds();
            if (Time.time >= _nextBite && b.SqrDistance(mouth) < 0.06f * 0.06f)
            {
                _nextBite = Time.time + 0.65f;
                PlayerBite(rig, mouth);
                return;
            }
            // Tendre la nourriture à une créature
            if (Time.time < _nextScan) return;
            _nextScan = Time.time + 0.2f;
            var c = b.center;
            foreach (var a in Animal.All)
            {
                if (a == null || !a.enabled) continue;
                var m = a.MouthPosition;
                if ((m - c).sqrMagnitude < 0.3f * 0.3f + b.extents.sqrMagnitude && a.WillEat(this)) { if (a.Eat(this)) { TakeBite(m, true); Achievements.Add("feed"); } return; }
            }
            foreach (var e in RagdollEnemy.All)
            {
                if (e == null || !e.Alive) continue;
                var m = e.MouthPosition;
                if ((m - c).sqrMagnitude < 0.25f * 0.25f + b.extents.sqrMagnitude && e.WillEat(this)) { if (e.Eat(this)) { TakeBite(m, true); Achievements.Add("feed"); } return; }
            }
        }

        void PlayerBite(VRRig rig, Vector3 mouth)
        {
            float heal = Nutrition / Mathf.Max(1, Bites) * (Kind == FoodKind.Meat ? 0.5f : 1f); // viande crue : moins nourrissante
            if (heal < 0f) { rig.Damage(-heal); Sfx.Play("voices/gurgle", mouth, 0.7f, 1.1f); }   // poisson-globe : poison
            else rig.HealBy(heal);
            Achievements.Add("eat");
            foreach (var h in new[] { rig.LeftHand, rig.RightHand }) if (h.Held != null && h.Held.gameObject == gameObject) h.Ctrl.Haptic(0.35f, 0.08f);
            TakeBite(mouth, false);
        }

        /// <summary>
        /// Une bouchée : le morceau le plus proche de la bouche est réellement arraché (coupe du maillage),
        /// avec des miettes et le bruit qui va avec. Plus rien à manger : l'objet disparaît.
        /// </summary>
        public void TakeBite(Vector3 mouth, bool creature)
        {
            _bitesLeft--;
            Sfx.Play(Crunchy ? "world/eat_crunch" : "world/eat_soft", mouth, creature ? 0.7f : 0.8f, creature ? 0.85f : 1f);
            FX.Poof(mouth, Inside, 6);
            if (_bitesLeft <= 0) { Destroy(gameObject); if (!creature) Sfx.Play("world/gulp", mouth, 0.5f, 1f); return; }
            var b = WorldBounds();
            var toward = (b.center - mouth);
            if (toward.sqrMagnitude < 1e-6f) toward = transform.forward;
            var n = toward.normalized;
            // Profondeur de la bouchée : environ un tiers de ce qui reste
            float size = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z))) * 2f;
            var closest = b.ClosestPoint(mouth);
            var plane = new Plane(n, closest + n * Mathf.Clamp(size / (_bitesLeft + 1), 0.015f, 0.05f));
            var junk = new GameObject("Bouchée");
            var kept = new System.Collections.Generic.List<MeshFilter>(); var free = new System.Collections.Generic.List<MeshFilter>();
            MeshSlicer.SplitRenderers(transform, plane, true, junk.transform, MeshSlicer.CapMaterial(Inside), out float kv, out float fv, kept, free);
            Destroy(junk);
            if (kv < 0.00002f || kept.Count == 0) { Destroy(gameObject); return; }
            MeshSlicer.AddColliders(kept, gameObject.layer);
            var rb = GetComponent<Rigidbody>();
            if (rb != null && kv + fv > 0f) rb.mass = Mathf.Max(0.02f, rb.mass * kv / (kv + fv));
        }
    }
}
