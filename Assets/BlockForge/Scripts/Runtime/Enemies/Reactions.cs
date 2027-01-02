using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Enemies
{
    /// <summary>
    /// Réactions physiques et comportementales des personnages (v0.26) :
    /// pas de rattrapage quand on les bouscule (bras qui moulinent), garde levée devant un coup,
    /// panique et fuite des civils (coups, tirs, explosions), bras tendus pour amortir une chute,
    /// convulsions de douleur au sol, nage (brasse, tête hors de l'eau).
    /// </summary>
    public sealed partial class RagdollEnemy
    {
        float _fearUntil, _staggerUntil, _reflexGuardUntil, _nextReflexGuard, _swimPhase, _writheT, _lastAlarmScream;
        Vector3 _fearFrom, _staggerDir;
        float _limp;   // jambe blessée : il boite (0..1)
        public bool Swimming { get; private set; }
        /// <summary>Mode Live : boss renforcé.</summary>
        public void SetHealth(float h) { if (Alive) Health = Mathf.Max(1f, h); }
        public bool Panicking => Time.time < _fearUntil;
        public Vector3 HeadPosition => _head != null ? _head.transform.position : transform.position;

        /// <summary>Bruit violent (tir, explosion) : les civils proches paniquent et s'enfuient.</summary>
        public static void Alarm(Vector3 pos, float radius, float seconds)
        {
            foreach (var e in All)
            {
                if (e == null || !e.Alive || e.IsHostile || e.Kind == EnemyKind.Dummy || e._chest == null) continue;
                if ((e._chest.transform.position - pos).sqrMagnitude > radius * radius) continue;
                e.Scare(pos, seconds);
            }
        }

        public void Scare(Vector3 from, float seconds)
        {
            if (!Alive || IsHostile || Kind == EnemyKind.Dummy) return;
            bool was = Panicking;
            _fearUntil = Mathf.Max(_fearUntil, Time.time + seconds);
            _fearFrom = from;
            if (!was && Time.time > _lastAlarmScream && _head != null)
            {
                _lastAlarmScream = Time.time + 4f;
                Sfx.Play(VoiceKey(false), _head.transform.position, 0.8f, Random.Range(1.05f, 1.25f));
                Face?.Show(Expression.Fear, seconds);
            }
        }

        /// <summary>Bousculé sans tomber : il recule de quelques pas pour retrouver l'équilibre.</summary>
        void Stagger(Vector3 flatPush, float strength)
        {
            if (!Alive || Kind == EnemyKind.Dummy || flatPush.sqrMagnitude < 1e-4f) return;
            _staggerDir = flatPush.normalized;
            _staggerUntil = Time.time + Mathf.Clamp(0.35f + strength * 0.25f, 0.4f, 1.3f);
        }

        /// <summary>Coup à la jambe : boiterie durable, le pas de la jambe blessée raccourcit.</summary>
        void HurtLeg(RagdollPart part, float damage)
        {
            if (part == _uLegL || part == _lLegL || part == _uLegR || part == _lLegR)
                _limp = Mathf.Clamp01(_limp + damage / 35f);
        }

        /// <summary>Boiterie dans la démarche : la jambe blessée reste plus droite et le corps penche.</summary>
        void LimpPose()
        {
            if (_limp < 0.05f || Crawling) return;
            float k = Mathf.Sin(_walkPhase);
            Pose(_chest, 6f * _limp, 0f, k * 9f * _limp);
        }

        /// <summary>Cible de déplacement en cas de peur.</summary>
        void ReactGoal(ref Vector3 target, ref float stopDist, ref float speedMul, ref bool aggressive)
        {
            if (!Panicking) return;
            var me = _pelvis.transform.position;
            var away = me - _fearFrom; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle.normalized;
            // zigzag de panique
            away = Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.7f + GetInstanceID()) * 35f, 0f) * away.normalized;
            target = me + away * 6f; stopDist = 0.2f; speedMul = 2.1f; aggressive = false;
        }

        /// <summary>Direction imposée pendant un pas de rattrapage.</summary>
        void ReactSteer(ref Vector3 dir, ref float speedMul, ref bool turn)
        {
            if (Time.time < _dodgeUntil) { dir = _dodgeDir; speedMul = Mathf.Max(speedMul, 2.6f); turn = false; return; }
            if (ShinL || ShinR) speedMul *= 0.7f;
            if (_ribs > 0) speedMul *= 1f - 0.07f * _ribs;
            if (_limp > 0.02f) { speedMul *= 1f - 0.6f * _limp; _limp = Mathf.MoveTowards(_limp, 0f, Time.fixedDeltaTime * 0.01f); }
            if (Time.time < _staggerUntil)
            {
                dir = _staggerDir; speedMul = Mathf.Max(speedMul, 1.7f); turn = false;   // recule sans se retourner
            }
        }

        /// <summary>Gestes par-dessus l'animation : garde, moulinets, bras levés de panique, brasse.</summary>
        void ReactPose(VRRig rig, bool stunned, float dt)
        {
            if (_uArmL == null || _uArmR == null) return;
            float t = Time.time;
            // Garde : une main du joueur arrive vite vers lui
            if (rig != null && !stunned && !Crawling && Kind != EnemyKind.Zombie && Kind != EnemyKind.Dummy && _strength > 0.6f && t > _nextReflexGuard && _attackT < 0f)
            {
                foreach (var h in new[] { rig.LeftHand, rig.RightHand })
                {
                    if (h == null) continue;
                    var hv = h.WorldVelocity;
                    var to = _head.transform.position - h.transform.position;
                    float d = to.magnitude;
                    if (d < 1.6f * _scale && hv.magnitude > 2.6f && Vector3.Dot(hv.normalized, to / Mathf.Max(0.01f, d)) > 0.55f)
                    {
                        _nextReflexGuard = t + 0.8f;
                        if (MeleeFighter && IsHostile && TryDodge(rig.Head.position)) break;
                        if (Random.value < (IsHostile ? 0.45f : 0.75f)) _reflexGuardUntil = t + 0.55f;
                        break;
                    }
                }
            }
            LimpPose();
            bool armsL = _uArmL.Joint != null && _lArmL.Joint != null, armsR = _uArmR.Joint != null && _lArmR.Joint != null;
            if (t < _reflexGuardUntil)
            {
                if (armsL) { Pose(_uArmL, -125f, 0f, 22f); Pose(_lArmL, -115f); }
                if (armsR) { Pose(_uArmR, -125f, 0f, -22f); Pose(_lArmR, -115f); }
                Pose(_head, 18f);          // menton rentré
            }
            else if (t < _staggerUntil)
            {
                float w = t * 15f;
                if (armsL) { Pose(_uArmL, -80f + Mathf.Sin(w) * 55f, 0f, -55f); Pose(_lArmL, -30f); }
                if (armsR) { Pose(_uArmR, -80f - Mathf.Sin(w) * 55f, 0f, 55f); Pose(_lArmR, -30f); }
            }
            else if (Panicking && Spec != null && !Spec.Armed)
            {
                float w = t * 9f + GetInstanceID();
                if (armsL) { Pose(_uArmL, -150f + Mathf.Sin(w) * 25f, 0f, -20f); Pose(_lArmL, -60f + Mathf.Sin(w * 1.3f) * 30f); }
                if (armsR) { Pose(_uArmR, -150f - Mathf.Sin(w) * 25f, 0f, 20f); Pose(_lArmR, -60f - Mathf.Sin(w * 1.3f) * 30f); }
            }
        }

        /// <summary>Physique « réflexe » quand il est au sol ou dans l'eau (muscles relâchés).</summary>
        void ReactPhysics(bool resync, float dt)
        {
            var w = VoxelWorld.Instance;
            // Nage : poitrine dans l'eau
            bool chestIn = w != null && w.IsWater(_chest.transform.position) && w.IsWater(_pelvis.transform.position);
            if (chestIn != Swimming)
            {
                Swimming = chestIn;
                if (chestIn) { FX.Splash(_chest.transform.position); }
            }
            if (Swimming)
            {
                _swimPhase += dt * 4.2f;
                float sp = Mathf.Sin(_swimPhase), cp = Mathf.Cos(_swimPhase);
                // tête hors de l'eau : poussée vers le haut sur la tête et le buste
                bool headIn = w.IsWater(_head.transform.position + Vector3.up * 0.1f);
                _head.Body.AddForce(Vector3.up * (headIn ? 26f : 7f), ForceMode.Acceleration);
                _chest.Body.AddForce(Vector3.up * (headIn ? 14f : 5f), ForceMode.Acceleration);
                // nage vers la cible (ou loin du danger)
                var fwd = Quaternion.Euler(0f, _rootYaw, 0f) * Vector3.forward;
                _chest.Body.AddForce(fwd * (2.2f + Mathf.Max(0f, sp) * 2.5f), ForceMode.Acceleration);
                _chest.Body.MoveRotation(Quaternion.Slerp(_chest.Body.rotation, Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(35f, 0f, 0f), 4f * dt));
                // brasse : mains en cercle devant, jambes en ciseaux
                Paddle(_lArmL, fwd, sp, cp, -1f);
                Paddle(_lArmR, fwd, sp, cp, 1f);
                if (_lLegL.Joint != null) _lLegL.Body.AddForce(Vector3.up * sp * 25f, ForceMode.Acceleration);
                if (_lLegR.Joint != null) _lLegR.Body.AddForce(Vector3.up * -sp * 25f, ForceMode.Acceleration);
                if (Random.value < dt * 0.8f) FX.Splash(_head.transform.position + fwd * 0.3f);
                return;
            }
            // Attrapé par le joueur : il se débat (bras et jambes), crie, et panique s'il est civil
            if (IsHeldByPlayer())
            {
                GripStrain(VRRig.Instance, dt);
                if (!Alive) return;
                _writheT += dt * 7f;
                foreach (var limb in new[] { _lArmL, _lArmR, _lLegL, _lLegR })
                    if (limb != null && limb.Joint != null)
                        limb.Body.AddForce(new Vector3(Mathf.Sin(_writheT + limb.GetInstanceID()), Mathf.Cos(_writheT * 1.3f + limb.GetInstanceID()), Mathf.Sin(_writheT * 0.7f)) * 40f * Mathf.Max(0.3f, _strength), ForceMode.Acceleration);
                if (!IsHostile && VRRig.Instance != null) Scare(VRRig.Instance.Head.position, 6f);
                return;
            }
            if (!resync) return;
            // Chute : bras tendus vers le sol pour se protéger
            var pv = _chest.Body.linearVelocity;
            if (pv.y < -1.8f && _strength < 0.5f)
            {
                var brace = (new Vector3(pv.x, 0f, pv.z).normalized * 0.6f + Vector3.down) * 4f + pv;
                foreach (var hand in new[] { _lArmL, _lArmR })
                    if (hand != null && hand.Joint != null) hand.Body.linearVelocity = Vector3.Lerp(hand.Body.linearVelocity, brace, 0.25f);
                return;
            }
            // Douleur au sol : il se tord, plie les jambes, se tient le ventre
            if (_pain > 0.35f && pv.sqrMagnitude < 1f)
            {
                _writheT += dt * (1.5f + _pain * 2f);
                float k = Mathf.Sin(_writheT * 2.3f) * _pain;
                if (_lLegL.Joint != null) _lLegL.Body.AddForce((_chest.transform.position - _lLegL.transform.position).normalized * k * 30f, ForceMode.Acceleration);
                if (_lLegR.Joint != null) _lLegR.Body.AddForce((_chest.transform.position - _lLegR.transform.position).normalized * -k * 30f, ForceMode.Acceleration);
                _chest.Body.AddTorque(Vector3.up * Mathf.Sin(_writheT * 1.1f) * 6f * _pain, ForceMode.Acceleration);
            }
        }

        void Paddle(RagdollPart hand, Vector3 fwd, float sp, float cp, float side)
        {
            if (hand == null || hand.Joint == null) return;
            var right = Vector3.Cross(Vector3.up, fwd);
            var want = _chest.Body.linearVelocity + fwd * (cp * 2.2f) + right * (side * sp * 1.6f) + Vector3.down * (Mathf.Max(0f, sp) * 0.8f);
            hand.Body.linearVelocity = Vector3.Lerp(hand.Body.linearVelocity, want, 0.3f);
        }

    }
}
