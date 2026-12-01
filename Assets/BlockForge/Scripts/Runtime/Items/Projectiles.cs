using BlockForge.Enemies;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>Orbe magique lancée par les mages : lumineuse, suit une trajectoire droite, éclate au contact.</summary>
    public sealed class MagicOrb : MonoBehaviour
    {
        Rigidbody _rb;
        float _damage;
        bool _hostile, _done;
        RagdollEnemy _caster;
        float _life = 5f;

        public static void Cast(Vector3 pos, Vector3 velocity, float damage, bool hostile, RagdollEnemy caster)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Orbe magique";
            go.layer = Layers.Props;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.22f;
            go.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(hostile ? new Color(0.75f, 0.25f, 1f) : new Color(0.3f, 0.85f, 1f));
            go.GetComponent<Collider>().isTrigger = true;
            var rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearVelocity = velocity;
            var l = new GameObject("Lueur").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.type = LightType.Point; l.range = 4f; l.intensity = 2f; l.color = hostile ? new Color(0.75f, 0.3f, 1f) : new Color(0.3f, 0.85f, 1f);
            var o = go.AddComponent<MagicOrb>();
            o._rb = rb; o._damage = damage; o._hostile = hostile; o._caster = caster;
        }

        void Update()
        {
            _life -= Time.deltaTime;
            if (Random.value < 0.5f) FX.Sparks(transform.position, 1);
            if (_life <= 0f) Burst();
        }

        public void HitPlayer()
        {
            if (!_hostile || _done) return;
            VRRig.Instance?.Damage(_damage * Settings.EnemyDamageMult);
            VRRig.Instance?.Knockback(_rb.linearVelocity.normalized * 3f + Vector3.up * 2f);
            Burst();
        }

        void OnTriggerEnter(Collider other)
        {
            if (_done) return;
            var part = other.GetComponentInParent<RagdollPart>();
            if (part != null)
            {
                if (part.Owner == _caster || (part.Owner != null && part.Owner.IsHostile == _hostile)) return;
                part.Owner?.TakeDamage(_damage, part, false);
                part.Body.AddForce(_rb.linearVelocity.normalized * 6f + Vector3.up * 3f, ForceMode.VelocityChange);
                Burst();
                return;
            }
            if (other.gameObject.layer == Layers.World || other.attachedRigidbody != null) Burst();
        }

        void Burst()
        {
            if (_done) return;
            _done = true;
            FX.Poof(transform.position, _hostile ? new Color(0.7f, 0.3f, 1f) : new Color(0.3f, 0.85f, 1f), 18);
            FX.Sparks(transform.position, 14);
            Sfx.Play(Sfx.Pop, transform.position, 0.8f, 0.5f);
            Destroy(gameObject);
        }
    }
}
