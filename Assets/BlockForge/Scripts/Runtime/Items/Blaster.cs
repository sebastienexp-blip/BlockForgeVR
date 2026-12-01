using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>Lance-pierres automatique : gâchette = tire des cailloux physiques (recul ressenti dans la main).</summary>
    public sealed class Blaster : MonoBehaviour, IUsable
    {
        static Mesh _cube;
        float _next;

        public void Use(PhysicsHand hand)
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.18f;
            if (_cube == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cube = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            var muzzle = transform.TransformPoint(new Vector3(0, 0.03f, 0.27f));
            var dir = transform.forward;
            var go = new GameObject("Caillou");
            go.layer = Layers.Props;
            go.transform.SetPositionAndRotation(muzzle, transform.rotation);
            go.transform.localScale = Vector3.one * 0.07f;
            go.AddComponent<MeshFilter>().sharedMesh = _cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(new Color(0.5f, 0.5f, 0.52f));
            go.AddComponent<BoxCollider>();
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.25f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = dir * 38f + GetComponent<Rigidbody>().linearVelocity;
            var d = go.AddComponent<ImpactDealer>();
            d.DamagePerSpeed = 1.1f;
            d.MiningPerSpeed = 0.12f;
            d.MinSpeed = 4f;
            go.AddComponent<AutoDestroy>().Init(4f);
            foreach (var c in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, go.GetComponent<Collider>(), true);

            GetComponent<Rigidbody>().AddForceAtPosition(-dir * 1.6f + transform.up * 0.6f, muzzle, ForceMode.Impulse);
            hand.Ctrl.Haptic(0.6f, 0.05f);
            Sfx.Play("combat/bow_release", muzzle, 0.7f, 1.6f);
            FX.Sparks(muzzle, 4);
        }

        void Update()
        {
            // Tir automatique tant que la gâchette reste appuyée
            var rig = VRRig.Instance;
            if (rig == null) return;
            var rb = GetComponent<Rigidbody>();
            if (rig.LeftHand.Held == rb && rig.LeftHand.Ctrl.TriggerHeld) Use(rig.LeftHand);
            else if (rig.RightHand.Held == rb && rig.RightHand.Ctrl.TriggerHeld) Use(rig.RightHand);
        }
    }
}
