using BlockForge.Enemies;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>
    /// Estoc (style Blade &amp; Sorcery) : une lame qui frappe pointe en avant s'enfonce dans le corps et y reste plantée.
    /// Elle glisse le long de son axe (on peut l'enfoncer davantage ou la ressortir), et un coup sec la retire.
    /// </summary>
    public sealed class Impaler : MonoBehaviour
    {
        public Collider Blade;          // collider qui peut pénétrer
        public float Length = 0.6f;     // longueur utile de la lame
        public float MinSpeed = 2.2f;

        Rigidbody _rb;
        ConfigurableJoint _joint;
        RagdollPart _victim;
        float _cooldown;

        void Awake() => _rb = GetComponent<Rigidbody>();

        public bool Stuck => _joint != null;

        void OnCollisionEnter(Collision c)
        {
            if (_joint != null || Time.time < _cooldown || c.contactCount == 0) return;
            var contact = c.GetContact(0);
            if (contact.thisCollider != Blade) return;
            var part = c.collider.GetComponent<RagdollPart>();
            if (part == null || part.Body == null) return;
            var rel = _rb.linearVelocity - part.Body.linearVelocity;
            var fwd = transform.forward;
            float along = Vector3.Dot(rel, fwd);
            if (along < MinSpeed || Vector3.Angle(rel, fwd) > 38f) return;
            Impale(part, contact.point, along);
        }

        void Impale(RagdollPart part, Vector3 point, float speed)
        {
            _victim = part;
            // On enfonce un peu la lame selon la vitesse
            float depth = Mathf.Clamp(speed * 0.03f, 0.04f, Length * 0.4f);
            transform.position += transform.forward * depth;
            _rb.position = transform.position;
            _joint = gameObject.AddComponent<ConfigurableJoint>();
            _joint.connectedBody = part.Body;
            _joint.anchor = transform.InverseTransformPoint(point);
            _joint.autoConfigureConnectedAnchor = true;
            _joint.axis = Vector3.forward;          // glissement le long de la lame
            _joint.secondaryAxis = Vector3.up;
            _joint.xMotion = ConfigurableJointMotion.Limited;
            _joint.yMotion = _joint.zMotion = ConfigurableJointMotion.Locked;
            _joint.angularXMotion = ConfigurableJointMotion.Limited;
            _joint.angularYMotion = _joint.angularZMotion = ConfigurableJointMotion.Locked;
            _joint.lowAngularXLimit = new SoftJointLimit { limit = -20f };
            _joint.highAngularXLimit = new SoftJointLimit { limit = 20f };
            _joint.linearLimit = new SoftJointLimit { limit = Length * 0.45f };
            _joint.xDrive = new JointDrive { positionSpring = 0f, positionDamper = 80f, maximumForce = float.MaxValue }; // frottement
            _joint.breakForce = 2600f;
            _joint.breakTorque = 2600f;
            _joint.enablePreprocessing = false;
            foreach (var col in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, part.Col, true);
            float dmg = speed * 9f * Settings.WeaponDamage;
            part.Owner?.TakeHit(part, dmg, false, _rb.linearVelocity, point);
            part.Owner?.TakeDamage(dmg * 0.3f, part, false);
            part.Owner?.GoreHit(part, point, _rb.linearVelocity, dmg, true, false, true);
            Sfx.Play(Sfx.Slash, point, 1f, 0.7f);
            FX.Hit(point, new Color(0.6f, 0.6f, 0.55f), 10);
            HapticPulse(0.8f);
        }

        void FixedUpdate()
        {
            if (_victim == null && _joint != null) Release();
            if (_joint == null && _victim != null)
            {
                // L'articulation a cédé : la lame est ressortie
                Release();
                Sfx.Play(Sfx.Slash, transform.position, 0.6f, 1.3f);
                HapticPulse(0.5f);
            }
        }

        void Release()
        {
            if (_joint != null) Destroy(_joint);
            if (_victim != null && _victim.Col != null) foreach (var col in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, _victim.Col, false);
            _joint = null;
            _victim = null;
            _cooldown = Time.time + 0.4f;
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
