using System.Collections;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>Caractéristiques d'une arme à feu.</summary>
    public sealed class GunSpec
    {
        public string Shot = "guns/pistol_shot", Reload = "guns/reload";
        public float Damage = 22f, Interval = 0.18f, Spread = 0.6f, Range = 120f, Push = 6f, Recoil = 1.2f, Kick = 6f;
        public int Pellets = 1, Mag = 12;
        public float ReloadTime = 1.4f, BlockDamage = 0.25f;
        public bool Auto;
        public Vector3 Muzzle = new Vector3(0, 0.03f, 0.2f);
        public bool Shells = true;
    }

    /// <summary>Arme à feu tenue en main : gâchette = tir (balles instantanées), recul physique,
    /// douilles éjectées, rechargement automatique quand le chargeur est vide (ou clic du joystick).</summary>
    public sealed class Gun : MonoBehaviour, IUsable
    {
        public GunSpec Spec = new GunSpec();
        int _ammo = -1;
        float _next;
        bool _reloading, _wasDown;
        static Mesh _cube;
        Rigidbody _rb;
        LineRenderer _tracer;
        Light _flash;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
        }

        void Start()
        {
            if (_ammo < 0) _ammo = Spec.Mag;
            var t = new GameObject("Traçante");
            t.transform.SetParent(transform, false);
            _tracer = t.AddComponent<LineRenderer>();
            _tracer.positionCount = 2; _tracer.startWidth = 0.012f; _tracer.endWidth = 0.004f;
            _tracer.sharedMaterial = Mats.Beam(); _tracer.startColor = new Color(1f, 0.9f, 0.5f, 0.9f); _tracer.endColor = new Color(1f, 0.7f, 0.3f, 0f);
            _tracer.enabled = false;
            var f = new GameObject("Flash");
            f.transform.SetParent(transform, false);
            f.transform.localPosition = Spec.Muzzle;
            _flash = f.AddComponent<Light>();
            _flash.type = LightType.Point; _flash.range = 6f; _flash.intensity = 0f; _flash.color = new Color(1f, 0.75f, 0.4f);
        }

        public void Use(PhysicsHand hand) => TryFire(hand, true);

        void TryFire(PhysicsHand hand, bool pressed)
        {
            if (_reloading || Time.time < _next) return;
            if (!Spec.Auto && !pressed) return;
            if (_ammo <= 0)
            {
                if (pressed) { Sfx.Play("guns/dry_click", transform.position, 0.7f, 1f); _next = Time.time + 0.25f; StartCoroutine(ReloadRun(hand)); }
                return;
            }
            _next = Time.time + Spec.Interval;
            _ammo--;
            Fire(hand);
        }

        void Fire(PhysicsHand hand)
        {
            var muzzle = transform.TransformPoint(Spec.Muzzle);
            var fwd = transform.forward;
            Enemies.RagdollEnemy.Alarm(muzzle, 25f, 9f);
            float dmgMul = Settings.WeaponDamage;
            Vector3 lastEnd = muzzle + fwd * Spec.Range;
            for (int i = 0; i < Spec.Pellets; i++)
            {
                var dir = Quaternion.Euler(Random.Range(-Spec.Spread, Spec.Spread), Random.Range(-Spec.Spread, Spec.Spread), 0f) * fwd;
                lastEnd = Bullet(muzzle, dir, Spec.Damage * dmgMul, i == 0);
            }

            Sfx.Play(Spec.Shot, muzzle, 1f, Random.Range(0.96f, 1.04f));
            hand.Ctrl.Haptic(Mathf.Clamp01(0.4f + Spec.Recoil * 0.25f), 0.06f + Spec.Recoil * 0.02f);
            // Recul : poussée vers l'arrière et relevé du canon
            _rb.AddForceAtPosition(-fwd * Spec.Recoil + transform.up * Spec.Recoil * 0.35f, muzzle, ForceMode.Impulse);
            _rb.AddTorque(-transform.right * Spec.Kick * 0.02f, ForceMode.Impulse);
            FX.Sparks(muzzle, 6);
            StartCoroutine(FlashRun(muzzle, lastEnd));
            if (Spec.Shells) Shell();
        }

        Vector3 Bullet(Vector3 from, Vector3 dir, float dmg, bool fx)
        {
            int mask = ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.Held) | (1 << Layers.UI));
            if (!Physics.Raycast(from, dir, out var hit, Spec.Range, mask, QueryTriggerInteraction.Ignore)) return from + dir * Spec.Range;
            var part = hit.collider.GetComponent<RagdollPart>();
            if (part != null && part.Owner != null)
            {
                part.Owner.TakeHit(part, dmg, false, dir * Spec.Push, hit.point);
                if (!part.Owner.PowerDismember(part, hit.point, dir * 30f, dmg * 0.7f))
                    part.Owner.GoreHit(part, hit.point, dir * 40f, dmg, true, false, true);
                part.Owner.BoneHit(part, hit.point, dir * 8f, dmg * 0.7f, false);   // gros calibre : l'os éclate
                if (part.Body != null) part.Body.AddForceAtPosition(dir * Spec.Push, hit.point, ForceMode.Impulse);
                Sfx.Play("guns/bullet_impact", hit.point, 0.9f, Random.Range(0.9f, 1.1f));
                return hit.point;
            }
            var rb = hit.rigidbody;
            if (rb != null && !rb.isKinematic) rb.AddForceAtPosition(dir * Spec.Push * 0.6f, hit.point, ForceMode.Impulse);
            var target = hit.collider.GetComponentInParent<Cosmos.SpaceTarget>(); if (target != null) target.Hit(dmg * 0.8f, hit.point);
            var tnt = hit.collider.GetComponentInParent<TntItem>();
            if (tnt != null) tnt.Prime(0.2f);
            if (hit.collider.GetComponent<Chunk>() != null)
            {
                var w = VoxelWorld.Instance;
                var p = VoxelWorld.ToBlock(hit.point - hit.normal * 0.05f);
                if (w != null)
                {
                    var b = w.Get(p);
                    if (b == Block.Tnt) w.Damage(p, 1f); else w.Damage(p, Spec.BlockDamage);
                    if (fx) FX.Dust(hit.point, Blocks.Get(b).Debris, 5);
                }
            }
            if (fx)
            {
                FX.Sparks(hit.point, 5);
                if (Random.value < 0.35f) Sfx.Play("guns/ricochet", hit.point, 0.6f, Random.Range(0.9f, 1.15f));
            }
            return hit.point;
        }

        IEnumerator FlashRun(Vector3 a, Vector3 b)
        {
            _flash.intensity = 4f;
            _tracer.enabled = true; _tracer.SetPosition(0, a); _tracer.SetPosition(1, b);
            yield return null; yield return null;
            _flash.intensity = 0f; _tracer.enabled = false;
        }

        void Shell()
        {
            if (_cube == null) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube); _cube = tmp.GetComponent<MeshFilter>().sharedMesh; Destroy(tmp); }
            var go = new GameObject("Douille");
            go.layer = Layers.Debris;
            go.transform.SetPositionAndRotation(transform.TransformPoint(Spec.Muzzle * 0.4f + new Vector3(0.03f, 0.03f, 0f)), transform.rotation);
            go.transform.localScale = new Vector3(0.012f, 0.012f, 0.03f);
            go.AddComponent<MeshFilter>().sharedMesh = _cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(new Color(0.85f, 0.65f, 0.25f), 0.8f, 0.9f);
            go.AddComponent<BoxCollider>();
            var r = go.AddComponent<Rigidbody>(); r.mass = 0.02f;
            r.linearVelocity = _rb.linearVelocity + transform.right * Random.Range(1.5f, 2.5f) + transform.up * Random.Range(1f, 2f);
            r.angularVelocity = Random.insideUnitSphere * 20f;
            go.AddComponent<ShellSound>();
            go.AddComponent<AutoDestroy>().Init(6f);
        }

        IEnumerator ReloadRun(PhysicsHand hand)
        {
            if (_reloading || _ammo == Spec.Mag) yield break;
            _reloading = true;
            yield return new WaitForSeconds(0.25f);
            Sfx.Play(Spec.Reload, transform.position, 0.9f, 1f);
            yield return new WaitForSeconds(Spec.ReloadTime);
            _ammo = Spec.Mag;
            _reloading = false;
            if (hand != null) hand.Ctrl.Haptic(0.3f, 0.05f);
        }

        void Update()
        {
            var rig = VRRig.Instance;
            if (rig == null || _rb == null) return;
            PhysicsHand h = rig.LeftHand.Held == _rb ? rig.LeftHand : rig.RightHand.Held == _rb ? rig.RightHand : null;
            if (h == null) { _wasDown = false; return; }
            bool down = h.Ctrl.TriggerHeld;
            if (down) TryFire(h, !_wasDown);
            _wasDown = down;
            if (h.Ctrl.StickClickDown) StartCoroutine(ReloadRun(h));
        }
    }

    /// <summary>Petit tintement de douille au premier rebond.</summary>
    public sealed class ShellSound : MonoBehaviour
    {
        bool _done;
        void OnCollisionEnter(Collision c)
        {
            if (_done) return; _done = true;
            Sfx.Play("guns/shell", transform.position, 0.35f, Random.Range(0.9f, 1.15f));
        }
    }
}
