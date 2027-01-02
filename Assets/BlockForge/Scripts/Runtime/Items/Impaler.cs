using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>
    /// Armes blanches qui se plantent (style Blade &amp; Sorcery) : estoc avec la pointe, ou coup de taille pour les haches.
    /// Elles se plantent n'importe où : dans un corps (n'importe quelle partie), un animal, un arbre, la terre, un mur,
    /// une caisse ou un immeuble — selon la dureté et la vitesse du coup. La lame glisse le long de son axe
    /// (on peut l'enfoncer davantage ou la ressortir) et un coup sec la retire.
    /// </summary>
    public sealed class Impaler : MonoBehaviour
    {
        /// <summary>Pointe principale (compatibilité) : collider, axe = +Z local.</summary>
        public Collider Blade;
        public float Length = 0.6f;     // longueur utile de la lame
        public float MinSpeed = 2.2f;

        /// <summary>Tranchants ou pointes supplémentaires : collider, direction de pénétration (locale), profondeur max.</summary>
        readonly List<(Collider col, Vector3 axis, float len, bool chop)> _extra = new List<(Collider, Vector3, float, bool)>();

        Rigidbody _rb;
        ConfigurableJoint _joint;
        RagdollPart _victim;
        Rigidbody _stuckBody;            // objet planté (caisse, animal…) ; null + _inWorld = planté dans le décor
        bool _inWorld;
        Vector3Int _block; bool _inVoxel;
        Collider _ignored, _bladeUsed;
        float _cooldown;

        void Awake() => _rb = GetComponent<Rigidbody>();

        public bool Stuck => _joint != null;
        public static bool Diag;

        /// <summary>Ajoute une partie qui peut se planter (pointe ou tranchant de hache).</summary>
        public void AddEdge(Collider c, Vector3 localAxis, float len, bool chop)
        {
            if (c != null) _extra.Add((c, localAxis.normalized, len, chop));
        }

        /// <summary>Ce choc va-t-il planter la lame ? (le porteur ne casse alors pas le bloc touché)</summary>
        public bool WouldPlant(Collision c) => Evaluate(c, false);

        void OnCollisionEnter(Collision c) => Evaluate(c, true);

        bool Evaluate(Collision c, bool act)
        {
            if (_joint != null || Time.time < _cooldown || c.contactCount == 0 || _rb == null) return false;
            // Le premier point de contact n'est pas forcément la lame : on cherche celui qui touche une pointe ou un tranchant
            ContactPoint contact = c.GetContact(0);
            Vector3 axisL = Vector3.forward; float len = Length; bool chop = false; bool ok = false;
            for (int ci = 0; ci < c.contactCount && !ok; ci++)
            {
                var cp = c.GetContact(ci);
                if (Blade != null && cp.thisCollider == Blade) { contact = cp; axisL = Vector3.forward; len = Length; chop = false; ok = true; break; }
                foreach (var e in _extra) if (cp.thisCollider == e.col) { contact = cp; axisL = e.axis; len = e.len; chop = e.chop; ok = true; break; }
            }
            if (!ok) { if (act && Diag) Debug.Log("[Impaler] " + name + " : choc sur " + contact.thisCollider.name + " (pas une lame) contre " + c.collider.name); return false; }

            var axis = transform.TransformDirection(axisL);
            var otherRb = c.rigidbody;
            var rel = _rb.linearVelocity - (otherRb != null ? otherRb.linearVelocity : Vector3.zero);
            float along = Vector3.Dot(rel, axis);
            float maxAngle = chop ? 42f : 50f;
            if (along <= 0f || Vector3.Angle(rel, axis) > maxAngle) { if (act && Diag) Debug.Log("[Impaler] " + name + " : angle " + Vector3.Angle(rel, axis).ToString("0") + "° vitesse " + along.ToString("0.0") + " contre " + c.collider.name); return false; }

            // Corps des personnages : n'importe quelle partie
            var part = c.collider.GetComponent<RagdollPart>();
            if (part != null && part.Body != null)
            {
                if (along < MinSpeed * (chop ? 1.1f : 1f)) return false;
                if (act) ImpalePart(part, contact.point, along, axisL, len, chop, contact.thisCollider);
                return true;
            }
            if (c.collider.GetComponentInParent<Player.PhysicsHand>() != null || c.collider.GetComponentInParent<Player.VRRig>() != null) return false;
            if (c.collider.GetComponentInParent<Impaler>() != null) return false; // pas dans une autre arme

            // Animaux
            var an = c.collider.GetComponentInParent<Animal>();
            if (an != null)
            {
                if (along < MinSpeed) return false;
                if (!act) return true;
                an.Hurt(along * 8f * Settings.WeaponDamage, contact.point);
                Embed(an.GetComponent<Rigidbody>(), contact, along, axisL, len * 0.6f, chop, 1600f);
                Sfx.Play(Sfx.Slash, contact.point, 0.9f, 0.75f);
                return true;
            }

            // Décor et objets : selon la dureté
            float need = 3.2f;
            bool vox = false; Vector3Int bpos = default;
            var w = VoxelWorld.Instance;
            if (otherRb == null && w != null && c.collider.GetComponentInParent<Chunk>() != null)
            {
                var bp = VoxelWorld.ToBlock(contact.point - contact.normal * 0.04f);
                if (w.Get(bp) == Block.Air) bp = VoxelWorld.ToBlock(contact.point + contact.normal * 0.04f);
                var blk = w.Get(bp);
                var info = Blocks.Get(blk);
                if (blk == Block.Air) { if (act && Diag) Debug.Log("[Impaler] " + name + " : bloc vide"); return false; }
                if (float.IsInfinity(info.Hardness) || info.Hardness > 40f) { if (act && Diag) Debug.Log("[Impaler] " + name + " : bloc incassable"); return false; }     // incassable : ça ricoche
                // terre, sable, feuilles, neige : facile · bois (tout ce qui se coupe à la hache) : moyen · pierre, métal : très fort
                need = info.Tool == 3 || info.Hardness <= 1.6f ? 2.6f : info.Tool == 2 ? 3.6f : 7.5f;
                bpos = bp; vox = true;
            }
            else if (otherRb == null) need = 6.5f;   // béton, immeubles, gros décor
            else if (otherRb.mass > 50f) need = 5f;
            if (along < need) { if (act && Diag) Debug.Log("[Impaler] " + name + " : trop lent " + along.ToString("0.0") + " < " + need.ToString("0.0") + " contre " + c.collider.name); return false; }
            if (!act) return true;
            _block = bpos; _inVoxel = vox;
            Embed(otherRb, contact, along, axisL, len * (chop ? 0.35f : 0.5f), chop, 1500f);
            Sfx.Play(_inVoxel ? "blocks/hit_wood" : "combat/slash", contact.point, 0.8f, Random.Range(0.6f, 0.8f));
            FX.Hit(contact.point, new Color(0.55f, 0.5f, 0.42f), 8);
            return true;
        }

        void ImpalePart(RagdollPart part, Vector3 point, float speed, Vector3 axisL, float len, bool chop, Collider used)
        {
            _victim = part;
            float depth = Mathf.Clamp(speed * 0.03f, 0.04f, len * (chop ? 0.25f : 0.4f));
            transform.position += transform.TransformDirection(axisL) * depth;
            _rb.position = transform.position;
            MakeJoint(part.Body, point, axisL, len, 2600f);
            foreach (var col in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, part.Col, true);
            float dmg = speed * (chop ? 11f : 9f) * Settings.WeaponDamage;
            part.Owner?.TakeHit(part, dmg, false, _rb.linearVelocity, point);
            part.Owner?.TakeDamage(dmg * 0.3f, part, false);
            part.Owner?.GoreHit(part, point, _rb.linearVelocity, dmg, true, false, true);
            if (Settings.BloodOn && part.Owner != null && part.Owner.BleedsRed) WeaponBlood.Smear(_rb, point, transform.TransformDirection(axisL), 0.8f);
            Sfx.Play(Sfx.Slash, point, 1f, 0.7f);
            FX.Hit(point, new Color(0.6f, 0.6f, 0.55f), 10);
            HapticPulse(0.8f);
        }

        void Embed(Rigidbody body, ContactPoint contact, float speed, Vector3 axisL, float len, bool chop, float breakForce)
        {
            float depth = Mathf.Clamp(speed * 0.012f, 0.02f, len * 0.6f);
            transform.position += transform.TransformDirection(axisL) * depth;
            _rb.position = transform.position;
            _stuckBody = body; _inWorld = body == null;
            MakeJoint(body, contact.point, axisL, len, breakForce);
            _bladeUsed = contact.thisCollider;
            _ignored = contact.otherCollider;
            if (_bladeUsed != null && _ignored != null) Physics.IgnoreCollision(_bladeUsed, _ignored, true);
            HapticPulse(0.7f);
        }

        void MakeJoint(Rigidbody body, Vector3 point, Vector3 axisL, float len, float breakForce)
        {
            _joint = gameObject.AddComponent<ConfigurableJoint>();
            _joint.connectedBody = body;          // null = planté dans le monde
            _joint.anchor = transform.InverseTransformPoint(point);
            _joint.autoConfigureConnectedAnchor = true;
            _joint.axis = axisL;                  // glissement le long de la lame
            _joint.secondaryAxis = Mathf.Abs(Vector3.Dot(axisL, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            _joint.xMotion = ConfigurableJointMotion.Limited;
            _joint.yMotion = _joint.zMotion = ConfigurableJointMotion.Locked;
            _joint.angularXMotion = ConfigurableJointMotion.Limited;
            _joint.angularYMotion = _joint.angularZMotion = ConfigurableJointMotion.Locked;
            _joint.lowAngularXLimit = new SoftJointLimit { limit = -20f };
            _joint.highAngularXLimit = new SoftJointLimit { limit = 20f };
            _joint.linearLimit = new SoftJointLimit { limit = len * 0.45f };
            _joint.xDrive = new JointDrive { positionSpring = 0f, positionDamper = body == null ? 200f : 80f, maximumForce = float.MaxValue }; // frottement
            _joint.breakForce = breakForce;
            _joint.breakTorque = breakForce;
            _joint.enablePreprocessing = false;
        }

        void FixedUpdate()
        {
            if (_joint != null)
            {
                // La victime a disparu, ou le bloc où la lame était plantée a été cassé : elle tombe
                if (_victim == null && !_inWorld && _stuckBody == null) { Release(); return; }
                if (_inVoxel && VoxelWorld.Instance != null && VoxelWorld.Instance.Get(_block) == Block.Air) { Release(); return; }
            }
            if (_joint == null && (_victim != null || _inWorld || _stuckBody != null))
            {
                // L'articulation a cédé : la lame est ressortie
                Release();
                Sfx.Play("combat/blade_pull", transform.position, 0.7f, Random.Range(0.95f, 1.08f));
                HapticPulse(0.5f);
            }
        }

        void Release()
        {
            if (Diag && _joint != null) Debug.Log("[Impaler] " + name + " : relâché (bloc cassé ou victime partie)");
            if (_joint != null) Destroy(_joint);
            if (_victim != null && _victim.Col != null) foreach (var col in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, _victim.Col, false);
            if (_bladeUsed != null && _ignored != null) Physics.IgnoreCollision(_bladeUsed, _ignored, false);
            _joint = null;
            _victim = null; _stuckBody = null; _inWorld = false; _inVoxel = false; _ignored = null; _bladeUsed = null;
            _cooldown = Time.time + 0.4f;
            if (_rb != null) _rb.WakeUp();
        }

        void HapticPulse(float k)
        {
            var rig = Player.VRRig.Instance;
            if (rig == null) return;
            if (rig.LeftHand.Held == _rb) rig.LeftHand.Ctrl.Haptic(k, 0.08f);
            if (rig.RightHand.Held == _rb) rig.RightHand.Ctrl.Haptic(k, 0.08f);
        }
    }
}
