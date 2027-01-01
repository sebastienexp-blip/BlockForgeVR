using BlockForge.Items;
using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>
    /// Étuis sur le corps (style Bonelab) : hanche gauche, hanche droite et dos.
    /// Lâcher une arme près d'un étui la range (elle suit le corps) ; on la reprend en l'attrapant.
    /// </summary>
    public sealed class Holsters : MonoBehaviour
    {
        public static Holsters Instance { get; private set; }

        sealed class Slot
        {
            public string Name;
            public Vector3 Offset;       // par rapport au corps (x droite, y depuis la tête, z avant)
            public Vector3 Euler;        // orientation de l'objet rangé
            public Rigidbody Item;
            public Transform Marker;
            public Material MarkerMat;
        }

        Slot[] _slots;
        VRRig _rig;
        const float SnapDistance = 0.22f;

        public static Holsters Create(VRRig rig)
        {
            var go = new GameObject("Etuis");
            var h = go.AddComponent<Holsters>();
            h._rig = rig;
            Instance = h;
            h._slots = new[]
            {
                new Slot { Name = "Hanche gauche", Offset = new Vector3(-0.2f, -0.72f, 0.02f), Euler = new Vector3(100f, 0f, 0f) },
                new Slot { Name = "Hanche droite", Offset = new Vector3(0.2f, -0.72f, 0.02f), Euler = new Vector3(100f, 0f, 0f) },
                new Slot { Name = "Dos", Offset = new Vector3(0.05f, -0.25f, -0.2f), Euler = new Vector3(-60f, 0f, 30f) },
            };
            foreach (var s in h._slots)
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(m.GetComponent<Collider>());
                m.name = "Repère " + s.Name;
                m.transform.SetParent(go.transform, false);
                m.transform.localScale = Vector3.one * 0.1f;
                s.MarkerMat = Mats.Transparent(new Color(0.4f, 0.8f, 1f, 0f));
                var r = m.GetComponent<Renderer>();
                r.sharedMaterial = s.MarkerMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.Marker = m.transform;
            }
            return h;
        }

        Vector3 SlotPosition(Slot s, out Quaternion bodyRot)
        {
            var fwd = _rig.Head.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = _rig.transform.forward;
            bodyRot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            var headPos = _rig.Head.position;
            float floor = _rig.transform.position.y;
            var p = headPos + bodyRot * new Vector3(s.Offset.x, 0f, s.Offset.z);
            // Les hanches sont à ~55 % de la hauteur de la tête
            p.y = s.Offset.y < -0.5f ? Mathf.Lerp(floor, headPos.y, 0.55f) : headPos.y + s.Offset.y;
            return p;
        }

        /// <summary>Appelé quand une main lâche un objet : le range s'il est près d'un étui libre.</summary>
        public bool TryHolster(Rigidbody rb, Vector3 handPos)
        {
            var g = rb.GetComponent<Grabbable>();
            if (g == null || !g.HasGrip || g.Holders > 0) return false;
            foreach (var s in _slots)
            {
                if (s.Item != null) continue;
                if (Vector3.Distance(SlotPosition(s, out _), handPos) > SnapDistance) continue;
                s.Item = rb;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;
                Layers.SetRecursive(rb.gameObject, Layers.Held);
                Sfx.Play(Sfx.Place, handPos, 0.6f, 1.4f);
                return true;
            }
            return false;
        }

        /// <summary>Retire un objet de son étui (quand on l'attrape).</summary>
        public void Release(Rigidbody rb)
        {
            foreach (var s in _slots)
                if (s.Item == rb)
                {
                    s.Item = null;
                    rb.isKinematic = false;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                }
        }

        public bool Holds(GameObject g) { foreach (var s in _slots) if (s.Item != null && s.Item.transform.IsChildOf(g.transform)) return true; return false; }

        public bool IsHolstered(Rigidbody rb)
        {
            foreach (var s in _slots) if (s.Item == rb) return true;
            return false;
        }

        void LateUpdate()
        {
            if (_rig == null) return;
            var l = _rig.LeftHand; var r = _rig.RightHand;
            foreach (var s in _slots)
            {
                var pos = SlotPosition(s, out var bodyRot);
                if (s.Item != null)
                {
                    var rot = bodyRot * Quaternion.Euler(s.Euler);
                    var g = s.Item.GetComponent<Grabbable>();
                    var grip = g != null ? g.GripPosition : Vector3.zero;
                    s.Item.transform.SetPositionAndRotation(pos - rot * grip, rot);
                    s.Item.position = s.Item.transform.position;
                    s.Item.rotation = rot;
                }
                // Repère visible quand une main tenant une arme s'approche d'un étui libre
                float a = 0f;
                if (s.Item == null)
                {
                    a = Mathf.Max(Near(l, pos), Near(r, pos));
                }
                s.Marker.position = pos;
                s.MarkerMat.SetColor("_BaseColor", new Color(0.4f, 0.8f, 1f, a * 0.5f));
            }
        }

        static float Near(PhysicsHand h, Vector3 slot)
        {
            if (h.Held == null) return 0f;
            var g = h.Held.GetComponent<Grabbable>();
            if (g == null || !g.HasGrip) return 0f;
            float d = Vector3.Distance(h.transform.position, slot);
            return Mathf.Clamp01(1f - (d - SnapDistance) / 0.25f);
        }
    }
}
