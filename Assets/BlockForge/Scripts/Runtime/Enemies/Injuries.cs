using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Enemies
{
    /// <summary>
    /// Blessures réalistes (v0.30) :
    /// • os qui encaissent les coups puis se brisent (avant-bras, bras, tibia, fémur, côtes, crâne, nuque) : le membre pend,
    ///   se plie dans le mauvais sens, et l'os perce la peau si le coup est violent ;
    /// • os brisés à mains nues, en tordant la tête ou un membre qu'on tient ;
    /// • lame qui entame, puis tranche : chaque partie du corps demande une puissance différente ;
    /// • mort crédible : les genoux lâchent, le corps bascule, puis les derniers spasmes.
    /// </summary>
    public sealed partial class RagdollEnemy
    {
        // ───────────────────────── Os ─────────────────────────
        int _ribs; bool _skull, _neck; float _nextCough, _nextBuckle, _nextCreak;
        readonly float[] _strain = new float[2];
        /// <summary>Nombre d'os brisés (statistiques et vérifications automatiques).</summary>
        public int BrokenBones { get; private set; }
        public bool NeckBroken => _neck;
        public int BrokenRibs => _ribs; public bool SkullBroken => _skull;
        bool HasBones => !NoGore && Kind != EnemyKind.Golem && Kind != EnemyKind.Dummy;
        bool IsSkeleton => Spec != null && Spec.Skeleton;

        static bool Snapped(RagdollPart p) => p == null || p.Joint == null || p.Detached || p.Fracture > 0;
        bool ArmOk(bool right) => right ? !Snapped(_uArmR) && !Snapped(_lArmR) : !Snapped(_uArmL) && !Snapped(_lArmL);
        bool ThighBroken => _uLegL.Fracture > 0 || _uLegR.Fracture > 0;
        bool ShinL => _lLegL.Fracture > 0;
        bool ShinR => _lLegR.Fracture > 0;
        /// <summary>Fémur brisé ou deux tibias brisés : impossible de tenir debout.</summary>
        bool CantStand => ThighBroken || (ShinL && ShinR);

        /// <summary>Résistance d'un os (en dégâts contondants encaissés).</summary>
        float BoneStrength(RagdollPart p)
        {
            float s = _scale * _scale;
            if (p.IsHead) return 62f * s;
            if (p == _chest) return 34f * s;
            if (p == _lArmL || p == _lArmR) return 24f * s;
            if (p == _uArmL || p == _uArmR) return 34f * s;
            if (p == _lLegL || p == _lLegR) return 32f * s;
            return 52f * s;
        }

        /// <summary>
        /// Un coup atteint l'os. Les chocs s'accumulent : d'abord il se fêle (craquement sourd), puis il casse net.
        /// Une lame abîme moins l'os qu'une masse, sauf si elle arrive très fort.
        /// </summary>
        public bool BoneHit(RagdollPart part, Vector3 point, Vector3 vel, float dmg, bool sharp)
        {
            if (!Settings.BreakBones || part == null || part.Detached || !HasBones || dmg < 9f || part == _pelvis) return false;
            part.BoneHurt += (dmg - 7f) * (sharp ? 0.3f : 1f);
            float need = BoneStrength(part);
            if (IsSkeleton)
            {
                // Un squelette n'a rien pour tenir ses os : ils se déboîtent
                if (part.BoneHurt < need * 0.9f || !part.CanSever) return false;
                Sfx.Play("combat/bone_snap", point, 0.9f, Random.Range(1.1f, 1.25f));
                Sever(part); BrokenBones++;
                part.Body.AddForceAtPosition(Vector3.ClampMagnitude(vel, 12f) * part.Body.mass, point, ForceMode.Impulse);
                return true;
            }
            if (part == _chest)
            {
                bool any = false;
                while (part.BoneHurt > need && _ribs < 6) { part.BoneHurt -= need * 0.75f; BreakRib(point, vel); any = true; }
                return any;
            }
            if (part.IsHead)
            {
                // Choc de côté ou par en dessous très violent : la nuque cède
                if (!sharp && dmg > 62f && Alive && Random.value < 0.35f) { SnapNeck(point); return true; }
                if (_skull || part.BoneHurt < need) return false;
                CrackSkull(point, vel);
                return true;
            }
            if (part.Fracture > 0) { if (dmg > 24f && Time.time > _nextCreak) { _nextCreak = Time.time + 0.3f; Sfx.Play("combat/bone_crunch", point, 0.7f, Random.Range(0.95f, 1.1f)); Scream(); } return false; }
            if (part.BoneHurt < need)
            {
                if (part.BoneHurt > need * 0.6f && !part.Cracked) { part.Cracked = true; Sfx.Play("combat/bone_crack", point, 0.45f, Random.Range(1.15f, 1.3f)); }
                return false;
            }
            BreakLimb(part, point, vel, !sharp && dmg > need * 1.05f || Random.value < 0.3f);
            return true;
        }

        /// <summary>Casse l'os d'un membre : il ne répond plus et pend. open : fracture ouverte (l'os sort).</summary>
        public void BreakLimb(RagdollPart p, Vector3 point, Vector3 vel, bool open)
        {
            if (p == null || p.Detached || p.Fracture > 0 || !HasBones || p.IsHead || p == _chest || p == _pelvis) return;
            bool thigh = p == _uLegL || p == _uLegR, shin = p == _lLegL || p == _lLegR, arm = !thigh && !shin;
            p.Fracture = open ? 2 : 1; BrokenBones++;
            Loosen(p, shin || p == _lArmL || p == _lArmR ? 65f : 40f);
            SetDrives(_spring, _damper);
            Sfx.Play("combat/bone_snap", point, 1f, Random.Range(0.92f, 1.08f) * (arm ? 1.06f : 0.9f));
            if (open) { Sfx.Play("combat/bone_crunch", point, 0.85f, Random.Range(0.9f, 1.05f)); ArenaCrowd.Gasp(); }
            var n = (point - p.Body.worldCenterOfMass); n = n.sqrMagnitude > 1e-5f ? n.normalized : p.transform.forward;
            if (open && GoreOn) Gore.OpenFracture(p.transform, point, n, p.transform.up * (Random.value < 0.5f ? 1f : -1f), p.Thick * 0.13f, this);
            else Gore.Hematoma(p.transform, point, n, 0.12f * _scale, 1f);
            // Le membre part d'un coup dans le mauvais sens
            p.Body.AddTorque(Vector3.Cross(n, Vector3.ClampMagnitude(vel, 10f)) * 2.5f, ForceMode.VelocityChange);
            p.Flinch = 1f; _pain = 1f;
            if (!Alive) return;
            Stats.Bones++;
            _nextScream = 0f; Scream();
            ApplyDamage(arm ? 8f : 14f, arm ? 0.45f : 1.8f, !GoreSurvive);
            if (!Alive) return;
            if (arm)
            {
                if (p == _uArmR || p == _lArmR) DropHeld();
                _attackT = -1f;
                // L'autre main vient tenir le bras cassé
                bool right = p == _uArmR || p == _lArmR;
                if (ArmOk(!right)) { _clutchArm = right ? _uArmL : _uArmR; _clutchPart = p; _clutchLocal = p.transform.InverseTransformPoint(point); _clutchUntil = Time.time + 7f; }
            }
            else _limp = 1f;
            if (!IsHostile && VRRig.Instance != null) Scare(VRRig.Instance.Head.position, 12f);
        }

        void BreakRib(Vector3 point, Vector3 vel)
        {
            _ribs++; BrokenBones++;
            Sfx.Play("combat/rib_crack", point, 0.95f, Random.Range(0.92f, 1.08f));
            _doubleOverUntil = Time.time + 1.6f; _pain = Mathf.Max(_pain, 0.8f); _nextCough = Time.time + Random.Range(0.9f, 1.8f);
            if (!Alive) return;
            Stats.Bones++;
            ApplyDamage(6f, _ribs >= 3 ? 1.4f : 0.7f, !GoreSurvive);
        }

        void CrackSkull(Vector3 point, Vector3 vel)
        {
            _skull = true; BrokenBones++; _head.Cracked = true;
            Sfx.Play("combat/bone_snap", point, 1f, 0.78f);
            var n = (point - _head.transform.position).normalized;
            Gore.Hematoma(_head.transform, point, n, 0.13f * _scale, 1f);
            if (Settings.BloodOn && Bleeds)
            {
                Gore.Wound(_head.transform, point, n, Random.onUnitSphere, 0.07f * _scale, true);
                Gore.Stump(_head.transform, point, n, 0.35f, 0f, 14f, true, this, 0.25f);
            }
            if (!Alive) return;
            Stats.Bones++;
            Face?.Show(Expression.Dead, 6f);
            ApplyDamage(18f, Random.Range(4.5f, 7f), true);
        }

        /// <summary>Nuque brisée : la tête n'est plus tenue, le corps s'éteint d'un coup.</summary>
        public void SnapNeck(Vector3 point)
        {
            if (_head == null || _head.Detached || _neck || !HasBones) return;
            _neck = true; BrokenBones++; _head.Fracture = 1;
            Loosen(_head, 45f);
            Sfx.Play("combat/neck_snap", _head.transform.position, 1f, Random.Range(0.96f, 1.04f));
            if (IsSkeleton) { Sever(_head); return; }
            Stats.Bones++; Achievements.Set("neck", 1); ArenaCrowd.Gasp();
            if (Alive) Die();
        }

        /// <summary>L'articulation dépasse sa butée naturelle (coude ou genou à l'envers).</summary>
        static void Loosen(RagdollPart p, float extra)
        {
            var j = p.Joint; if (j == null) return;
            j.lowAngularXLimit = new SoftJointLimit { limit = Mathf.Max(-176f, j.lowAngularXLimit.limit - extra) };
            j.highAngularXLimit = new SoftJointLimit { limit = Mathf.Min(176f, j.highAngularXLimit.limit + extra) };
            j.angularYLimit = new SoftJointLimit { limit = Mathf.Min(176f, j.angularYLimit.limit + extra * 0.7f) };
            j.angularZLimit = new SoftJointLimit { limit = Mathf.Min(176f, j.angularZLimit.limit + extra * 0.7f) };
        }

        /// <summary>
        /// Torsion à mains nues : quand la main du joueur force bien au-delà de ce que l'articulation accepte, la manette
        /// vibre de plus en plus, l'os craque, puis il cède.
        /// </summary>
        void GripStrain(VRRig rig, float dt)
        {
            if (rig == null || !Settings.BreakBones || !HasBones) return;
            for (int i = 0; i < 2; i++)
            {
                var h = i == 0 ? rig.LeftHand : rig.RightHand; RagdollPart p = null;
                if (h != null && h.Held != null) foreach (var q in _parts) if (q != null && q.Body == h.Held) { p = q; break; }
                if (p == null || p.Joint == null || p.Detached || p.Fracture > 0 || p == _chest || p == _pelvis) { _strain[i] = 0f; continue; }
                float lag = Quaternion.Angle(h.TargetRotation, h.Body.rotation);
                float need = p.IsHead ? 40f : p == _lArmL || p == _lArmR || p == _lLegL || p == _lLegR ? 44f : 58f;
                float before = _strain[i];
                if (lag > need) _strain[i] += (lag - need) / 40f * 5.5f * Powers.StrengthMult * dt; else _strain[i] = Mathf.Max(0f, _strain[i] - dt * 1.6f);
                if (_strain[i] > 0.08f) h.Ctrl.Haptic(0.15f + 0.6f * Mathf.Clamp01(_strain[i]), 0.03f);
                if (before < 0.4f && _strain[i] >= 0.4f) { Sfx.Play("combat/joint_creak", p.transform.position, 0.8f, Random.Range(0.95f, 1.08f)); _pain = 1f; if (Alive) { _nextScream = Mathf.Min(_nextScream, Time.time); Scream(); } }
                if (_strain[i] < 1f) continue;
                _strain[i] = 0f; h.Ctrl.Haptic(1f, 0.16f);
                var at = p.transform.position + p.transform.up * (p.IsHead ? -0.1f : 0.02f) * _scale;
                if (p.IsHead) SnapNeck(at);
                else BreakLimb(p, at, h.WorldVelocity, Random.value < 0.35f);
            }
        }

        /// <summary>Suites des fractures : toux, sang aux lèvres, jambe qui lâche sous le poids.</summary>
        void InjuryStep(float dt)
        {
            if (_ribs >= 2 && Time.time > _nextCough && _head != null && !_head.Detached)
            {
                _nextCough = Time.time + Random.Range(3.5f, 7f);
                Sfx.Play(Female ? "voices/female_cough" : "voices/male_cough", _head.transform.position, 0.8f, Random.Range(0.94f, 1.06f));
                _doubleOverUntil = Mathf.Max(_doubleOverUntil, Time.time + 0.7f);
                // Poumon perforé : il crache du sang et se vide lentement
                if (_ribs >= 3 && GoreOn) { Gore.Spray(MouthPosition, _head.transform.forward + Vector3.down * 0.3f, 0.35f, 1.9f); Bleed(3f); }
            }
            if ((ShinL || ShinR) && !Crawling)
            {
                _limp = 1f;
                // Le tibia cassé ne porte pas : il s'écroule en voulant marcher, puis se relève sur l'autre jambe
                if (_moveSpeed > 0.15f * _scale && Time.time > _nextBuckle)
                {
                    if (_nextBuckle > 0f) { Stun(1.1f); Sfx.Play("combat/bone_crunch", (ShinL ? _lLegL : _lLegR).transform.position, 0.5f, 1.1f); Scream(); }
                    _nextBuckle = Time.time + Random.Range(5f, 9f);
                }
            }
        }

        float _nextRun;
        /// <summary>Renversé par un véhicule : projeté, et les jambes cassent à grande vitesse.</summary>
        public bool RunOver(RagdollPart part, Vector3 vel, float speed)
        {
            if (Time.time < _nextRun) return false; _nextRun = Time.time + 0.8f;
            float dmg = Mathf.Clamp((speed - 5f) * 2.4f, 4f, 70f); var at = part.transform.position;
            TakeHit(part, dmg, false, vel * 6f, at); Sfx.Play(dmg > 30f ? "combat/punch_heavy" : "combat/punch_body", at, 0.9f, 0.8f);
            foreach (var p in _parts) if (p != null && !p.Detached && !p.Body.isKinematic) p.Body.AddForce((vel * 0.45f + Vector3.up * Mathf.Min(5f, speed * 0.22f)), ForceMode.VelocityChange);
            if (Alive) Stun(Mathf.Clamp(speed * 0.1f, 1f, 3f));
            if (speed > 15f) { BoneHit(Random.value < 0.5f ? _lLegL : _lLegR, at, vel, dmg, false); if (speed > 24f) BoneHit(_chest, at, vel, dmg, false); }
            return true;
        }

        // ───────────────────────── Lames ─────────────────────────
        /// <summary>Force de coupe nécessaire pour trancher net (à peu près la vitesse de la lame d'une épée, en m/s). Une entaille déjà ouverte facilite la suite.</summary>
        public float CutNeed(RagdollPart p)
        {
            float s = _scale * _scale;
            float need = p.IsHead ? 5.3f : p == _lArmL || p == _lArmR ? 4.4f : p == _uArmL || p == _uArmR ? 5.3f : p == _lLegL || p == _lLegR ? 5.6f : p == _uLegL || p == _uLegR ? 7.4f : 9.5f;
            if (p.Fracture > 0) need *= 0.7f;
            if (IsSkeleton) need *= 0.6f;
            return need * s * (1f - 0.75f * p.CutDepth);
        }

        /// <summary>La lame s'arrête dans la chair ou dans l'os : la plaie s'ouvre, le prochain coup ira plus loin.</summary>
        public void DeepCut(RagdollPart p, Vector3 point, Vector3 vel, float ratio)
        {
            if (p == null || p.Detached || NoGore) return;
            p.CutDepth = Mathf.Min(0.95f, p.CutDepth + 0.18f + 0.5f * Mathf.Clamp01(ratio));
            if (ratio > 0.45f) Sfx.Play("combat/blade_deep", point, Mathf.Clamp01(0.4f + ratio * 0.5f), Random.Range(0.94f, 1.07f));
            bool limb = p != _chest && p != _pelvis && !p.IsHead;
            if (limb && p.CutDepth > 0.6f && Bleeds)
            {
                // Tendons tranchés : le membre ne répond presque plus
                p.Muscle = Mathf.Min(p.Muscle, 0.3f);
                if (p == _lArmR || p == _uArmR) DropHeld();
            }
        }

        // ───────────────────────── Mort ─────────────────────────
        float _tone = 1f, _lastKnock, _lastKnockT = -10f, _collapse, _spasmEnd, _nextSpasm, _spasmPower; Vector3 _lastPush; bool _limpDone = true, _limpDeath, _kneed;
        /// <summary>Le corps mort est encore à genoux, en train de s'effondrer.</summary>
        public bool Collapsing => !Alive && _deadTime > 0f && Time.time - _deadTime < _collapse;

        /// <summary>Choisit comment le corps tombe selon ce qui l'a tué.</summary>
        void BeginDeath()
        {
            bool headless = _head == null || _head.Detached || _head.Joint == null;
            bool legs = !_uLegL.Detached && !_uLegR.Detached && !_lLegL.Detached && !_lLegR.Detached && _uLegL.Joint != null && _uLegR.Joint != null && _lLegL.Joint != null && _lLegR.Joint != null
                        && !_uLegL.Stumped && !_uLegR.Stumped && !_lLegL.Stumped && !_lLegR.Stumped && !CantStand;
            bool whole = !_chest.Detached && _chest.Joint != null && !_limpDeath;
            bool standing = legs && whole && _rootInit && !Crawling && _rise >= 1f && _tone > 0.55f && !_airborne && !Swimming && !IsHeldByPlayer() && Kind != EnemyKind.Dummy && Kind != EnemyKind.Golem && !IsSkeleton;
            float knock = Time.time - _lastKnockT < 0.25f ? _lastKnock : 0f;
            _collapse = !standing || knock > 4.5f ? 0f
                      : headless ? Random.Range(1.3f, 2.1f)
                      : _neck ? 0.35f
                      : Blood <= 0f ? 2.2f : Random.Range(0.8f, 1.35f);
            if (headless && IsHostile) ArenaCrowd.Gasp();
            if (Kind != EnemyKind.Dummy) Witness(headless || _neck);
            _spasmPower = headless ? 1f : _neck ? 0.25f : 0.5f;
            _spasmEnd = Time.time + _collapse + (headless ? Random.Range(4f, 7f) : Random.Range(1.5f, 3.5f));
            if (Kind == EnemyKind.Dummy || Kind == EnemyKind.Golem || IsSkeleton) _spasmEnd = 0f;
            _limpDone = _collapse <= 0f; _kneed = false;
        }

        /// <summary>Après la mort : genoux qui cèdent, buste qui bascule, muscles qui se vident, puis spasmes de plus en plus faibles.</summary>
        void DeathStep(float dt)
        {
            float t = Time.time - _deadTime;
            if (!_limpDone)
            {
                if (t < _collapse && !IsHeldByPlayer())
                {
                    float u = t / _collapse, k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.55f)), fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.5f) / 0.5f));
                    float tr = Mathf.Sin(t * 41f) * 3.5f * (1f - fall) * _spasmPower;
                    var fwd = Quaternion.Euler(0f, _rootYaw, 0f) * Vector3.forward;
                    float side = _lastPush.sqrMagnitude > 0.01f && Vector3.Dot(_lastPush, fwd) < -0.2f ? -0.55f : 1f;
                    _strength = (1f - fall) * 0.6f;
                    _pelvis.TargetLocal = Quaternion.Euler(8f * k + 22f * fall * side, 0f, tr);
                    Pose(_uLegL, -22f * k + tr, 0f, -5f * k); Pose(_uLegR, -16f * k - tr, 0f, 5f * k);
                    Pose(_lLegL, 104f * k); Pose(_lLegR, 98f * k);
                    Pose(_chest, 6f * k + 34f * fall * side, tr, 0f);
                    Pose(_uArmL, -12f + tr * 2f, 0f, -9f); Pose(_uArmR, -12f - tr * 2f, 0f, 9f); Pose(_lArmL, -18f); Pose(_lArmR, -18f);
                    if (_head != null && !_head.Detached) Pose(_head, 26f * k * Mathf.Max(0f, side) - (side < 0f ? 20f * k : 0f));
                    SetDrives(_spring * (1f - fall) * 0.6f, _damper);
                    TrackPose(false, -0.40f * k * _scale, false, dt);
                    if (!_kneed && k > 0.9f) { _kneed = true; Sfx.Play("world/body_knees", _rootPos, 0.7f, Random.Range(0.94f, 1.06f)); FX.Dust(_rootPos + Vector3.up * 0.05f, new Color(0.6f, 0.55f, 0.48f), 6); }
                    return;
                }
                _limpDone = true; _strength = 0f; SetDrives(0f, 2f);
            }
            if (t > _collapse && Time.time < _spasmEnd && Time.time > _nextSpasm)
            {
                float left = Mathf.Clamp01((_spasmEnd - Time.time) / 5f) * _spasmPower;
                _nextSpasm = Time.time + Random.Range(0.05f, 0.3f) / Mathf.Max(0.25f, left);
                var p = _parts[Random.Range(0, _parts.Count)];
                if (p != null && p != _chest && p != _pelvis && p.Body != null && !p.Body.isKinematic) p.Body.AddTorque(Random.onUnitSphere * (2f + 8f * left), ForceMode.VelocityChange);
            }
        }

        /// <summary>Corps qui touche le sol (vivant assommé ou mort) : bruit sourd selon le poids.</summary>
        float _nextThud;
        internal void Thud(RagdollPart p, Vector3 point, float speed)
        {
            if (speed < 1.7f || Time.time < _nextThud || (p != _chest && p != _pelvis && !p.IsHead) || _strength > 0.5f) return;
            _nextThud = Time.time + 0.5f;
            Sfx.Play(IsSkeleton ? "combat/gore_bone" : "world/body_fall", point, Mathf.Clamp(speed / 7f, 0.25f, 0.9f), Random.Range(0.92f, 1.08f) / Mathf.Max(0.7f, Mathf.Sqrt(_scale)));
        }

        // ───────────────────────── Moral ─────────────────────────
        bool _gaveUp; float _gaveUpAt, _kneel;
        /// <summary>Il a jeté son arme et demande grâce.</summary>
        public bool Surrendered => _gaveUp;
        static readonly string[] Mercy = { "Pitié ! Je me rends !", "Arrête, je me rends !", "Ne me tue pas !", "J'abandonne, tu as gagné !", "Laisse-moi partir, s'il te plaît !" };

        /// <summary>Une mort (surtout une décapitation) ébranle ceux qui la voient : les civils fuient, les bandits peuvent paniquer ou se rendre.</summary>
        void Witness(bool horrible)
        {
            var at = _chest.transform.position; int friends = 0; foreach (var o in All) if (o != null && o != this && o.Alive && o.MeleeFighter && o.IsHostile && !o._gaveUp) friends++;
            foreach (var o in All)
            {
                if (o == null || o == this || !o.Alive || o.Spec == null || o.IsSkeleton || o._chest == null) continue; if ((o._chest.transform.position - at).sqrMagnitude > 11f * 11f) continue;
                if (!o.IsHostile) { if (o.Faction != Faction.Ally) o.Scare(at, horrible ? 9f : 5f); continue; }
                if (!o.MeleeFighter || !IsHostile || o._maxLife <= 0f) continue; float weak = 1f - Mathf.Clamp01(o.Health / o._maxLife); float p = (horrible ? 0.28f : 0.08f) + weak * 0.35f + (friends <= 1 ? 0.15f : 0f);
                if (Random.value < p * 0.45f) o.Surrender(); else if (Random.value < p) o.Terrify(at, Random.Range(3f, 6f));
            }
        }
        float _maxLife;

        /// <summary>Un combattant prend peur : il recule en courant quelques secondes, puis revient.</summary>
        public void Terrify(Vector3 from, float seconds)
        {
            if (!Alive || _gaveUp) return; _fearUntil = Mathf.Max(_fearUntil, Time.time + seconds); _fearFrom = from; _engageUntil = 0f; _restUntil = Time.time + seconds + 1f; _attackT = -1f;
            Face?.Show(Expression.Fear, seconds); if (_head != null && !_head.Detached) Sfx.Play(VoiceKey(false), _head.transform.position, 0.8f, Random.Range(1.05f, 1.2f));
        }

        /// <summary>Il jette son arme, tombe à genoux et lève les mains. Si on le laisse tranquille, il s'enfuit pour de bon.</summary>
        public void Surrender()
        {
            if (!Alive || _gaveUp || !MeleeFighter || Crawling || Swimming) return; _gaveUp = true; _gaveUpAt = Time.time; DropHeld(); _attackT = -1f; _fearUntil = 0f; _engageUntil = 0f; Faction = Faction.Villager; _targetChar = null; _targetAnimal = null;
            Say(Mercy[Random.Range(0, Mercy.Length)]); _nextTalk = Time.time + 999f; Face?.Show(Expression.Fear, 30f); ArenaCrowd.Applaud(); SurvivalMode.OnKill(); ArenaCrowd.Judge(this);
        }

        /// <summary>Verdict du public : on le laisse partir tout de suite.</summary>
        public void Pardon() { if (_gaveUp && Alive) _gaveUpAt = Time.time - 20f; }
        /// <summary>Verdict du public : il ramasse une arme et reprend le duel, requinqué.</summary>
        public void FightAgain()
        {
            if (!_gaveUp || !Alive) return; _gaveUp = false; Faction = Faction.Bandit; _fearUntil = 0f; HealBy(45f); EquipHeld(Random.value < 0.5f ? Items.ItemKind.RSword : Items.ItemKind.RAxe); _hitDamage = Mathf.Max(_hitDamage, 14f); _nextTalk = Time.time; Say(Random.value < 0.5f ? "Alors on se bat !" : "Tu vas le regretter !"); Face?.Show(Expression.Angry, 4f); _noFar = Time.time + 20f;
        }
        public void KeepKneeling() { if (_gaveUp) _gaveUpAt = Time.time; }

        /// <summary>À genoux, mains en l'air, il tremble.</summary>
        void SurrenderStep(VRRig rig, float dt)
        {
            bool down = Time.time - _gaveUpAt < 14f && !Panicking; _kneel = Mathf.MoveTowards(_kneel, down ? 1f : 0f, dt * 1.8f);
            if (!down && !Panicking) { Achievements.Add("mercy"); Scare(rig != null ? rig.Head.position : _rootPos, 60f); _gaveUpAt = -99f; }
            if (_kneel <= 0.01f) return; float k = Mathf.SmoothStep(0f, 1f, _kneel), tr = Mathf.Sin(Time.time * 23f) * 1.8f;
            Pose(_uLegL, -14f * k, 0f, -5f * k); Pose(_uLegR, -10f * k, 0f, 5f * k); Pose(_lLegL, 100f * k); Pose(_lLegR, 96f * k); Pose(_chest, 8f * k + tr * 0.5f); Pose(_head, 12f * k + tr);
            if (ArmOk(false)) { Pose(_uArmL, -152f * k + tr, 0f, -18f * k); Pose(_lArmL, -38f * k); } if (ArmOk(true)) { Pose(_uArmR, -152f * k - tr, 0f, 18f * k); Pose(_lArmR, -38f * k); }
        }

        // ───────────────────────── Personnages lointains ─────────────────────────
        bool _far; int _farTick; float _noFar;
        /// <summary>Animé sans simulation physique (il est loin et il ne se passe rien).</summary>
        public bool FarMode => _far;

        /// <summary>
        /// Au-delà de 26 m, un personnage tranquille n'a pas besoin de ses dix corps articulés : il est simplement animé, quatre fois
        /// moins souvent. Le moindre choc, ou l'approche du joueur, lui rend sa vraie physique.
        /// </summary>
        bool FarStep()
        {
            var rig = VRRig.Instance; if (rig == null || Kind == EnemyKind.Dummy) return false; float d = (rig.Head.position - _chest.transform.position).sqrMagnitude;
            bool calm = Time.time > _noFar && Time.time - SpawnTime > 3.5f && Time.time > _stunUntil && _strength > 0.97f && _rise >= 1f && !Crawling && !Swimming && !Frozen && !Panicking && _targetChar == null && _targetAnimal == null && _attackT < 0f && !IsHeldByPlayer() && (Spec == null || Spec.Model == null);
            bool want = calm && d > (_far ? 22f * 22f : 26f * 26f); if (want == _far) return _far;
            if (!want) { WakeFar(); return false; }
            _far = true; foreach (var p in _parts) if (p != null && p.Body != null && !p.Detached) p.Body.isKinematic = true; return true;
        }

        void WakeFar()
        {
            _noFar = Time.time + 5f; if (!_far) return; _far = false; foreach (var p in _parts) if (p != null && p.Body != null) { p.Body.isKinematic = false; p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
        }

        // ───────────────────────── Duel ─────────────────────────
        float _dodgeUntil, _engageUntil, _restUntil, _openUntil; Vector3 _dodgeDir; int _attackStyle, _attacksLeft; float _gaitSign = 1f, _circleSide;
        /// <summary>Il vient d'être paré : sa garde est ouverte, les coups portent plus fort.</summary>
        public bool Exposed => Time.time < _openUntil;
        bool MeleeFighter => Spec != null && !Spec.Ranged && !Spec.Mage && !Spec.Gunner && !IsSkeleton;

        /// <summary>
        /// Les combattants ne se jettent pas tous en même temps : deux au plus engagent le joueur, les autres tournent autour
        /// en attendant une ouverture. Après quelques coups, celui qui attaquait souffle et cède sa place.
        /// </summary>
        void DuelGoal(VRRig rig, ref Vector3 target, ref float stopDist, ref float speedMul, bool aggressive)
        {
            if (_gaveUp) { if (!Panicking) { target = _rootPos; stopDist = 99f; } return; }
            if (!aggressive || rig == null || !IsHostile || _targetChar != null || _targetAnimal != null || !MeleeFighter || Panicking) return;
            var pl = rig.Head.position; var to = _rootPos - pl; to.y = 0f; float d = to.magnitude;
            if (d > 4.2f * _scale || d < 0.05f) return;
            if (Time.time > _engageUntil)
            {
                int busy = 0; foreach (var o in All) if (o != null && o != this && o.Alive && Time.time < o._engageUntil) busy++;
                if (busy < 2 && Time.time > _restUntil) { _engageUntil = Time.time + 4f; _attacksLeft = Random.Range(2, 5); }
            }
            if (Time.time < _engageUntil) return;
            if (_circleSide == 0f || Random.value < Time.fixedDeltaTime * 0.25f) _circleSide = Random.value < 0.5f ? 1f : -1f;
            var off = Quaternion.Euler(0f, 38f * _circleSide, 0f) * (to / d) * (2.7f * _scale);
            target = new Vector3(pl.x + off.x, target.y, pl.z + off.z); stopDist = 0.25f; speedMul *= 0.62f;
        }

        void AttackDone() { if (--_attacksLeft <= 0) { _engageUntil = 0f; _restUntil = Time.time + Random.Range(1.6f, 3.2f); } }

        /// <summary>Parade : l'arme (ou le bouclier) du joueur rencontre l'arme de l'adversaire pendant son attaque.</summary>
        void ParryStep(VRRig rig)
        {
            if (rig == null || _attackT < 0.12f || _attackHitDone || Spec == null || Spec.Ranged || Spec.Mage || Spec.Gunner) return;
            var arm = _attackStyle == 3 ? _lArmL : _lArmR; if (arm == null || arm.Detached) return;
            var a = arm.transform.position - arm.transform.up * 0.12f * _scale; var b = a - arm.transform.up * (_heldVis != null ? 0.6f : 0.12f) * _scale;
            foreach (var h in new[] { rig.LeftHand, rig.RightHand })
            {
                if (h == null || h.Held == null) continue;
                var dealer = h.Held.GetComponent<Items.ImpactDealer>(); if (dealer == null) continue;
                foreach (var c in h.Held.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger || (c is MeshCollider mc && !mc.convex)) continue;
                    var q = c.ClosestPoint(Vector3.Lerp(a, b, 0.5f)); var ab = b - a; var s = a + ab * Mathf.Clamp01(Vector3.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                    if ((q - s).sqrMagnitude > 0.18f * 0.18f) continue;
                    Parried(rig, h, dealer, q, arm); return;
                }
            }
        }

        /// <summary>
        /// Au moment de l'impact : l'arme tenue entre le bras de l'adversaire et la poitrine (ou la tête) du joueur bloque le coup,
        /// même si les deux armes ne se sont pas touchées exactement au bon instant.
        /// </summary>
        bool Guarded(VRRig rig)
        {
            if (rig == null || Spec == null || Spec.Ranged || Spec.Mage || Spec.Gunner) return false;
            var arm = _attackStyle == 3 ? _lArmL : _lArmR; if (arm == null || arm.Detached) return false;
            var a = arm.transform.position - arm.transform.up * 0.2f * _scale;
            foreach (var h in new[] { rig.LeftHand, rig.RightHand })
            {
                if (h == null || h.Held == null) continue; var dealer = h.Held.GetComponent<Items.ImpactDealer>(); if (dealer == null) continue;
                foreach (var c in h.Held.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger || (c is MeshCollider mc && !mc.convex)) continue;
                    foreach (float drop in new[] { 0.35f, 0.05f })
                    {
                        var ab = rig.Head.position + Vector3.down * drop - a;
                        foreach (float k in new[] { 0.3f, 0.5f, 0.7f })
                        {
                            var q = c.ClosestPoint(a + ab * k); float u = Mathf.Clamp(Vector3.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude), 0.05f, 0.9f);
                            if ((q - (a + ab * u)).sqrMagnitude < 0.2f * 0.2f) { Parried(rig, h, dealer, q, arm); return true; }
                        }
                    }
                }
            }
            return false;
        }

        void Parried(VRRig rig, PhysicsHand h, Items.ImpactDealer dealer, Vector3 q, RagdollPart arm)
        {
            _attackT = -1f; _attackHitDone = true; _openUntil = Time.time + 1.3f; _nextAttack = Time.time + Random.Range(1.5f, 2.2f); AttackDone();
            _stunUntil = Mathf.Max(_stunUntil, Time.time + 0.55f); _stunFloor = 0.5f; _strength = Mathf.Min(_strength, 0.55f);
            var away = _rootPos - rig.Head.position; away.y = 0f; Stagger(away, 1.2f); arm.Flinch = 1f;
            bool metal = dealer.Metal && _heldVis != null;
            Sfx.Play(metal ? "combat/parry" : "combat/punch_heavy", q, 1f, Random.Range(0.96f, 1.05f));
            if (metal) { FX.Sparks(q, 18); FX.Glow(q, new Color(1f, 0.8f, 0.45f), 0.5f, 0.09f); }
            h.Ctrl.Haptic(0.9f, 0.09f); Achievements.Add("parade"); Parries++; ArenaCrowd.Applaud();
        }
        /// <summary>Nombre d'attaques parées par le joueur (vérifications automatiques).</summary>
        public static int Parries;

        /// <summary>Une attaque du joueur arrive : parfois, il recule d'un bond au lieu de bloquer.</summary>
        bool TryDodge(Vector3 from)
        {
            if (Crawling || _limp > 0.3f || Random.value > 0.3f) return false;
            var away = _rootPos - from; away.y = 0f; if (away.sqrMagnitude < 0.01f) return false;
            _dodgeDir = Quaternion.Euler(0f, Random.Range(-45f, 45f), 0f) * away.normalized; _dodgeUntil = Time.time + 0.38f;
            Sfx.Play("combat/swish_light", _chest.transform.position, 0.25f, 0.7f);
            return true;
        }

        // ── Attaques : préparation visible, frappe, retour ──
        const float Windup = 0.36f, Strike = 0.52f, Recover = 0.95f;
        /// <summary>Attaque au corps à corps : coup de haut en bas, coup latéral, estoc, ou main gauche si le bras droit est cassé.</summary>
        void AttackPose(float dt)
        {
            _attackT += dt;
            bool left = _attackStyle == 3; var up = left ? _uArmL : _uArmR; var lo = left ? _lArmL : _lArmR; float sd = left ? -1f : 1f;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_attackT / Windup)), k = Mathf.Clamp01((_attackT - Windup) / (Strike - Windup)), r = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_attackT - Strike) / (Recover - Strike)));
            k = 1f - (1f - k) * (1f - k);
            float A(float rest, float wind, float hit) => Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(rest, wind, w), hit, k), rest, r);
            float twist;
            switch (_attackStyle)
            {
                case 1:   // latéral : bras armé sur le côté, puis balayage devant la poitrine
                    Pose(up, A(-35f, -80f, -85f), A(0f, 62f, -58f) * sd, A(10f, 30f, 0f) * sd); Pose(lo, A(-60f, -70f, -12f)); twist = A(0f, 32f, -34f) * sd; break;
                case 2:   // estoc : coude en arrière, puis bras tendu
                    Pose(up, A(-35f, 28f, -84f), 0f, A(10f, 14f, 2f) * sd); Pose(lo, A(-60f, -112f, -4f)); twist = A(0f, 24f, -22f) * sd; break;
                default:  // de haut en bas
                    Pose(up, A(-35f, -172f, -42f), 0f, 10f * sd); Pose(lo, A(-60f, -62f, 0f)); twist = A(0f, 14f, -16f) * sd; break;
            }
            if (_attackStyle != 3 && ArmOk(false)) { Pose(_uArmL, A(-20f, -55f, 15f), 0f, -14f); Pose(_lArmL, A(-15f, -70f, -30f)); }
            var tl = _chest.TargetLocal.eulerAngles; float lean = Mathf.DeltaAngle(0f, tl.x);
            Pose(_chest, lean + A(0f, -7f, 15f), twist, 0f);
            if (_attackT > Windup + 0.07f && !_attackHitDone) { _attackHitDone = true; HitTargetNpc(); AttackDone(); }
            if (_attackT > Recover) _attackT = -1f;
        }
    }
}
