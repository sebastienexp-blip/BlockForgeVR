using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Enemies
{
    /// <summary>
    /// Visage d'un modèle importé : anime ses propres os (mâchoire, paupières, yeux, coins des lèvres, sourcils)
    /// pour cligner, regarder le joueur, parler, mâcher et faire les expressions (joie, colère, douleur, peur, mort).
    /// Les rotations sont faites autour des axes de la tête (indépendant de l'orientation des os du fichier).
    /// </summary>
    public sealed class RigFace : FaceBase
    {
        Transform _head;
        Bone _jaw, _lidTL, _lidTR, _lidBL, _lidBR, _eyeL, _eyeR, _smileL, _smileR, _browL, _browR;
        float _open, _lid = 0.9f, _smile, _brow, _browIn;
        Expression _expr = Expression.Neutral, _base = Expression.Neutral;
        float _exprUntil, _nextBlink, _blinkT = -1f, _nextGaze, _talkUntil, _chewUntil;
        readonly float[] _swell = new float[2];
        Vector2 _gaze, _gazeT;
        bool _frozen;
        // Formes (blendshapes) du visage, pour les modèles dont les paupières / la bouche ne sont pas des os
        struct Shape { public SkinnedMeshRenderer R; public int I; }
        readonly System.Collections.Generic.List<Shape> _blinkL = new System.Collections.Generic.List<Shape>(), _blinkR = new System.Collections.Generic.List<Shape>(),
            _jawS = new System.Collections.Generic.List<Shape>(), _smileS = new System.Collections.Generic.List<Shape>();

        void FindShapes(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = r.sharedMesh;
                if (m == null) continue;
                for (int i = 0; i < m.blendShapeCount; i++)
                {
                    var n = m.GetBlendShapeName(i).ToLowerInvariant();
                    var s = new Shape { R = r, I = i };
                    if (n.Contains("blink") || (n.Contains("eye") && n.Contains("close")))
                    {
                        if (n.Contains("_r") || n.EndsWith("r") || n.Contains("right")) _blinkR.Add(s);
                        else if (n.Contains("_l") || n.EndsWith("l") || n.Contains("left")) _blinkL.Add(s);
                        else { _blinkL.Add(s); _blinkR.Add(s); }
                    }
                    else if (n.Contains("jaw_open") || n.Contains("mouth_open") || n.Contains("open_mouth") || n == "jawopen") _jawS.Add(s);
                    else if (n.Contains("smile")) _smileS.Add(s);
                }
            }
        }

        static void SetShapes(System.Collections.Generic.List<Shape> l, float w)
        {
            foreach (var s in l) if (s.R != null) s.R.SetBlendShapeWeight(s.I, Mathf.Clamp(w, 0f, 1f) * 100f);
        }

        /// <summary>Os animé : rotation et position de repos, axes de la tête exprimés dans son repère.</summary>
        sealed class Bone
        {
            public Transform T; public Quaternion Rot; public Vector3 Pos; public Vector3 Right, Up, Fwd, RightP, UpP;
            public void Set(float pitch, float yaw, Vector3 move)
            {
                if (T == null) return;
                T.localRotation = Rot * Quaternion.AngleAxis(pitch, Right) * Quaternion.AngleAxis(yaw, Up);
                T.localPosition = Pos + move;
            }
        }

        static Bone B(Transform head, Transform faceRoot, System.Func<string, bool> pred)
        {
            foreach (var t in faceRoot.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name.ToLowerInvariant();
                if (!pred(n)) continue;
                var b = new Bone { T = t, Rot = t.localRotation, Pos = t.localPosition };
                var inv = Quaternion.Inverse(t.rotation);
                b.Right = inv * head.right; b.Up = inv * head.up; b.Fwd = inv * head.forward;
                var pinv = t.parent != null ? Quaternion.Inverse(t.parent.rotation) : Quaternion.identity;
                b.RightP = pinv * head.right; b.UpP = pinv * head.up;
                return b;
            }
            return null;
        }

        static bool L(string n) => n.EndsWith(".l") || n.EndsWith("_l") || n.Contains("left");
        static bool Rt(string n) => n.EndsWith(".r") || n.EndsWith("_r") || n.Contains("right");

        public static RigFace Build(Transform headPart, Transform faceRoot)
        {
            var f = headPart.gameObject.AddComponent<RigFace>();
            f._head = headPart;
            f._jaw = B(headPart, faceRoot, n => n.Contains("jaw"));
            f._lidTL = B(headPart, faceRoot, n => n.Contains("eyelid_top") && !n.Contains("_0") && L(n)) ?? B(headPart, faceRoot, n => n.Contains("lid") && n.Contains("up") && L(n));
            f._lidTR = B(headPart, faceRoot, n => n.Contains("eyelid_top") && !n.Contains("_0") && Rt(n)) ?? B(headPart, faceRoot, n => n.Contains("lid") && n.Contains("up") && Rt(n));
            f._lidBL = B(headPart, faceRoot, n => n.Contains("eyelid_bot") && !n.Contains("_0") && L(n)) ?? B(headPart, faceRoot, n => n.Contains("lid") && n.Contains("low") && L(n));
            f._lidBR = B(headPart, faceRoot, n => n.Contains("eyelid_bot") && !n.Contains("_0") && Rt(n)) ?? B(headPart, faceRoot, n => n.Contains("lid") && n.Contains("low") && Rt(n));
            f._eyeL = B(headPart, faceRoot, n => (n == "c_eye.l" || n == "eye.l" || n.EndsWith("lefteye") || n == "eye_l"));
            f._eyeR = B(headPart, faceRoot, n => (n == "c_eye.r" || n == "eye.r" || n.EndsWith("righteye") || n == "eye_r"));
            f._smileL = B(headPart, faceRoot, n => n.Contains("lips_smile") && L(n));
            f._smileR = B(headPart, faceRoot, n => n.Contains("lips_smile") && Rt(n));
            f._browL = B(headPart, faceRoot, n => n.Contains("eyebrow_full") && L(n));
            f._browR = B(headPart, faceRoot, n => n.Contains("eyebrow_full") && Rt(n));
            f._nextBlink = Time.time + Random.Range(1f, 4f);
            f.FindShapes(headPart.parent != null ? headPart.parent : headPart);
            return f;
        }

        public override void SetBase(Expression e) { if (!_frozen) _base = e; }
        public override void Show(Expression e, float seconds) { if (_frozen) return; _expr = e; _exprUntil = Time.time + seconds; }
        public override void Talk(float seconds) { _talkUntil = Time.time + seconds; }
        public override void Chew(float seconds) { _chewUntil = Time.time + seconds; }

        Vector3 Local(Vector3 w) => _head.InverseTransformPoint(w);
        float HalfH => 0.12f;

        public override void Hit(Vector3 worldPoint, float dmg)
        {
            if (_frozen) return;
            Show(Expression.Pain, Mathf.Clamp(0.4f + dmg / 30f, 0.5f, 2f));
            var p = Local(worldPoint);
            if (p.z > 0.02f && p.y > 0f && p.y < 0.08f) _swell[p.x < 0f ? 0 : 1] = Mathf.Clamp01(_swell[p.x < 0f ? 0 : 1] + dmg / 40f);
        }
        public override void Injure(Vector3 worldPoint, float dmg)
        {
            if (_frozen || dmg < 8f) return;
            foreach (var eye in new[] { _eyeL, _eyeR })
            {
                if (eye == null || eye.T == null) continue;
                if ((eye.T.position - worldPoint).magnitude < 0.06f) BlackEye(_head, eye.T.position, _head.forward, _head.up, 0.032f, dmg);
            }
        }
        public override bool IsNose(Vector3 w) { var p = Local(w); return Mathf.Abs(p.x) < 0.035f && p.y > -0.05f && p.y < 0.02f && p.z > 0.04f; }
        public override bool IsMouth(Vector3 w) { var p = Local(w); return Mathf.Abs(p.x) < 0.045f && p.y > -0.09f && p.y <= -0.05f && p.z > 0.03f; }
        public override Vector3 NosePoint => _head.TransformPoint(new Vector3(0f, -0.025f, 0.11f));
        public override Vector3 MouthPoint => _head.TransformPoint(new Vector3(0f, -0.065f, 0.1f));
        public override Vector3 Forward => _head.forward;

        public override void Kill()
        {
            if (_frozen) return;
            _expr = _base = Expression.Dead; _exprUntil = float.MaxValue;
            for (int k = 0; k < 40; k++) Animate(0.05f, true);
            _frozen = true;
        }

        void Update()
        {
            if (_frozen) return;
            var rig = VRRig.Instance;
            if (rig != null && (rig.Head.position - transform.position).sqrMagnitude > 22f * 22f) return;
            Animate(Time.deltaTime, false);
        }

        void Animate(float dt, bool instant)
        {
            var e = Time.time < _exprUntil ? _expr : _base;
            float to, tl, ts, tb, tbi;
            switch (e)
            {
                case Expression.Happy: to = 0.08f; tl = 0.75f; ts = 1f; tb = 0.3f; tbi = 0f; break;
                case Expression.Angry: to = 0.15f; tl = 0.65f; ts = -0.6f; tb = -0.6f; tbi = 1f; break;
                case Expression.Pain: to = 0.7f; tl = 0.15f; ts = -0.8f; tb = 0.3f; tbi = -0.8f; break;
                case Expression.Fear: to = 0.45f; tl = 1.1f; ts = -0.4f; tb = 1f; tbi = -0.4f; break;
                case Expression.Dead: to = 0.4f; tl = 0.3f; ts = -0.2f; tb = 0f; tbi = 0f; break;
                default: to = 0f; tl = 0.9f; ts = 0.05f; tb = 0f; tbi = 0f; break;
            }
            if (Time.time < _talkUntil && e != Expression.Dead && e != Expression.Pain)
                to = Mathf.Max(to, 0.08f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 11f) * Mathf.Sin(Time.time * 4.3f + 1f)));
            if (Time.time < _chewUntil) to = 0.1f + 0.3f * Mathf.Abs(Mathf.Sin(Time.time * 9f));
            if (e != Expression.Dead)
            {
                if (_blinkT < 0f && Time.time > _nextBlink) _blinkT = 0f;
                if (_blinkT >= 0f)
                {
                    _blinkT += dt;
                    tl *= 1f - Mathf.Clamp01(1f - Mathf.Abs(_blinkT / 0.07f - 1f));
                    if (_blinkT > 0.14f) { _blinkT = -1f; _nextBlink = Time.time + Random.Range(1.8f, 5.5f); }
                }
                if (Time.time > _nextGaze)
                {
                    _nextGaze = Time.time + Random.Range(0.4f, 1.8f);
                    var g = new Vector2(Random.Range(-1f, 1f), Random.Range(-0.5f, 0.5f));
                    var rig = VRRig.Instance;
                    if (rig != null)
                    {
                        var lp = _head.InverseTransformPoint(rig.Head.position);
                        if (lp.z > 0.1f && lp.magnitude < 12f && Random.value < 0.8f)
                            g = new Vector2(Mathf.Clamp(Mathf.Atan2(lp.x, lp.z) / 0.5f, -1f, 1f), Mathf.Clamp(Mathf.Atan2(lp.y, lp.z) / 0.4f, -1f, 1f));
                    }
                    _gazeT = g;
                }
            }
            float k = instant ? 1f : 1f - Mathf.Exp(-dt * 14f);
            _open = Mathf.Lerp(_open, to, instant ? 1f : 1f - Mathf.Exp(-dt * 25f));
            _lid = Mathf.Lerp(_lid, tl, _blinkT >= 0f || instant ? 1f : 1f - Mathf.Exp(-dt * 22f));
            _smile = Mathf.Lerp(_smile, ts, k); _brow = Mathf.Lerp(_brow, tb, k); _browIn = Mathf.Lerp(_browIn, tbi, k);
            _gaze = Vector2.Lerp(_gaze, _gazeT, instant ? 1f : 1f - Mathf.Exp(-dt * 30f));

            // Mâchoire : s'ouvre vers le bas (rotation autour de l'axe droit de la tête)
            _jaw?.Set(Mathf.Clamp01(_open) * 16f, 0f, Vector3.zero);
            // Paupières : celle du haut descend, celle du bas remonte un peu ; œil gonflé à moitié fermé
            float cl = 1f - Mathf.Clamp(_lid, 0f, 1.15f);
            float clL = Mathf.Clamp(cl + _swell[0] * 0.6f, -0.15f, 1f), clR = Mathf.Clamp(cl + _swell[1] * 0.6f, -0.15f, 1f);
            _lidTL?.Set(clL * 30f, 0f, Vector3.zero); _lidTR?.Set(clR * 30f, 0f, Vector3.zero);
            _lidBL?.Set(-clL * 10f, 0f, Vector3.zero); _lidBR?.Set(-clR * 10f, 0f, Vector3.zero);
            if (_blinkL.Count + _blinkR.Count + _jawS.Count + _smileS.Count > 0)
            {
                SetShapes(_blinkL, clL); SetShapes(_blinkR, clR);
                SetShapes(_jawS, _open * 1.2f);
                SetShapes(_smileS, _smile);
            }
            // Yeux : regardent le joueur
            float yaw = _gaze.x * 22f, pitch = -_gaze.y * 14f;
            if (e == Expression.Dead) { yaw = 0f; pitch = 6f; }
            _eyeL?.Set(pitch, yaw, Vector3.zero); _eyeR?.Set(pitch, yaw, Vector3.zero);
            // Coins des lèvres et sourcils (déplacements de quelques millimètres le long des axes de la tête)
            if (_smileL != null) _smileL.Set(0f, 0f, (_smileL.UpP * _smile * 0.006f + _smileL.RightP * -_smile * 0.003f) * Scale(_smileL));
            if (_smileR != null) _smileR.Set(0f, 0f, (_smileR.UpP * _smile * 0.006f + _smileR.RightP * _smile * 0.003f) * Scale(_smileR));
            if (_browL != null) _browL.Set(0f, 0f, (_browL.UpP * _brow * 0.005f + _browL.RightP * _browIn * 0.003f) * Scale(_browL));
            if (_browR != null) _browR.Set(0f, 0f, (_browR.UpP * _brow * 0.005f - _browR.RightP * _browIn * 0.003f) * Scale(_browR));
        }

        /// <summary>Les déplacements sont donnés en mètres : on corrige l'échelle du parent de l'os.</summary>
        static float Scale(Bone b)
        {
            var p = b.T.parent;
            float s = p != null ? p.lossyScale.x : 1f;
            return Mathf.Abs(s) > 1e-5f ? 1f / Mathf.Abs(s) : 1f;
        }
    }
}
