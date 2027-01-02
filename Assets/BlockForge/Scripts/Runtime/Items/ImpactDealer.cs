using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>
    /// Dégâts par impact physique : poings et armes cassent les blocs (minage) et blessent les ragdolls
    /// selon la vitesse du coup. Les colliders « tranchants » (lames) peuvent trancher des membres.
    /// </summary>
    public enum ToolKind { None, Pickaxe, Axe, Shovel }

    public sealed class ImpactDealer : MonoBehaviour
    {
        public ToolKind Tool;

        /// <summary>Bonus de l'outil selon le bloc (pioche → pierres, hache → bois, pelle → terre/sable).</summary>
        public static float ToolBonus(ToolKind tool, Block b)
        {
            if (tool == ToolKind.None) return 1f;
            int want = Blocks.Get(b).Tool;
            int have = tool == ToolKind.Pickaxe ? Blocks.ToolPick : tool == ToolKind.Axe ? Blocks.ToolAxe : Blocks.ToolShovel;
            return want == have ? 3.5f : 0.75f;
        }

        public float DamagePerSpeed = 4f;   // dégâts aux ennemis par m/s
        public float MiningPerSpeed = 1f;   // dégâts aux blocs par m/s
        public float MinSpeed = 1.5f;
        public bool Metal;
        public PhysicsHand Hand;            // si c'est une main
        public readonly HashSet<Collider> Sharp = new HashSet<Collider>();
        /// <summary>Axe du tranchant dans le repère de l'arme (le long du manche pour épée/hache, sur le côté pour la faux).</summary>
        public Vector3 BladeAxis = Vector3.forward;

        Rigidbody _rb;
        Grabbable _grab;
        float _nextWorldHit;
        readonly Dictionary<Object, float> _cooldown = new Dictionary<Object, float>();

        Vector3 _tipLocal;
        float _nextSwish, _nextClang;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _grab = GetComponent<Grabbable>();
            // Bout de l'arme : le point le plus éloigné de la poignée (c'est lui qui fend l'air)
            foreach (var col in GetComponentsInChildren<Collider>())
            {
                var lc = transform.InverseTransformPoint(col.bounds.center);
                var far = lc + lc.normalized * 0.5f * col.bounds.size.magnitude * 0.5f;
                if (far.sqrMagnitude > _tipLocal.sqrMagnitude) _tipLocal = far;
            }
        }

        /// <summary>
        /// Plan de coupe : il contient l'axe de la lame et la direction du mouvement au point d'impact.
        /// Un coup d'estoc (dans l'axe de la lame) ne coupe pas, il transperce.
        /// </summary>
        bool CutPlane(Vector3 point, Vector3 vel, out Plane plane)
        {
            plane = default;
            var axis = transform.TransformDirection(BladeAxis);
            if (vel.sqrMagnitude < 0.01f) return false;
            var n = Vector3.Cross(axis, vel.normalized);
            if (n.sqrMagnitude < 0.12f) return false;
            plane = new Plane(n.normalized, point);
            return true;
        }

        /// <summary>Sifflement de l'arme quand on la balance vite (plus grave pour les armes lourdes).</summary>
        void FixedUpdate()
        {
            // Seules les armes tenues sifflent (pas les mains vides), et uniquement quand on les balance :
            // le déplacement du joueur (course, saut) est retiré de la vitesse
            if (Time.time < _nextSwish || Hand != null || _grab == null || _grab.Holders == 0 || _rb == null) return;
            var rig = VRRig.Instance;
            var v = _rb.GetPointVelocity(transform.TransformPoint(_tipLocal)) - (rig != null ? rig.Velocity : Vector3.zero);
            float speed = v.magnitude;
            if (speed < 6f) return;
            _nextSwish = Time.time + 0.4f;
            bool heavy = _rb.mass >= 2.5f;
            float vol = Mathf.Clamp01((speed - 6f) / 6f + 0.2f) * 0.7f;
            Sfx.Play(heavy ? "combat/swish_heavy" : "combat/swish_light", transform.TransformPoint(_tipLocal), vol, Mathf.Clamp(speed / 10f, 0.85f, 1.15f));
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount == 0) return;
            float speed = c.relativeVelocity.magnitude;
            var contact = c.GetContact(0);
            bool onWorld = c.collider.GetComponent<Chunk>() != null;
            bool onBody = c.collider.GetComponent<RagdollPart>() != null;
            var otherDealer = !onWorld && !onBody ? c.collider.GetComponentInParent<ImpactDealer>() : null;
            if (Metal && otherDealer != null && otherDealer.Metal && otherDealer != this)
            {
                // Lame contre lame (ou toute arme en métal contre une autre) : vrai choc métallique + étincelles.
                // Une seule des deux armes joue le son.
                if (GetInstanceID() > otherDealer.GetInstanceID() && speed > 0.8f && Time.time >= _nextClang)
                {
                    _nextClang = Time.time + 0.12f;
                    float v = Mathf.Clamp01((speed - 0.8f) / 6f);
                    if (v > 0.25f) Sfx.Play("combat/clang", contact.point, 0.35f + v * 0.65f, Random.Range(0.92f, 1.1f));
                    else Sfx.Play("combat/clank_light", contact.point, 0.3f + v, Random.Range(1.05f, 1.25f));
                    if (v > 0.3f) FX.Sparks(contact.point, 4 + (int)(v * 10f));
                }
                HapticFeedback(Mathf.Clamp01(speed / 6f));
                otherDealer.HapticFeedback(Mathf.Clamp01(speed / 6f));
            }
            else if (!onWorld && !onBody) Sfx.Impact(contact.point, speed, Metal);
            else if (onWorld && VoxelWorld.Instance != null && speed > 1.2f)
            {
                // Coup sur un bloc : le son dépend de sa matière (et de l'outil s'il est en métal)
                var bp = VoxelWorld.ToBlock(contact.point - contact.normal * 0.12f);
                var blk = VoxelWorld.Instance.Get(bp);
                float vol = Mathf.Clamp01(0.25f + speed / 9f);
                if (Blocks.Solid(blk)) Sfx.BlockHit(blk, contact.point, vol);
                if (Metal && speed > 3f) Sfx.Play("combat/clank_light", contact.point, vol * 0.5f, 1.2f);
            }
            if (speed < MinSpeed) return;
            // Un objet posé qui tombe tout seul fait moins de dégâts qu'un coup porté
            bool wielded = Hand != null || (_grab != null && _grab.Holders > 0);
            float mult = wielded ? 1f : 0.5f;
            float eff = speed - MinSpeed * 0.5f;

            HapticFeedback(Mathf.Clamp01(speed / 8f));

            var other = c.collider;
            var part = other.GetComponent<RagdollPart>();
            if (part != null && part.Owner != null)
            {
                if (!Ready(part.Owner, 0.18f)) return;
                if (wielded && part.Owner.Alive) Achievements.Add("parry");
                bool sharp = Sharp.Contains(contact.thisCollider);
                // Coup réaliste : ce qui compte, c'est la vitesse du point qui frappe (bout de la lame, tête du marteau),
                // surtout la part dirigée vers la cible, et le poids de l'arme
                var body = _rb != null ? _rb : (Hand != null ? Hand.Body : null);
                var pv = body != null ? body.GetPointVelocity(contact.point) - part.Body.GetPointVelocity(contact.point) : -c.relativeVelocity;
                float along = Mathf.Abs(Vector3.Dot(pv, contact.normal));
                float hitSpeed = Mathf.Max(along, pv.magnitude * 0.55f);
                float massK = body != null ? Mathf.Lerp(0.8f, 1.35f, Mathf.InverseLerp(0.5f, 6f, body.mass)) : 1f;
                float eff2 = Mathf.Max(0f, hitSpeed - MinSpeed * 0.5f);
                float dmg = eff2 * DamagePerSpeed * mult * massK * Settings.WeaponDamage * (Hand != null || wielded ? Powers.StrengthMult : 1f);
                if (dmg <= 0.5f) return;
                float weaponMass = body != null ? Mathf.Min(body.mass, 8f) : 1.5f;
                // Coup donné avec le plat de la lame : ça claque, ça assomme, mais ça ne coupe pas
                float edge = sharp ? EdgeOn(contact.thisCollider, pv) : 1f;
                if (sharp && wielded && Settings.RealCuts && edge < 0.32f) { sharp = false; dmg *= 0.4f; Sfx.Play("combat/blade_flat", contact.point, Mathf.Clamp01(0.3f + hitSpeed / 12f), Random.Range(0.95f, 1.08f)); }
                // Lame : coupe réelle dans le sens du coup (plan contenant la lame et sa trajectoire)
                bool sliced = false;
                // Puissance du coup (vitesse × poids) : elle décide seule de la coupe / de l'arrachage,
                // même si l'ennemi a encore toute sa vie
                float power = hitSpeed * weaponMass * (Hand != null || wielded ? Powers.StrengthMult : 1f);
                if (Settings.Dismember && sharp && wielded && hitSpeed > 2.6f && (dmg > 8f || power > 6f) && CutPlane(contact.point, pv, out var plane))
                {
                    float need = Settings.RealCuts ? part.Owner.CutNeed(part) : 0f, blow = pv.magnitude * Mathf.Clamp(0.97f + 0.28f * Mathf.Log(weaponMass / 0.95f), 0.55f, 1.5f) * (0.55f + 0.45f * edge) * Powers.StrengthMult;      // m/s, pondérés par le poids de l'arme et l'angle du tranchant
                    if (blow >= need) sliced = part.Owner.SlicePart(part, plane, contact.point, pv.normalized * Mathf.Min(3f, hitSpeed * 0.3f));
                    else part.Owner.DeepCut(part, contact.point, pv, blow / Mathf.Max(0.1f, need));
                }
                if (!sliced && !sharp && wielded && part.Owner.PowerDismember(part, contact.point, pv, power)) sliced = true;
                part.Owner.TakeHit(part, dmg, false, pv * weaponMass * (Powers.Has(Powers.SuperStrength) ? 2.5f : 1f), contact.point);
                if (Hand != null) PowerSystem.OnPunch(part, contact.point, dmg);
                else if (wielded && Powers.Has(Powers.Vampire)) Player.VRRig.Instance?.HealBy(dmg * 0.15f);
                if (Settings.Gore) part.Owner.GoreHit(part, contact.point, pv, dmg, sharp && wielded, sliced);
                if (!sliced) part.Owner.BoneHit(part, contact.point, pv, dmg, sharp);
                if (Settings.BloodOn && wielded && Hand == null && _rb != null && part.Owner.BleedsRed && dmg > 6f) WeaponBlood.Smear(_rb, contact.point, transform.TransformDirection(BladeAxis), sharp ? Mathf.Clamp01((sliced ? 0.5f : 0.1f) + dmg / 60f) : Mathf.Clamp01(dmg / 90f));
                if (sharp) Sfx.Play(Sfx.Slash, contact.point, Mathf.Clamp(0.4f + dmg / 40f, 0.4f, 1f), Random.Range(0.9f, 1.2f));
                else
                {
                    // Bruitage selon ce qui frappe et où : claque, coup de poing au visage ou au corps, arme contondante
                    string key;
                    if (Hand != null)
                    {
                        if (part.IsHead) key = Hand.OpenHand ? "combat/slap" : "combat/punch_face";
                        else key = dmg > 28f ? "combat/kick" : "combat/punch_body";
                        if (!Sfx.Has(key)) key = dmg > 25f ? "combat/punch_heavy" : "combat/punch";
                    }
                    else key = dmg > 25f || (body != null && body.mass >= 3f) ? "combat/punch_heavy" : "combat/punch";
                    Sfx.Play(key, contact.point, Mathf.Clamp(0.35f + dmg / 30f, 0.35f, 1f), (Hand != null ? 1f : 1f / Mathf.Sqrt(massK)) * Random.Range(0.94f, 1.06f));
                    // Claque : la joue rougit (hématome léger, frais)
                    if (Hand != null && Hand.OpenHand && part.IsHead && dmg > 3f) Gore.Hematoma(part.transform, contact.point, (contact.point - part.Body.worldCenterOfMass).normalized, 0.07f, 0.15f);
                }
                HapticFeedback(Mathf.Clamp01(dmg / 30f) + 0.2f);
                return;
            }

            // Animaux et objets découpables (morceaux, fruits…)
            if (Sharp.Contains(contact.thisCollider) && wielded && Settings.Dismember)
            {
                var body2 = _rb != null ? _rb : null;
                var pv2 = body2 != null ? body2.GetPointVelocity(contact.point) : -c.relativeVelocity;
                if (c.rigidbody != null) pv2 -= c.rigidbody.GetPointVelocity(contact.point);
                float hs = pv2.magnitude;
                var animal = other.GetComponentInParent<Animal>();
                if (animal != null && animal.enabled && hs > 3.5f && (hs - 1f) * DamagePerSpeed * Settings.WeaponDamage > 15f && CutPlane(contact.point, pv2, out var ap))
                { animal.SliceBy(ap, contact.point, pv2.normalized * 1.5f); Sfx.Play("combat/slash", contact.point, 0.9f, 1f); return; }
                var sl = other.GetComponentInParent<Sliceable>();
                if (sl != null && sl.enabled && hs > 2.5f && CutPlane(contact.point, pv2, out var sp2))
                { if (sl.Cut(sp2, contact.point, pv2.normalized * 1.2f) != null) Sfx.Play("combat/slash", contact.point, 0.7f, 1.1f); return; }
            }

            var tnt = other.GetComponentInParent<TntItem>();
            if (tnt != null && speed > 3f) { tnt.Prime(0.8f); return; }

            if (other.GetComponent<Chunk>() != null && VoxelWorld.Instance != null)
            {
                // Une lame qui se plante ne casse pas le bloc
                var impaler = GetComponent<Impaler>();
                if (impaler != null && (impaler.Stuck || impaler.WouldPlant(c))) return;
                if (Time.time < _nextWorldHit) return;
                _nextWorldHit = Time.time + 0.12f;
                var w = VoxelWorld.Instance;
                var p = VoxelWorld.ToBlock(contact.point - contact.normal * 0.12f);
                if (!w.IsSolid(p)) p = VoxelWorld.ToBlock(contact.point + contact.normal * 0.12f);
                if (!w.IsSolid(p)) return;
                w.Damage(p, eff * MiningPerSpeed * mult * ToolBonus(Tool, w.Get(p)) * Settings.MiningPower);
            }
        }

        /// <summary>1 : le tranchant arrive de face ; 0 : la lame frappe à plat. Calculé d'après la face la plus large de la lame.</summary>
        static float EdgeOn(Collider c, Vector3 v)
        {
            if (!(c is BoxCollider b) || v.sqrMagnitude < 0.01f) return 1f;
            var s = Vector3.Scale(b.size, c.transform.lossyScale); s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            var n = s.x <= s.y && s.x <= s.z ? c.transform.right : s.y <= s.z ? c.transform.up : c.transform.forward;
            return 1f - Mathf.Abs(Vector3.Dot(n, v.normalized));
        }

        bool Ready(Object key, float delay)
        {
            if (_cooldown.TryGetValue(key, out var t) && Time.time < t) return false;
            _cooldown[key] = Time.time + delay;
            return true;
        }

        internal void HapticFeedback(float k)
        {
            k = Mathf.Clamp01(k);
            if (Hand != null) { Hand.Ctrl.Haptic(0.25f + k * 0.75f, 0.05f + k * 0.1f); return; }
            if (_grab == null || _grab.Holders == 0 || VRRig.Instance == null) return;
            var rig = VRRig.Instance;
            if (rig.LeftHand.Held == _rb) rig.LeftHand.Ctrl.Haptic(0.25f + k * 0.75f, 0.06f + k * 0.12f);
            if (rig.RightHand.Held == _rb) rig.RightHand.Ctrl.Haptic(0.25f + k * 0.75f, 0.06f + k * 0.12f);
        }
    }
}
