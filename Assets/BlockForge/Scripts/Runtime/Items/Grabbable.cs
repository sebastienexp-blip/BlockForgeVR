using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>Objet qu'on peut utiliser en le tenant (gâchette).</summary>
    public interface IUsable
    {
        void Use(PhysicsHand hand);
    }

    /// <summary>
    /// Objet attrapable avec une poignée optionnelle (position/rotation de la main sur l'objet).
    /// Pendant qu'il est tenu, il ne cogne pas le corps du joueur ; il redevient normal une fois lâché et éloigné.
    /// </summary>
    public sealed class Grabbable : MonoBehaviour
    {
        public bool HasGrip;
        public Vector3 GripPosition;
        public Quaternion GripRotation = Quaternion.identity;
        /// <summary>Manche : la main peut saisir n'importe où entre ShaftMin et ShaftMax (axe Z local).</summary>
        public float ShaftMin, ShaftMax;
        /// <summary>Peut se tenir dans les deux sens (outil, lance…). Faux pour l'arc et le lance-pierres.</summary>
        public bool Reversible;
        public string DisplayName = "Objet";
        public int Holders { get; private set; }

        int _baseLayer;
        float _restoreAt = -1f;
        Rigidbody _rb;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _baseLayer = gameObject.layer;
        }

        public void SetGrip(Vector3 localPos, Vector3 localEuler)
        {
            HasGrip = true;
            GripPosition = localPos;
            GripRotation = Quaternion.Euler(localEuler);
        }

        public void SetShaft(float min, float max, bool reversible = true) { ShaftMin = min; ShaftMax = max; Reversible = reversible; }

        public void SetGrip(Vector3 localPos, Quaternion localRot)
        {
            HasGrip = true;
            GripPosition = localPos;
            GripRotation = localRot;
        }

        public void OnGrab(PhysicsHand hand)
        {
            if (Holders == 0) _baseLayer = gameObject.layer == Layers.Held ? _baseLayer : gameObject.layer;
            Holders++;
            Layers.SetRecursive(gameObject, Layers.Held);
            _restoreAt = -1f;
        }

        public void OnRelease(PhysicsHand hand)
        {
            Holders = Mathf.Max(0, Holders - 1);
            if (Holders == 0) _restoreAt = Time.time + 0.35f;
        }

        void Update()
        {
            if (_restoreAt < 0f || Holders > 0) return;
            if (Time.time < _restoreAt) return;
            if (Holsters.Instance != null && _rb != null && Holsters.Instance.IsHolstered(_rb)) return;
            // On attend que l'objet soit sorti du corps du joueur avant de réactiver les collisions avec lui
            var rig = VRRig.Instance;
            if (rig != null && _rb != null)
            {
                var feet = rig.transform.position + rig.transform.rotation * new Vector3(rig.Head.localPosition.x, 0, rig.Head.localPosition.z);
                var p = _rb.worldCenterOfMass;
                var flat = new Vector2(p.x - feet.x, p.z - feet.z);
                if (flat.magnitude < 0.6f && p.y > feet.y - 0.2f && p.y < rig.Head.position.y + 0.3f && Time.time < _restoreAt + 4f) return;
            }
            Layers.SetRecursive(gameObject, _baseLayer);
            _restoreAt = -1f;
        }
    }
}
