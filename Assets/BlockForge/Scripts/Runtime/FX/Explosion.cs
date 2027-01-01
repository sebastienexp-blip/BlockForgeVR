using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Explosion : cratère dans le monde, souffle physique sur les objets et ragdolls, dégâts au joueur.</summary>
    public static class Explosion
    {
        static readonly Collider[] Hits = new Collider[128];
        static readonly HashSet<Rigidbody> Pushed = new HashSet<Rigidbody>();
        static readonly HashSet<RagdollEnemy> Hurt = new HashSet<RagdollEnemy>();

        public static void Detonate(Vector3 pos, float radius, float power)
        {
            Stats.Explosions++;
            Enemies.RagdollEnemy.Alarm(pos, radius * 8f + 10f, 10f);
            FX.Explosion(pos, radius);
            bool far = Player.VRRig.Instance != null && Vector3.Distance(Player.VRRig.Instance.Head.position, pos) > 35f; Sfx.Play(far ? "combat/explosion_far" : "combat/explosion", pos, 1f, Random.Range(0.9f, 1.05f));
            if (VoxelWorld.Instance != null) VoxelWorld.Instance.Blast(pos, radius * 0.75f);

            float force = 900f * power;
            int n = Physics.OverlapSphereNonAlloc(pos, radius * 2f, Hits, ~0, QueryTriggerInteraction.Ignore);
            Pushed.Clear(); Hurt.Clear();
            for (int i = 0; i < n; i++)
            {
                var rb = Hits[i].attachedRigidbody;
                if (rb != null && !rb.isKinematic && Pushed.Add(rb))
                    rb.AddExplosionForce(force * Mathf.Clamp(rb.mass, 0.3f, 6f), pos, radius * 2f, 0.6f, ForceMode.Impulse);
                var part = Hits[i].GetComponent<RagdollPart>();
                if (part != null && part.Owner != null && Hurt.Add(part.Owner))
                {
                    float d = Vector3.Distance(pos, Hits[i].transform.position);
                    part.Owner.TakeDamage(Mathf.Lerp(140f, 20f, d / (radius * 2f)) * power, part, true);
                }
                var target = Hits[i].GetComponentInParent<Cosmos.SpaceTarget>(); if (target != null) target.Hit(45f * power * Mathf.Max(1f, radius * 0.6f), pos);
                var animal = Hits[i].GetComponentInParent<Animal>();
                if (animal != null) animal.Hurt(60f * power, Hits[i].transform.position);
                var tnt = Hits[i].GetComponentInParent<Items.TntItem>();
                if (tnt != null) tnt.Prime(Random.Range(0.15f, 0.4f));
            }

            var rig = VRRig.Instance;
            if (rig != null)
            {
                float d = Vector3.Distance(rig.Head.position, pos);
                if (d < radius * 1.8f)
                {
                    float k = 1f - d / (radius * 1.8f);
                    rig.Damage(55f * k * power);
                    rig.Knockback((rig.Head.position - pos).normalized * 9f * k + Vector3.up * 5f * k);
                }
            }
        }
    }
}
