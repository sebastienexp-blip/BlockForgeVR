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
            switch (tool)
            {
                case ToolKind.Pickaxe:
                    return b == Block.Stone || b == Block.Cobble || b == Block.Brick || b == Block.Gold || b == Block.Iron || b == Block.Obsidian || b == Block.Glow ? 3.5f : 0.8f;
                case ToolKind.Axe:
                    return b == Block.Log || b == Block.Planks || b == Block.Leaves ? 3.5f : 0.8f;
                case ToolKind.Shovel:
                    return b == Block.Dirt || b == Block.Grass || b == Block.Sand || b == Block.Gravel || b == Block.Snow ? 3.5f : 0.7f;
                default: return 1f;
            }
        }

        public float DamagePerSpeed = 4f;   // dégâts aux ennemis par m/s
        public float MiningPerSpeed = 1f;   // dégâts aux blocs par m/s
        public float MinSpeed = 1.5f;
        public bool Metal;
        public PhysicsHand Hand;            // si c'est une main
        public readonly HashSet<Collider> Sharp = new HashSet<Collider>();

        Rigidbody _rb;
        Grabbable _grab;
        float _nextWorldHit;
        readonly Dictionary<Object, float> _cooldown = new Dictionary<Object, float>();

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _grab = GetComponent<Grabbable>();
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount == 0) return;
            float speed = c.relativeVelocity.magnitude;
            var contact = c.GetContact(0);
            Sfx.Impact(contact.point, speed, Metal);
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
                bool sharp = Sharp.Contains(contact.thisCollider);
                float dmg = eff * DamagePerSpeed * mult * Settings.WeaponDamage;
                part.Owner.TakeHit(part, dmg, Settings.Dismember && sharp && speed > 4.5f && wielded, c.relativeVelocity, contact.point);
                if (sharp) Sfx.Play(Sfx.Slash, contact.point, 0.8f, Random.Range(0.9f, 1.2f));
                return;
            }

            var tnt = other.GetComponentInParent<TntItem>();
            if (tnt != null && speed > 3f) { tnt.Prime(0.8f); return; }

            if (other.GetComponent<Chunk>() != null && VoxelWorld.Instance != null)
            {
                if (Time.time < _nextWorldHit) return;
                _nextWorldHit = Time.time + 0.12f;
                var w = VoxelWorld.Instance;
                var p = VoxelWorld.ToBlock(contact.point - contact.normal * 0.12f);
                if (!w.IsSolid(p)) p = VoxelWorld.ToBlock(contact.point + contact.normal * 0.12f);
                if (!w.IsSolid(p)) return;
                w.Damage(p, eff * MiningPerSpeed * mult * ToolBonus(Tool, w.Get(p)) * Settings.MiningPower);
            }
        }

        bool Ready(Object key, float delay)
        {
            if (_cooldown.TryGetValue(key, out var t) && Time.time < t) return false;
            _cooldown[key] = Time.time + delay;
            return true;
        }

        void HapticFeedback(float k)
        {
            if (Hand != null) { Hand.Ctrl.Haptic(0.2f + k * 0.8f, 0.04f + k * 0.06f); return; }
            if (_grab == null || _grab.Holders == 0 || VRRig.Instance == null) return;
            var rig = VRRig.Instance;
            if (rig.LeftHand.Held == _rb) rig.LeftHand.Ctrl.Haptic(0.2f + k * 0.8f, 0.05f + k * 0.07f);
            if (rig.RightHand.Held == _rb) rig.RightHand.Ctrl.Haptic(0.2f + k * 0.8f, 0.05f + k * 0.07f);
        }
    }
}
