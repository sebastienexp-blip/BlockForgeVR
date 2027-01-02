using System.Collections;
using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Enemies
{
    /// <summary>
    /// Animal en cubes construit à partir de sa fiche (<see cref="Species"/>) : terrestre, marin, volant ou amphibie ;
    /// paisible, neutre (se défend si on l'attaque), prédateur ou compagnon (le chien suit le joueur).
    /// On peut le frapper, l'attraper et le porter.
    /// </summary>
    public sealed class Animal : MonoBehaviour
    {
        public static readonly List<Animal> All = new List<Animal>();
        public static string[] Names
        {
            get
            {
                var n = new string[Species.All.Count];
                for (int i = 0; i < n.Length; i++) n[i] = Species.All[i].Name;
                return n;
            }
        }

        public Species Sp { get; private set; }
        Rigidbody _rb;
        readonly List<Transform> _legs = new List<Transform>(); int _animTick;
        readonly List<Transform> _wings = new List<Transform>();
        readonly List<Transform> _tentacles = new List<Transform>();
        Transform _head, _tail;
        float _health;
        Vector3 _dir, _target;
        float _nextDecision, _angryUntil, _fleeUntil, _phase, _nextSound, _lastHit, _nextBite;
        bool _dead;
        public bool IsDead => _dead;
        /// <summary>Familier d'un spectateur : ne meurt jamais (il encaisse, sursaute et se relève).</summary>
        public bool Immortal;
        public float LastCheer { get; private set; }

        /// <summary>Le familier se réjouit (son maître est là) : petit bond, queue qui remue, il suit le joueur un moment.</summary>
        public void Cheer()
        {
            LastCheer = Time.unscaledTime;
            _friendUntil = Time.time + 60f;
            _flinchT = 0f;
            if (_rb != null && !_rb.isKinematic && !_dead) _rb.AddForce(Vector3.up * 2.2f, ForceMode.VelocityChange);
            if (Random.value < 0.7f) Sfx.Play(Call(out float p), transform.position + Vector3.up * _height * 0.7f, 0.55f, p * 1.1f);
        }
        float _bodyBottom, _height, _amount;
        float _limp, _flinchT = -1f, _nextNuzzle;   // boiterie après un coup à la patte, sursaut
        Quaternion _tailBase = Quaternion.identity;

        // ───────────────────────── Fabrication ─────────────────────────
        public static Animal Spawn(int speciesIndex, Vector3 pos) => Spawn(Species.All[Mathf.Clamp(speciesIndex, 0, Species.All.Count - 1)], pos);

        public static Animal Spawn(Species sp, Vector3 pos)
        {
            var go = new GameObject(sp.Name);
            go.layer = Layers.Props;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
            var a = go.AddComponent<Animal>();
            a.Sp = sp;
            a._health = sp.Health * (sp.Temper == Temper.Hostile ? Settings.EnemyHealthMult : 1f);
            a.Build();

            a._rb = go.AddComponent<Rigidbody>();
            var b = sp.Body;
            a._rb.mass = Mathf.Clamp(b.x * b.y * b.z * 450f, 0.3f, 400f);
            a._rb.interpolation = RigidbodyInterpolation.Interpolate;
            a._rb.angularDamping = 2f;
            a._rb.maxAngularVelocity = 12f;
            if (sp.Habitat == Habitat.Air) a._rb.useGravity = false;
            // Centre de gravité bas : l'animal ne bascule pas au moindre choc
            else if (sp.Habitat != Habitat.Water) a._rb.centerOfMass = new Vector3(0f, sp.Legs > 0 ? sp.LegHeight * 0.55f : sp.Body.y * 0.25f, 0f);
            go.AddComponent<Items.Grabbable>().DisplayName = sp.Name;
            Sandbox.Register(go);
            BodyProxy.Attach(go, 9f);
            return a;
        }

        Color Or(Color c, Color fallback) => c.a > 0f ? c : fallback;

        void Build()
        {
            var sp = Sp;
            var b = sp.Body;
            bool water = sp.Habitat == Habitat.Water;
            float legH = sp.Legs > 0 ? sp.LegHeight : 0f;
            _bodyBottom = legH;
            float by = legH + b.y / 2f;
            var bodyC = sp.BodyColor;
            var body = Box(transform, new Vector3(0, by, 0), b, bodyC, true);
            if (sp.Translucent) body.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(bodyC.r, bodyC.g, bodyC.b, 0.6f));
            if (sp.BellyColor.a > 0f) Box(transform, new Vector3(0, legH + b.y * 0.12f, b.z * 0.02f), new Vector3(b.x * 1.02f, b.y * 0.26f, b.z * 0.85f), sp.BellyColor, false);
            _height = by + b.y / 2f;

            // Taches et rayures
            var rng = new System.Random(sp.Name.GetHashCode());
            for (int i = 0; i < sp.Stripes; i++)
            {
                float z = Mathf.Lerp(-b.z * 0.4f, b.z * 0.4f, sp.Stripes == 1 ? 0.5f : i / (float)(sp.Stripes - 1));
                Box(transform, new Vector3(0, by + b.y * 0.1f, z), new Vector3(b.x * 1.03f, b.y * 0.85f, Mathf.Max(0.02f, b.z * 0.045f)), sp.MarkColor, false);
            }
            for (int i = 0; i < sp.Spots; i++)
            {
                float s = Mathf.Min(b.x, b.z) * (0.18f + (float)rng.NextDouble() * 0.15f);
                int face = rng.Next(3);
                float u = ((float)rng.NextDouble() - 0.5f) * 0.8f, v = ((float)rng.NextDouble() - 0.5f) * 0.7f;
                var p = face == 0 ? new Vector3(b.x * u, by + b.y / 2f + 0.004f, b.z * v)
                      : new Vector3((face == 1 ? 1 : -1) * (b.x / 2f + 0.004f), by + b.y * v * 0.8f, b.z * u);
                var size = face == 0 ? new Vector3(s, 0.01f, s) : new Vector3(0.01f, s, s);
                Box(transform, p, size, sp.MarkColor, false);
            }
            if (sp.Shell) Box(transform, new Vector3(0, by + b.y * 0.45f, 0), new Vector3(b.x * 1.1f, b.y * 0.9f, b.z * 1.05f), sp.MarkColor, false);
            if (sp.Hump || sp.DoubleHump)
            {
                Box(transform, new Vector3(0, by + b.y * 0.6f, sp.DoubleHump ? b.z * 0.18f : 0), new Vector3(b.x * 0.6f, b.y * 0.4f, b.z * 0.25f), bodyC * 0.95f, false);
                if (sp.DoubleHump) Box(transform, new Vector3(0, by + b.y * 0.6f, -b.z * 0.2f), new Vector3(b.x * 0.6f, b.y * 0.4f, b.z * 0.25f), bodyC * 0.95f, false);
            }

            // Cou et tête
            var headC = Or(sp.HeadColor, bodyC);
            Vector3 headPos;
            if (sp.Neck > 0f)
            {
                var pivot = new Vector3(0, by + b.y * 0.3f, b.z / 2f - 0.05f);
                var rot = Quaternion.Euler(sp.NeckTilt, 0, 0);
                float nw = Mathf.Max(0.08f, sp.Head.x * 0.7f);
                var neck = Box(transform, pivot + rot * new Vector3(0, sp.Neck / 2f, 0), new Vector3(nw, sp.Neck, nw), Or(sp.NeckColor, bodyC), true);
                neck.transform.localRotation = rot;
                if (sp.HorseMane) { var m = Box(transform, pivot + rot * new Vector3(0, sp.Neck / 2f, -nw * 0.55f), new Vector3(nw * 0.35f, sp.Neck * 0.95f, nw * 0.3f), sp.MarkColor, false); m.transform.localRotation = rot; }
                headPos = pivot + rot * new Vector3(0, sp.Neck, 0) + new Vector3(0, sp.Head.y * 0.2f + sp.HeadUp, sp.Head.z * 0.3f);
            }
            else headPos = new Vector3(0, by + b.y * 0.15f + sp.HeadUp, b.z / 2f + sp.Head.z / 2f - 0.02f);

            if (sp.Head.x > 0.02f)
            {
                var head = Box(transform, headPos, sp.Head, headC, true);
                _head = head.transform;
                var h = sp.Head;
                var ht = _head;
                // Yeux
                float eyeS = Mathf.Clamp(h.x * 0.16f, 0.02f, 0.09f);
                foreach (var x in new[] { -1f, 1f })
                {
                    if (sp.EyePatches) Box(ht, new Vector3(x * h.x * 0.25f, h.y * 0.1f, h.z / 2f + 0.002f), new Vector3(eyeS * 2.2f, eyeS * 2f, 0.01f), sp.MarkColor, false, false, true);
                    Box(ht, new Vector3(x * h.x * 0.27f, h.y * 0.12f, h.z / 2f + 0.006f), new Vector3(eyeS, eyeS, 0.01f), sp.EyeColor, false, true, true);
                }
                if (sp.MaskFace) Box(ht, new Vector3(0, -h.y * 0.05f, h.z / 2f + 0.003f), new Vector3(h.x * 0.7f, h.y * 0.6f, 0.01f), new Color(0.85f, 0.7f, 0.55f), false, false, true);
                if (sp.Snout) Box(ht, new Vector3(0, -h.y * 0.2f, h.z / 2f + h.z * 0.15f), new Vector3(h.x * 0.5f, h.y * 0.35f, h.z * 0.32f), headC * 0.88f, false, false, true);
                if (sp.Beak) Box(ht, new Vector3(0, -h.y * 0.05f, h.z / 2f + h.z * 0.25f), new Vector3(h.x * 0.35f, h.y * 0.22f, h.z * 0.55f), new Color(0.95f, 0.7f, 0.15f), false, false, true);
                if (sp.Wattle) Box(ht, new Vector3(0, -h.y * 0.35f, h.z / 2f + 0.01f), new Vector3(h.x * 0.3f, h.y * 0.25f, h.z * 0.15f), new Color(0.85f, 0.15f, 0.15f), false, false, true);
                if (sp.Ears || sp.LongEars || sp.FloppyEars)
                    foreach (var x in new[] { -1f, 1f })
                    {
                        if (sp.LongEars) Box(ht, new Vector3(x * h.x * 0.25f, h.y * 0.5f + h.y * 0.45f, -h.z * 0.1f), new Vector3(h.x * 0.18f, h.y * 0.9f, h.z * 0.12f), headC, false, false, true);
                        else if (sp.FloppyEars) Box(ht, new Vector3(x * (h.x / 2f + 0.015f), h.y * 0.05f, -h.z * 0.05f), new Vector3(0.03f, h.y * 0.6f, h.z * 0.35f), headC * 0.75f, false, false, true);
                        else Box(ht, new Vector3(x * h.x * 0.33f, h.y / 2f + h.y * 0.12f, -h.z * 0.15f), new Vector3(h.x * 0.2f, h.y * 0.25f, h.z * 0.12f), headC * 0.9f, false, false, true);
                    }
                if (sp.BigEars) foreach (var x in new[] { -1f, 1f }) Box(ht, new Vector3(x * (h.x / 2f + h.x * 0.3f), 0, -h.z * 0.2f), new Vector3(h.x * 0.6f, h.y * 0.85f, 0.05f), headC * 0.92f, false, false, true).transform.localRotation = Quaternion.Euler(0, x * 25f, 0);
                if (sp.Horns) foreach (var x in new[] { -1f, 1f }) Box(ht, new Vector3(x * h.x * 0.45f, h.y * 0.55f, -h.z * 0.1f), new Vector3(h.x * 0.15f, h.y * 0.3f, h.x * 0.15f), new Color(0.9f, 0.88f, 0.78f), false, false, true);
                if (sp.CurvedHorns) foreach (var x in new[] { -1f, 1f }) Box(ht, new Vector3(x * h.x * 0.25f, h.y * 0.6f, -h.z * 0.3f), new Vector3(h.x * 0.15f, h.y * 0.5f, h.x * 0.15f), new Color(0.55f, 0.5f, 0.45f), false, false, true).transform.localRotation = Quaternion.Euler(-35f, 0, 0);
                if (sp.Horn) Box(ht, new Vector3(0, h.y * 0.25f, h.z / 2f + 0.02f), new Vector3(h.x * 0.15f, h.y * 0.55f, h.x * 0.15f), new Color(0.85f, 0.82f, 0.72f), false, false, true).transform.localRotation = Quaternion.Euler(-20f, 0, 0);
                if (sp.Ossicones) foreach (var x in new[] { -1f, 1f }) Box(ht, new Vector3(x * h.x * 0.25f, h.y * 0.75f, -h.z * 0.2f), new Vector3(0.04f, h.y * 0.5f, 0.04f), sp.MarkColor, false, false, true);
                if (sp.Antlers)
                    foreach (var x in new[] { -1f, 1f })
                    {
                        var an = new Color(0.5f, 0.4f, 0.3f);
                        Box(ht, new Vector3(x * h.x * 0.35f, h.y * 0.9f, -h.z * 0.1f), new Vector3(0.03f, h.y * 0.9f, 0.03f), an, false, false, true).transform.localRotation = Quaternion.Euler(0, 0, -x * 25f);
                        Box(ht, new Vector3(x * h.x * 0.6f, h.y * 1.25f, -h.z * 0.1f), new Vector3(0.025f, h.y * 0.5f, 0.025f), an, false, false, true).transform.localRotation = Quaternion.Euler(0, 0, -x * 60f);
                        Box(ht, new Vector3(x * h.x * 0.45f, h.y * 1.35f, h.z * 0.05f), new Vector3(0.025f, h.y * 0.4f, 0.025f), an, false, false, true);
                    }
                if (sp.Mane) Box(ht, new Vector3(0, h.y * 0.05f, -h.z * 0.25f), new Vector3(h.x * 1.6f, h.y * 1.5f, h.z * 0.6f), sp.MarkColor, false, false, true);
                if (sp.Beard) Box(ht, new Vector3(0, -h.y * 0.6f, h.z * 0.25f), new Vector3(h.x * 0.25f, h.y * 0.35f, h.z * 0.2f), headC * 0.9f, false, false, true);
                if (sp.Gills) foreach (var x in new[] { -1f, 1f }) Box(ht, new Vector3(x * (h.x / 2f + 0.03f), h.y * 0.3f, -h.z * 0.2f), new Vector3(0.05f, h.y * 1.2f, 0.03f), sp.MarkColor, false, false, true);
                if (sp.Trunk)
                {
                    float tw = h.x * 0.22f;
                    Box(ht, new Vector3(0, -h.y * 0.25f, h.z / 2f + tw * 0.6f), new Vector3(tw, h.y * 0.5f, tw), headC * 0.95f, false, false, true);
                    Box(ht, new Vector3(0, -h.y * 0.75f, h.z / 2f + tw * 0.7f), new Vector3(tw * 0.85f, h.y * 0.55f, tw * 0.85f), headC * 0.92f, false, false, true);
                    Box(ht, new Vector3(0, -h.y * 1.15f, h.z / 2f + tw * 1.1f), new Vector3(tw * 0.7f, h.y * 0.3f, tw * 0.7f), headC * 0.9f, false, false, true).transform.localRotation = Quaternion.Euler(-35f, 0, 0);
                }
                if (sp.Tusks) foreach (var x in new[] { -1f, 1f }) Box(ht, new Vector3(x * h.x * 0.22f, -h.y * 0.55f, h.z / 2f + h.z * 0.2f), new Vector3(0.05f, 0.05f, h.z * 0.6f), new Color(0.95f, 0.93f, 0.85f), false, false, true).transform.localRotation = Quaternion.Euler(-20f, 0, 0);
            }

            // Pattes
            var legC = Or(sp.LegColor, bodyC * 0.9f);
            if (sp.Legs > 0)
            {
                int pairs = Mathf.Max(1, sp.Legs / 2);
                for (int pi = 0; pi < pairs; pi++)
                {
                    float z = pairs == 1 ? 0f : Mathf.Lerp(b.z * 0.32f, -b.z * 0.32f, pi / (float)(pairs - 1));
                    if (sp.Legs == 2 && sp.Hops) z = -b.z * 0.15f;
                    foreach (var x in new[] { -1f, 1f })
                    {
                        var pivot = new GameObject("Patte").transform;
                        pivot.SetParent(transform, false);
                        pivot.localPosition = new Vector3(x * Mathf.Min(b.x * 0.32f, b.x / 2f - sp.LegWidth / 2f), legH, z);
                        if (sp.Legs == 6) pivot.localRotation = Quaternion.Euler(0, 0, x * 50f);
                        Box(pivot, new Vector3(0, -legH / 2f, 0), new Vector3(sp.LegWidth, legH, sp.LegWidth), legC, false);
                        _legs.Add(pivot);
                    }
                }
            }
            if (sp.Claws) foreach (var x in new[] { -1f, 1f }) Box(transform, new Vector3(x * b.x * 0.5f, by, b.z * 0.6f), new Vector3(0.12f, 0.1f, 0.16f), sp.BodyColor * 1.05f, false);

            // Queue
            if (sp.Tail > 0f)
            {
                var pivot = new GameObject("Queue").transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(0, by + b.y * (sp.Legs == 0 ? 0f : 0.3f), -b.z / 2f);
                pivot.localRotation = Quaternion.Euler(sp.TailUp ? -50f : (sp.Legs == 0 || sp.Habitat == Habitat.Amphibious ? 0f : 35f), 0, 0);
                var tw = Mathf.Clamp(b.x * (sp.FluffyTail ? 0.4f : 0.18f), 0.03f, 0.3f);
                var tc = Or(sp.TailColor, bodyC);
                Box(pivot, new Vector3(0, 0, -sp.Tail / 2f), new Vector3(tw, Mathf.Min(tw, b.y * 0.5f), sp.Tail), sp.FluffyTail ? bodyC : tc, false);
                if (sp.FluffyTail) Box(pivot, new Vector3(0, 0, -sp.Tail * 0.9f), new Vector3(tw * 1.05f, tw * 1.05f, sp.Tail * 0.25f), sp.TailColor.a > 0 ? sp.TailColor : Color.white, false);
                if (sp.TailTuft) Box(pivot, new Vector3(0, 0, -sp.Tail), new Vector3(tw * 2f, tw * 2f, tw * 2.2f), sp.Mane ? sp.MarkColor : bodyC * 0.4f, false);
                _tail = pivot;
                _tailBase = pivot.localRotation;
            }

            // Nageoires
            if (sp.DorsalFin) Box(transform, new Vector3(0, by + b.y * 0.6f, -b.z * 0.05f), new Vector3(Mathf.Max(0.02f, b.x * 0.08f), b.y * 0.45f, b.z * 0.18f), bodyC * 0.9f, false).transform.localRotation = Quaternion.Euler(-20f, 0, 0);
            if (sp.TailFin)
            {
                var pivot = new GameObject("Nageoire").transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(0, by, -b.z / 2f);
                if (sp.VerticalTailFin) Box(pivot, new Vector3(0, 0, -b.z * 0.1f), new Vector3(Mathf.Max(0.02f, b.x * 0.1f), b.y * 0.9f, b.z * 0.2f), bodyC * 0.9f, false);
                else Box(pivot, new Vector3(0, 0, -b.z * 0.08f), new Vector3(b.x * 1.6f, Mathf.Max(0.02f, b.y * 0.1f), b.z * 0.15f), bodyC * 0.9f, false);
                _tail = pivot;
            }
            if (sp.SideFins) foreach (var x in new[] { -1f, 1f }) Box(transform, new Vector3(x * b.x * 0.6f, by - b.y * 0.25f, b.z * 0.2f), new Vector3(b.x * 0.5f, Mathf.Max(0.02f, b.y * 0.06f), b.z * 0.12f), bodyC * 0.85f, false).transform.localRotation = Quaternion.Euler(0, x * -20f, x * -20f);

            // Ailes
            if (sp.Wings > 0f)
            {
                var wc = Or(sp.WingColor, bodyC * 0.9f);
                foreach (var x in new[] { -1f, 1f })
                {
                    var pivot = new GameObject("Aile").transform;
                    pivot.SetParent(transform, false);
                    pivot.localPosition = new Vector3(x * b.x / 2f, by + b.y * 0.2f, 0);
                    var w = Box(pivot, new Vector3(x * sp.Wings / 2f, 0, 0), new Vector3(sp.Wings, Mathf.Max(0.015f, b.y * 0.08f), b.z * 0.7f), wc, false);
                    if (sp.Translucent) w.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(wc.r, wc.g, wc.b, 0.45f));
                    _wings.Add(pivot);
                }
            }

            // Tentacules
            for (int i = 0; i < sp.Tentacles; i++)
            {
                float ang = i / (float)sp.Tentacles * Mathf.PI * 2f;
                var pivot = new GameObject("Tentacule").transform;
                pivot.SetParent(transform, false);
                if (sp.Name == "Méduse") pivot.localPosition = new Vector3(Mathf.Cos(ang) * b.x * 0.3f, by - b.y / 2f, Mathf.Sin(ang) * b.z * 0.3f);
                else pivot.localPosition = new Vector3(Mathf.Cos(ang) * b.x * 0.3f, by + Mathf.Sin(ang) * b.y * 0.3f, -b.z / 2f);
                bool down = sp.Name == "Méduse";
                var t = Box(pivot, down ? new Vector3(0, -sp.TentacleLength / 2f, 0) : new Vector3(0, 0, -sp.TentacleLength / 2f),
                            down ? new Vector3(0.03f, sp.TentacleLength, 0.03f) : new Vector3(0.05f, 0.05f, sp.TentacleLength), bodyC * 0.9f, false);
                if (sp.Translucent) t.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(bodyC.r, bodyC.g, bodyC.b, 0.5f));
                _tentacles.Add(pivot);
            }

            // Pieds : boîte de contact sous le corps (les pattes visuelles n'ont pas de collision)
            if (legH > 0.02f)
            {
                var feet = gameObject.AddComponent<BoxCollider>();
                feet.center = new Vector3(0, legH / 2f + 0.01f, 0);
                feet.size = new Vector3(b.x * 0.8f, legH, b.z * 0.7f);
                feet.sharedMaterial = FeetMaterial;
            }
        }

        static PhysicsMaterial _feetMat;
        static PhysicsMaterial FeetMaterial => _feetMat != null ? _feetMat : (_feetMat = new PhysicsMaterial("Pattes") { dynamicFriction = 0.5f, staticFriction = 0.5f });

        static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Color c, bool collider, bool unlit = false, bool onHead = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!collider) DestroyImmediate(g.GetComponent<Collider>());
            g.layer = Layers.Props;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            // Les détails posés sur la tête sont exprimés en mètres, malgré l'échelle de la tête
            if (onHead)
            {
                var ps = parent.localScale;
                g.transform.localPosition = new Vector3(pos.x / ps.x, pos.y / ps.y, pos.z / ps.z);
                size = new Vector3(size.x / ps.x, size.y / ps.y, size.z / ps.z);
            }
            g.transform.localScale = size;
            c.a = 1f;
            g.GetComponent<Renderer>().sharedMaterial = unlit ? Mats.Unlit(c) : Mats.Lit(c, 0.15f);
            return g;
        }

        float _spawnTime;
        void Awake() { All.Add(this); _spawnTime = Time.time; }
        void OnDestroy() => All.Remove(this);

        bool Held()
        {
            var rig = VRRig.Instance;
            return rig != null && (rig.LeftHand.Held == _rb || rig.RightHand.Held == _rb);
        }

        // ── Nourrir à la main ──
        float _friendUntil, _nextEat;

        /// <summary>Position de la gueule (pour lui tendre à manger).</summary>
        public Vector3 MouthPosition => _head != null ? _head.position + transform.forward * Mathf.Max(0.05f, Sp.Head.z * 0.5f)
                                                      : transform.position + transform.forward * (Sp.Body.z * 0.5f) + Vector3.up * _height * 0.6f;

        static readonly string[] Carnivores = { "Lion", "Tigre", "Loup", "Ours polaire", "Requin", "Crocodile", "Orque", "Aigle", "Renard", "Chat", "Pingouin", "Dauphin" };
        static readonly string[] Omnivores = { "Cochon", "Ours brun", "Singe", "Chien", "Poule", "Corbeau", "Raton laveur", "Tortue", "Crabe" };

        /// <summary>Mange-t-il ça ? Herbivores : fruits, légumes, pain ; carnivores : viande ; omnivores : tout.</summary>
        public bool WillEat(Items.Food f)
        {
            if (_dead || Time.time < _nextEat || Sp.Name == "Méduse" || Sp.Name == "Abeille") return false;
            bool carn = System.Array.IndexOf(Carnivores, Sp.Name) >= 0, omni = System.Array.IndexOf(Omnivores, Sp.Name) >= 0;
            if (omni) return true;
            return carn ? f.Kind == Items.FoodKind.Meat : f.Kind != Items.FoodKind.Meat;
        }

        /// <summary>L'animal mange dans la main : il se soigne, se calme et suit le joueur un moment.</summary>
        public bool Eat(Items.Food f)
        {
            if (!WillEat(f)) return false;
            _nextEat = Time.time + 1.1f;
            _health = Mathf.Min(Sp.Health * 1.5f, _health + f.Nutrition);
            _angryUntil = 0f; _fleeUntil = 0f;
            _friendUntil = Time.time + 150f;
            FaceTowards((VRRig.Instance.Head.position - transform.position).normalized, 8f);
            FX.Poof(MouthPosition + Vector3.up * 0.25f, new Color(1f, 0.4f, 0.6f), 8);
            Sfx.Play("ui/heart", MouthPosition, 0.5f, 1f);
            return true;
        }

        bool Aggressive => Settings.EnemiesAttack && !Powers.Invisible && Time.time > _friendUntil && (Sp.Temper == Temper.Hostile || Time.time < _angryUntil);

        // ───────────────────────── Comportement ─────────────────────────
        void FixedUpdate()
        {
            if (_dead || _rb == null) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            float dt = Time.fixedDeltaTime;
            float dist = Vector3.Distance(transform.position, rig.Head.position);
            if (Held()) { Unfreeze(0.6f); _phase += dt * 14f; Animate(1f); return; } // il gigote
            // Couché sur le flanc trop longtemps (chute, coup, apparition sur une pente) : il se remet sur ses pattes
            if (Sp.Habitat != Habitat.Water && Sp.Habitat != Habitat.Air)
            {
                float tilt = Vector3.Angle(transform.up, Vector3.up);
                if (tilt > 35f && Time.time > _freeUntil) { _tippedFor += dt; if (_tippedFor > 1.2f) StandUp(); }
                else _tippedFor = 0f;
            }
            if (dist > 70f) { if (!_rb.IsSleeping() && _rb.linearVelocity.sqrMagnitude < 0.01f) _rb.Sleep(); return; }

            var w = VoxelWorld.Instance;
            bool inWater = w != null && w.IsWater(transform.position + Vector3.up * (_bodyBottom + Sp.Body.y * 0.5f));
            switch (Sp.Habitat)
            {
                case Habitat.Water: Swim(rig, inWater, dt); break;
                case Habitat.Air: Fly(rig, dt); break;
                default: Walk(rig, inWater, dist, dt); break;
            }
            var hv = _rb.linearVelocity; if (Sp.Habitat != Habitat.Air && Sp.Habitat != Habitat.Water) hv.y = 0f;
            _amount = Mathf.Lerp(_amount, Mathf.Clamp01(hv.magnitude / Mathf.Max(0.5f, Sp.Speed)), dt * 8f);
            if (dist < 24f || (++_animTick & 3) == 0) Animate(_amount);      // de loin, les pattes bougent quatre fois moins souvent

            if (Time.time > _nextSound && dist < 14f)
            {
                _nextSound = Time.time + Random.Range(7f, 18f);
                Sfx.Play(Call(out float cp), transform.position + Vector3.up * _height * 0.7f, Sp.Habitat == Habitat.Water ? 0.35f : 0.6f, cp);
            }
        }

        /// <summary>Cri de l'espèce (meuglement, bêlement, aboiement, rugissement…) et sa hauteur.</summary>
        string Call(out float pitch)
        {
            pitch = 1f;
            if (Sp.PetKind == "Chien") { pitch = Mathf.Lerp(1.5f, 0.8f, Mathf.Clamp01((Sp.Body.x - 0.14f) / 0.2f)); return "animals/bark"; }
            switch (Sp.PetKind == "Chat" ? "Chat" : Sp.Name)
            {
                case "Vache": return "animals/moo";
                case "Cochon": return "animals/oink";
                case "Mouton": return "animals/baa";
                case "Chèvre": pitch = 1.2f; return "animals/baa";
                case "Lama": pitch = 1.5f; return "animals/moo";
                case "Poule": return "animals/cluck";
                case "Cheval": return "animals/neigh";
                case "Âne": pitch = 0.8f; return "animals/neigh";
                case "Zèbre": pitch = 1.15f; return "animals/neigh";
                case "Lapin": return "animals/squeak";
                case "Chien": return "animals/bark";
                case "Renard": pitch = 1.35f; return "animals/bark";
                case "Cerf": pitch = 1.25f; return "animals/bark_big";
                case "Chat": return "animals/meow";
                case "Loup": return Aggressive ? "animals/growl" : "animals/howl";
                case "Ours brun": return Aggressive ? "animals/growl" : "animals/roar_big";
                case "Ours polaire": pitch = 0.9f; return "animals/roar_big";
                case "Panda": pitch = 1.25f; return "animals/growl";
                case "Singe": pitch = 1.3f; return "animals/parrot";
                case "Lion": return "animals/roar";
                case "Tigre": pitch = 0.9f; return "animals/roar";
                case "Girafe": pitch = 1.4f; return "animals/moo";
                case "Éléphant": return "animals/trumpet";
                case "Hippopotame": pitch = 0.7f; return "animals/roar_big";
                case "Rhinocéros": pitch = 0.8f; return "animals/growl";
                case "Chameau": pitch = 0.85f; return "animals/moo";
                case "Kangourou": pitch = 1.3f; return "animals/growl";
                case "Autruche": pitch = 0.85f; return "animals/growl";
                case "Pingouin": pitch = 1.2f; return "animals/quack";
                case "Tortue": pitch = 0.8f; return "animals/hiss";
                case "Crocodile": pitch = 0.6f; return Aggressive ? "animals/growl" : "animals/hiss";
                case "Grenouille": return "animals/frog";
                case "Crabe": pitch = 1.6f; return "creatures/skeleton";
                case "Perroquet": return "animals/parrot";
                case "Aigle": pitch = 1.4f; return "animals/parrot";
                case "Chauve-souris": pitch = 1.6f; return "animals/squeak";
                case "Abeille": return "animals/buzz_loop";
                case "Dauphin": pitch = 1.3f; return "animals/squeak";
                case "Orque": pitch = 1.6f; return "animals/whale";
                case "Baleine": return "animals/whale";
                case "Requin": pitch = 0.7f; return "animals/blub";
            }
            if (Sp.Habitat == Habitat.Water) return "animals/blub";
            if (Sp.Habitat == Habitat.Air) { pitch = 1.2f; return "ambience/bird"; }
            pitch = Pitch();
            return Sp.Temper == Temper.Hostile ? "animals/growl" : "animals/squeak";
        }

        float Pitch() => Mathf.Clamp(1.6f / Mathf.Sqrt(Mathf.Max(0.05f, Sp.Body.magnitude)), 0.35f, 3f);

        void FaceTowards(Vector3 dir, float strength)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            var fwd = transform.forward; fwd.y = 0f;
            float yaw = Vector3.SignedAngle(fwd, dir, Vector3.up) * Mathf.Deg2Rad;
            _rb.AddTorque(new Vector3(0, yaw * strength - _rb.angularVelocity.y * 2f, 0), ForceMode.Acceleration);
        }

        void Walk(VRRig rig, bool inWater, float dist, float dt)
        {
            KeepUpright(dt);
            bool grounded = Physics.Raycast(transform.position + Vector3.up * 0.25f, Vector3.down, 0.45f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            var toPlayer = rig.Head.position - transform.position; toPlayer.y = 0f;
            float speed = Sp.Speed * (1f - 0.55f * _limp);
            _limp = Mathf.MoveTowards(_limp, 0f, dt * 0.02f);
            bool fleeing = Time.time < _fleeUntil && !Aggressive;
            // Nage des animaux terrestres : le dos reste à fleur d'eau, les pattes pédalent
            if (inWater && VoxelWorld.Instance != null)
            {
                var wv = VoxelWorld.Instance;
                bool backIn = wv.IsWater(transform.position + Vector3.up * (_height * 0.8f));
                bool midIn = wv.IsWater(transform.position + Vector3.up * (_height * 0.45f));
                if (midIn)
                {
                    _rb.AddForce(Vector3.up * (backIn ? 14f : 10.4f), ForceMode.Acceleration);
                    var vv = _rb.linearVelocity; _rb.AddForce(new Vector3(0f, -vv.y * 2.5f, 0f), ForceMode.Acceleration);
                    _phase += dt * 11f; _amount = 1f;
                    if (Random.value < dt * 0.6f) FX.Splash(transform.position + Vector3.up * _height * 0.7f + transform.forward * Sp.Body.z * 0.5f);
                }
            }

            if (Aggressive && dist < 16f)
            {
                _dir = toPlayer.normalized; speed *= 1.4f;
                float reach = Sp.Body.z * 0.55f + Sp.Head.z + 0.7f;
                if (toPlayer.magnitude < reach && Mathf.Abs(rig.Head.position.y - transform.position.y) < _height + 1.6f) Bite(rig);
            }
            else if ((Sp.Temper == Temper.Companion || Time.time < _friendUntil) && dist > 3.5f && dist < 40f) { _dir = toPlayer.normalized; speed *= dist > 8f ? 1.6f : 1f; } // nourri : il suit le joueur
            else if (fleeing) { _dir = (Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.3f + GetInstanceID()) * 30f, 0f) * -toPlayer).normalized; speed *= 2.4f; }   // fuite en zigzag
            else if (Time.time > _nextDecision)
            {
                _nextDecision = Time.time + Random.Range(2f, 7f);
                _dir = Random.value < 0.4f ? Vector3.zero : Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
                if (Sp.Temper == Temper.Companion && dist < 3.5f) _dir = Vector3.zero;
            }
            // Éviter l'eau profonde pour les animaux terrestres, et les murs
            var w = VoxelWorld.Instance;
            if (_dir.sqrMagnitude > 0.01f && w != null && !fleeing && !Aggressive)
            {
                var ahead = transform.position + _dir * (Sp.Body.z * 0.5f + 0.6f);
                if (Sp.Habitat == Habitat.Land && w.IsWater(ahead + Vector3.up * 0.3f)) _dir = -_dir;
                var ab = VoxelWorld.ToBlock(ahead + Vector3.up * 0.5f);
                if (w.IsSolid(ab) && w.IsSolid(ab + Vector3Int.up) && Sp.LegHeight < 1f) _dir = -_dir;
            }
            // Jamais de saut dans le vide : au bord d'un trou de plus de 3 blocs, il fait demi-tour
            if (_dir.sqrMagnitude > 0.01f && w != null && Sp.Habitat != Habitat.Air && !inWater)
            {
                var edge = transform.position + _dir.normalized * (Sp.Body.z * 0.5f + 0.7f);
                int ex = Mathf.FloorToInt(edge.x), ez = Mathf.FloorToInt(edge.z), ey = Mathf.FloorToInt(transform.position.y + 0.2f);
                bool floor = false;
                for (int k = 0; k <= 3 && !floor; k++) floor = w.IsSolid(new Vector3Int(ex, ey - k, ez)) || w.IsWater(new Vector3(edge.x, ey - k + 0.5f, edge.z));
                if (!floor) { _dir = Aggressive ? Vector3.zero : -_dir; _nextDecision = Time.time + Random.Range(1f, 3f); }
            }
            if (_dir.sqrMagnitude > 0.01f) FaceTowards(_dir, 5f);

            if (grounded || inWater)
            {
                var v = _rb.linearVelocity; v.y = 0f;
                var want = (_dir.sqrMagnitude > 0.01f ? transform.forward : Vector3.zero) * speed * (inWater ? 0.6f : 1f);
                want.y = 0f;
                _rb.AddForce((want - v) * 4f, ForceMode.Acceleration);
                if (w != null && _dir.sqrMagnitude > 0.01f && grounded)
                {
                    var front = VoxelWorld.ToBlock(transform.position + transform.forward * (Sp.Body.z * 0.5f + 0.3f) + Vector3.up * 0.3f);
                    bool step = w.IsSolid(front) && !w.IsSolid(front + Vector3Int.up);
                    if ((step || (Sp.Hops && Random.value < 0.04f)) && _rb.linearVelocity.y < 0.5f) _rb.AddForce(Vector3.up * 5.8f, ForceMode.VelocityChange);
                }
                _phase += v.magnitude * dt * 9f / Mathf.Max(0.3f, Sp.LegHeight * 2f);
            }
            if (_head != null && Sp.Neck <= 0f)
            {
                float graze = _dir.sqrMagnitude < 0.01f && Sp.Temper != Temper.Hostile ? Mathf.Clamp01(Mathf.Sin(Time.time * 0.7f + GetInstanceID()) * 2f) : 0f;
                _grazeS = Mathf.Lerp(_grazeS, graze, dt * 3f);
                // La tête dodeline au rythme des pas, et broute à l'arrêt
                float nod = Mathf.Sin(_phase * 2f) * 6f * _amount;
                _head.localRotation = Quaternion.Euler(_grazeS * 35f + nod, Mathf.Sin(Time.time * 0.4f + GetInstanceID()) * 8f * (1f - _amount), 0);
            }
        }

        // ── Équilibre : un animal vivant reste parfaitement droit (rotation X/Z bloquée) ;
        //    s'il est projeté ou frappé fort, il bascule librement puis se remet sur ses pattes en douceur.
        float _freeUntil, _grazeS;
        bool _frozen;

        void Unfreeze(float seconds)
        {
            _freeUntil = Mathf.Max(_freeUntil, Time.time + seconds);
            if (_frozen) { _frozen = false; _rb.constraints = RigidbodyConstraints.None; }
        }

        float _tippedFor;

        /// <summary>Remet l'animal droit d'un coup (léger saut pour ne pas rester coincé dans le sol).</summary>
        void StandUp()
        {
            _tippedFor = 0f;
            var f = transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) f = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
            _rb.angularVelocity = Vector3.zero;
            _rb.position += Vector3.up * 0.15f;
            _rb.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _frozen = true;
        }

        void KeepUpright(float dt)
        {
            if (_frozen) return;
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            if (Time.time < _freeUntil) return;
            if (tilt < 6f)
            {
                var f = transform.forward; f.y = 0f;
                if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
                _rb.MoveRotation(Quaternion.LookRotation(f.normalized, Vector3.up));
                var w = _rb.angularVelocity; _rb.angularVelocity = new Vector3(0f, w.y, 0f);
                _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                _frozen = true;
                return;
            }
            // Se redresser : rotation pilotée (sans ressort qui oscille), plus vite s'il est très penché
            var fw = transform.forward; fw.y = 0f;
            if (fw.sqrMagnitude < 0.01f) fw = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (fw.sqrMagnitude < 0.0001f) fw = Vector3.forward;
            var upright = Quaternion.LookRotation(fw.normalized, Vector3.up);
            _rb.MoveRotation(Quaternion.RotateTowards(_rb.rotation, upright, (120f + tilt * 2f) * dt));
            _rb.angularVelocity *= 0.8f;
        }

        void Swim(VRRig rig, bool inWater, float dt)
        {
            var w = VoxelWorld.Instance;
            if (!inWater)
            {
                // Hors de l'eau : il retombe et frétille
                _rb.useGravity = true;
                if (Random.value < 0.03f) _rb.AddForce(Vector3.up * 2.5f + Random.insideUnitSphere, ForceMode.VelocityChange);
                return;
            }
            _rb.useGravity = false;
            float speed = Sp.Speed;
            Vector3 goal = _target;
            bool hunt = Aggressive && rig.InWater && Vector3.Distance(rig.Head.position, transform.position) < 20f;
            if (hunt)
            {
                goal = rig.Head.position; speed *= 1.3f;
                if (Vector3.Distance(rig.Head.position, transform.position + transform.forward * Sp.Body.z * 0.5f) < 1.3f + Sp.Body.x) Bite(rig);
            }
            else if (Time.time > _nextDecision || (transform.position - _target).sqrMagnitude < 1f || _target == Vector3.zero)
            {
                _nextDecision = Time.time + Random.Range(4f, 10f);
                for (int i = 0; i < 10; i++)
                {
                    var p = transform.position + new Vector3(Random.Range(-10f, 10f), Random.Range(-2f, 1.5f), Random.Range(-10f, 10f));
                    p.y = Mathf.Min(p.y, VoxelWorld.SeaLevel + 0.2f - Sp.Body.y * 0.5f);
                    if (w.IsWater(p) && w.IsWater(p + Vector3.down * Sp.Body.y * 0.5f)) { _target = p; break; }
                }
                goal = _target;
            }
            var dir = goal - transform.position;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.Normalize();
            // Ne pas sortir de l'eau par le haut
            if (!w.IsWater(transform.position + dir * (Sp.Body.z * 0.5f + 0.4f))) dir = Vector3.Lerp(dir, -dir, 0.8f).normalized;
            _rb.AddForce((dir * speed - _rb.linearVelocity) * 2.5f, ForceMode.Acceleration);
            var v = _rb.linearVelocity;
            if (v.sqrMagnitude > 0.02f) _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, Quaternion.LookRotation(Vector3.Lerp(v, new Vector3(v.x, 0, v.z), 0.6f)), dt * 3f));
            _rb.angularVelocity *= 0.9f;
            _phase += dt * (3f + v.magnitude * 3f);
        }

        void Fly(VRRig rig, float dt)
        {
            var w = VoxelWorld.Instance;
            _rb.useGravity = false;
            float speed = Sp.Speed;
            bool attack = Aggressive && Vector3.Distance(rig.Head.position, transform.position) < 12f;
            if (attack)
            {
                _target = rig.Head.position;
                if (Vector3.Distance(rig.Head.position, transform.position) < 0.6f) Bite(rig);
            }
            else if (Time.time > _nextDecision || (transform.position - _target).sqrMagnitude < 1.5f || _target == Vector3.zero)
            {
                _nextDecision = Time.time + Random.Range(3f, 8f);
                var c = Sp.Name == "Abeille" || Sp.Name == "Perroquet" ? transform.position : rig.Head.position;
                var p = c + new Vector3(Random.Range(-14f, 14f), 0, Random.Range(-14f, 14f));
                int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 0, VoxelWorld.SizeX - 1), z = Mathf.Clamp(Mathf.FloorToInt(p.z), 0, VoxelWorld.SizeZ - 1);
                float ground = w != null ? w.SurfaceY(x, z) : 20f;
                float alt = Sp.Name == "Aigle" ? Random.Range(12f, 22f) : Random.Range(1.5f, 7f);
                _target = new Vector3(p.x, ground + alt, p.z);
            }
            var dir = (_target - transform.position);
            if (dir.sqrMagnitude > 0.01f) dir.Normalize();
            if (w != null && w.IsSolid(VoxelWorld.ToBlock(transform.position + dir * 1.2f))) { dir = Vector3.up; _nextDecision = 0f; }
            _rb.AddForce((dir * speed - _rb.linearVelocity) * 3f, ForceMode.Acceleration);
            var v = _rb.linearVelocity;
            var look = new Vector3(v.x, v.y * 0.3f, v.z);
            if (look.sqrMagnitude > 0.05f) _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, Quaternion.LookRotation(look), dt * 4f));
            _rb.angularVelocity *= 0.85f;
            _phase += dt * (Sp.Name == "Abeille" ? 60f : Sp.Name == "Aigle" ? 4f : 14f);
        }

        void Bite(VRRig rig)
        {
            if (Time.time < _nextBite) return;
            _nextBite = Time.time + 1.3f;
            rig.Damage(Sp.Damage * Settings.EnemyDamageMult);
            var push = rig.Head.position - transform.position; push.y = 0f;
            rig.Knockback(push.normalized * Mathf.Clamp(_rb.mass / 60f, 1.5f, 6f) + Vector3.up * 2f);
            Sfx.Play(Sfx.Hit, rig.Head.position, 1f, Pitch() * 0.8f);
            if (Sp.Habitat == Habitat.Land) _rb.AddForce(transform.forward * 3f + Vector3.up * 2f, ForceMode.VelocityChange);
        }

        void Animate(float amount)
        {
            float s = Mathf.Sin(_phase) * 35f * amount;
            for (int i = 0; i < _legs.Count; i++)
            {
                var baseRot = Sp.Legs == 6 ? Quaternion.Euler(0, 0, (i % 2 == 0 ? -1 : 1) * 50f) : Quaternion.identity;
                float a = ((i / 2 + i) % 2 == 0) ? s : -s;
                if (_limp > 0.05f && i == 1) a = a * (1f - _limp * 0.8f) - 25f * _limp;   // patte blessée repliée
                _legs[i].localRotation = baseRot * Quaternion.Euler(a, 0, 0);
            }
            // Sursaut : la tête recule d'un coup
            if (_flinchT >= 0f && _head != null && Sp.Neck <= 0f)
            {
                _flinchT += Time.fixedDeltaTime;
                float k = Mathf.Sin(Mathf.Clamp01(_flinchT / 0.35f) * Mathf.PI);
                _head.localRotation *= Quaternion.Euler(-30f * k, Mathf.Sin(_flinchT * 40f) * 8f * k, 0f);
                if (_flinchT > 0.35f) _flinchT = -1f;
            }
            float flap = Sp.Habitat == Habitat.Air ? Mathf.Sin(_phase) * 55f : Mathf.Sin(_phase * 0.5f) * 10f;
            for (int i = 0; i < _wings.Count; i++) _wings[i].localRotation = Quaternion.Euler(0, 0, (i == 0 ? 1 : -1) * flap);
            if (_tail != null && (Sp.Habitat == Habitat.Water || Sp.TailFin)) _tail.localRotation = Quaternion.Euler(Sp.VerticalTailFin ? 0 : Mathf.Sin(_phase) * 20f, Sp.VerticalTailFin ? Mathf.Sin(_phase) * 25f : 0, 0);
            else if (_tail != null) _tail.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * (Sp.Temper == Temper.Companion ? 9f : 2.2f) + GetInstanceID()) * (Sp.Temper == Temper.Companion ? 25f : 10f), 0) * _tailBase;
            for (int i = 0; i < _tentacles.Count; i++) _tentacles[i].localRotation = Quaternion.Euler(Mathf.Sin(_phase + i) * 20f, Mathf.Cos(_phase * 0.8f + i) * 15f, 0);
        }

        // ───────────────────────── Dégâts ─────────────────────────
        void OnCollisionEnter(Collision c)
        {
            if (_dead) return;
            float speed = c.relativeVelocity.magnitude;
            // Simple poussée (main, objet tenu) : il se dégage, sursaute, et réagit selon son caractère
            int ol = c.collider.gameObject.layer;
            if (speed < 3.5f && speed > 0.8f && (ol == Layers.Hands || ol == Layers.Held) && Time.time > _nextNuzzle)
            {
                _nextNuzzle = Time.time + 1.2f;
                Unfreeze(0.3f);
                var away = transform.position - c.GetContact(0).point; away.y = 0f;
                _rb.AddForce(away.normalized * Mathf.Min(speed, 3f) * 0.6f, ForceMode.VelocityChange);
                _flinchT = 0f;
                if (Sp.Temper == Temper.Hostile) _angryUntil = Time.time + 20f;
                else if (Sp.Temper != Temper.Companion && Random.value < 0.5f) _fleeUntil = Time.time + 2.5f;
                if (Random.value < 0.5f) Sfx.Play(Call(out float np), transform.position + Vector3.up * _height * 0.7f, 0.5f, np * 1.05f);
                return;
            }
            if (speed < 3.5f || Time.time - _lastHit < 0.25f) return;
            var dealer = c.collider.GetComponentInParent<Items.ImpactDealer>();
            if (dealer == null && Time.time - _spawnTime < 3f) return; // pas de dégâts de chute à l'apparition
            if (dealer != null && Settings.Dismember && dealer.Sharp.Contains(c.collider) && speed > 3.5f && (speed - 1f) * dealer.DamagePerSpeed * Settings.WeaponDamage > 15f) return; // la lame découpe (ImpactDealer)
            if (dealer == null && c.collider.GetComponent<Chunk>() != null && speed < 11f) return; // pas ou petite chute : sans dégâts
            _lastHit = Time.time;
            if (speed > 6f) Unfreeze(Mathf.Clamp(speed * 0.08f, 0.5f, 1.5f));
            float dmg = dealer != null ? (speed - 1f) * dealer.DamagePerSpeed * Settings.WeaponDamage : (speed - (c.collider.GetComponent<Chunk>() != null ? 10f : 6f)) * 4f;
            if (dealer != null && c.rigidbody != null && _rb != null)
            {
                // Coup porté : l'animal est repoussé et peut basculer
                var pv = c.rigidbody.GetPointVelocity(c.GetContact(0).point);
                var push = Vector3.ClampMagnitude(pv * c.rigidbody.mass * 0.6f, 40f) + Vector3.up * Mathf.Min(dmg * 0.05f, 3f) * _rb.mass * 0.1f;
                _rb.AddForceAtPosition(push, c.GetContact(0).point, ForceMode.Impulse);
                if (dmg > 12f) Unfreeze(0.6f);
            }
            Hurt(dmg, c.GetContact(0).point);
        }

        public void Hurt(float dmg, Vector3 point)
        {
            if (_dead || dmg <= 0f) return;
            _health -= dmg;
            if (Immortal) _health = Mathf.Max(_health, Sp.Health);
            _flinchT = 0f;
            if (_rb != null) _rb.AddForce((transform.position - point).normalized * Mathf.Clamp(dmg * 0.06f, 0.3f, 3f) + Vector3.up * 0.5f, ForceMode.VelocityChange);
            if (point.y < transform.position.y + _bodyBottom + 0.05f && dmg > 6f) _limp = Mathf.Clamp01(_limp + dmg / 40f);   // touché aux pattes : il boite
            // Le troupeau panique avec lui
            if (Sp.Temper != Temper.Hostile)
                foreach (var o in All)
                    if (o != null && o != this && !o._dead && o.Sp == Sp && (o.transform.position - transform.position).sqrMagnitude < 196f && o.Sp.Temper != Temper.Hostile)
                        o._fleeUntil = Mathf.Max(o._fleeUntil, Time.time + Random.Range(4f, 8f));
            if (dmg > 15f && _rb != null) Unfreeze(0.8f);
            if (Sp.Temper == Temper.Neutral || Sp.Temper == Temper.Hostile) _angryUntil = Time.time + 25f;
            else _fleeUntil = Time.time + 7f;
            bool gore = Settings.Gore && Sp.Name != "Méduse";
            if (gore)
            {
                // Plaie, sang qui gicle (mode ultra gore)
                var c = transform.position + Vector3.up * _height * 0.55f;
                var nrm = point - c; nrm = nrm.sqrMagnitude > 1e-4f ? nrm.normalized : Vector3.up;
                Gore.Wound(transform, point, nrm, Random.onUnitSphere, Mathf.Clamp(0.05f + dmg * 0.004f, 0.06f, 0.22f), dmg > 20f);
                Gore.Spray(point, nrm, Mathf.Clamp01(dmg / 35f), 2.2f);
                if (dmg > 10f) Gore.Stump(transform, point, nrm, Mathf.Clamp(dmg / 50f, 0.15f, 0.7f), 0f, 7f);
                if (dmg > 25f) Sfx.Play("combat/gore_squelch", point, 0.7f, Random.Range(0.9f, 1.1f));
            }
            else FX.Poof(point, Sp.BodyColor, 6);
            Sfx.Play(Call(out float hp), transform.position + Vector3.up * _height * 0.7f, 0.85f, hp * 1.12f);
            if (_health <= 0f && gore && _rb != null)
            {
                // Mode gore : l'animal ne disparaît pas, son corps reste au sol et saigne
                _dead = true;
                if (Sp.Temper == Temper.Hostile) Stats.Kills++;
                MakeCorpse();
                Gore.Stump(transform, point, Vector3.up, 0.9f, 0f, 12f);
                return;
            }
            if (_health <= 0f)
            {
                _dead = true;
                if (Sp.Temper == Temper.Hostile) Stats.Kills++;
                StartCoroutine(DeathAnim(point));
            }
        }

        /// <summary>Mort sans gore : il s'effondre sur le flanc, les pattes s'agitent puis se figent, et le corps disparaît.</summary>
        IEnumerator DeathAnim(Vector3 point)
        {
            if (_rb != null)
            {
                _rb.constraints = RigidbodyConstraints.None; _frozen = false;
                _rb.useGravity = true;
                var side = Vector3.Cross(Vector3.up, transform.position - point); if (side.sqrMagnitude < 0.01f) side = transform.forward;
                _rb.AddTorque(side.normalized * 4f * _rb.mass, ForceMode.Impulse);
            }
            Sfx.Play(Call(out float dp), transform.position + Vector3.up * _height * 0.6f, 0.9f, dp * 0.8f);
            for (float t = 0f; t < 2.6f; t += Time.deltaTime)
            {
                float k = 1f - t / 2.6f;
                for (int i = 0; i < _legs.Count; i++)
                    _legs[i].localRotation = Quaternion.Euler(Mathf.Sin(t * (14f + i * 3f)) * 30f * k * k, 0f, 0f);
                yield return null;
            }
            yield return new WaitForSeconds(3f);
            FX.Poof(transform.position + Vector3.up * _height * 0.4f, Sp.BodyColor, Mathf.Clamp((int)(Sp.Body.magnitude * 15f), 10, 50));
            Destroy(gameObject);
        }

        /// <summary>
        /// Coupé par une lame : l'animal meurt et son corps est réellement tranché dans le sens du coup
        /// (les morceaux restent au sol et peuvent être recoupés).
        /// </summary>
        public void SliceBy(Plane world, Vector3 point, Vector3 push)
        {
            if (_rb == null) return;
            if (Immortal) { Hurt(10f, point); _rb.AddForce(push, ForceMode.VelocityChange); return; }
            if (!_dead)
            {
                _dead = true;
                if (Sp.Temper == Temper.Hostile) Stats.Kills++;
                Sfx.Play(Call(out float hp), transform.position + Vector3.up * _height * 0.7f, 0.9f, hp * 1.15f);
            }
            var sl = MakeCorpse();
            bool first = !_organsOut;
            var other = sl.Cut(world, point, push);
            // Mode gore : le premier coup qui ouvre le corps laisse s'échapper les organes
            if (other != null && first && Settings.Gore && sl.Bleeds && Sp.Habitat != Habitat.Water && Sp.Body.magnitude > 0.25f)
            {
                _organsOut = true;
                float sc = Mathf.Clamp(Sp.Body.magnitude / 0.75f, 0.3f, 2.2f);
                var cc = world.ClosestPointOnPlane(transform.position + Vector3.up * _height * 0.5f);
                Gore.SpillOrgans(cc, push.sqrMagnitude > 0.01f ? push : Vector3.up, _rb.linearVelocity, sc, Random.value < 0.5f, null, null);
            }
        }

        bool _organsOut;
        Sliceable _corpse;

        /// <summary>Le corps devient un objet physique (on peut le prendre, le découper, le manger).</summary>
        Sliceable MakeCorpse()
        {
            if (_corpse != null) return _corpse;
            _rb.constraints = RigidbodyConstraints.None;
            _rb.useGravity = true;
            // Les boîtes de collision d'origine sont remplacées par la forme exacte de chaque morceau
            foreach (var c in GetComponentsInChildren<Collider>()) Destroy(c);
            var all = new System.Collections.Generic.List<MeshFilter>(GetComponentsInChildren<MeshFilter>());
            MeshSlicer.AddColliders(all, Layers.Debris);
            gameObject.layer = Layers.Debris;
            var sl = gameObject.AddComponent<Sliceable>();
            bool fish = Sp.Habitat == Habitat.Water && Sp.Name != "Dauphin" && Sp.Name != "Orque" && Sp.Name != "Baleine";
            sl.Inside = fish ? new Color(0.95f, 0.55f, 0.45f) : MeshSlicer.Flesh;
            sl.Bleeds = Sp.Name != "Méduse";
            if (sl.Bleeds && Settings.Gore)
            {
                sl.CapMat = fish ? Gore.Cap(Gore.Section.Limb, new Color(1f, 0.8f, 0.75f)) : Gore.Cap(Gore.Section.Animal, Color.white);
                sl.BleedStrength = Mathf.Clamp(Sp.Body.magnitude * 1.2f, 0.3f, 1.4f);
            }
            if (GetComponent<Items.Grabbable>() == null) gameObject.AddComponent<Items.Grabbable>().DisplayName = Sp.Name;
            gameObject.AddComponent<AutoDestroy>().Init(120f);
            if (Sp.Name != "Méduse")
            {
                var meat = gameObject.AddComponent<Items.Food>();
                meat.Kind = Items.FoodKind.Meat; meat.Nutrition = Mathf.Clamp(Sp.Body.magnitude * 30f, 8f, 60f); meat.Bites = 4; meat.Crunchy = false; meat.Inside = sl.Inside; meat.Label = "viande";
            }
            enabled = false;
            _corpse = sl;
            return sl;
        }
    }
}