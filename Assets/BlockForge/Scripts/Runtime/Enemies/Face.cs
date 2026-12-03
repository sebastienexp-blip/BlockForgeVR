using UnityEngine;
using BlockForge.Player;

namespace BlockForge.Enemies
{
    public enum Expression { Neutral, Happy, Angry, Pain, Fear, Dead, Hungry }

    /// <summary>Visage commun : celui en cubes (Face) ou celui d'un modèle importé avec os du visage (RigFace).</summary>
    public abstract class FaceBase : MonoBehaviour
    {
        public abstract void SetBase(Expression e);
        public abstract void Show(Expression e, float seconds);
        public abstract void Talk(float seconds);
        public abstract void Chew(float seconds);
        public abstract void Hit(Vector3 worldPoint, float dmg);
        public abstract bool IsNose(Vector3 worldPoint);
        public abstract bool IsMouth(Vector3 worldPoint);
        public abstract Vector3 NosePoint { get; }
        public abstract Vector3 MouthPoint { get; }
        public abstract Vector3 Forward { get; }
        public abstract void Kill();
        /// <summary>Blessure au visage : œil injecté de sang, paupières gonflées, coquard en relief.</summary>
        public virtual void Injure(Vector3 worldPoint, float dmg) { }

        /// <summary>Coquard : hématome gonflé sous l'œil et sur la paupière (géométrie).</summary>
        protected static void BlackEye(Transform head, Vector3 eyeWorld, Vector3 fwd, Vector3 up, float size, float dmg)
        {
            var n = (fwd * 0.8f - up * 0.35f).normalized;
            Gore.Hematoma(head, eyeWorld - up * size * 0.5f + fwd * size * 0.06f, n, size * 0.95f, Mathf.Clamp01(dmg / 35f));
            if (dmg > 18f) Gore.Hematoma(head, eyeWorld + up * size * 0.45f + fwd * size * 0.08f, (fwd + up * 0.4f).normalized, size * 0.7f, Mathf.Clamp01(dmg / 45f));
        }
    }

    /// <summary>
    /// Visage animé des PNJ : yeux (blanc, iris, pupille, reflet, paupières qui clignent), sourcils, nez avec narines,
    /// bouche avec lèvres, dents et intérieur, oreilles. Expressions (neutre, joie, colère, douleur, peur, mort,
    /// faim du zombie), regard qui suit le joueur, bouche qui parle et qui mâche, œil au beurre noir qui gonfle.
    /// Construit dans le repère de la tête (cube de 0,34 ; face avant à z = 0,17).
    /// </summary>
    public sealed class Face : FaceBase
    {
        static Mesh _cube;
        Transform _head;
        readonly Renderer[] _sclera = new Renderer[2];
        Color _scleraC;
        readonly float[] _redEye = new float[2];
        readonly Transform[] _lidPivot = new Transform[2], _lowLid = new Transform[2], _brow = new Transform[2], _iris = new Transform[2];
        Transform _mouthIn, _teeth, _upL, _upR, _loL, _loR, _jaw;
        Vector3[] _browBase = new Vector3[2];
        Vector3 _irisBase0, _irisBase1;

        // État courant (lissé) et cible
        float _brow0, _browY, _lid, _lowL, _smile, _open;
        Expression _expr = Expression.Neutral, _base = Expression.Neutral;
        float _exprUntil, _nextBlink, _blinkT = -1f, _nextGaze, _talkUntil, _chewUntil;
        readonly float[] _swell = new float[2];
        Vector2 _gaze, _gazeTarget;
        bool _frozen;
        public bool Talking => Time.time < _talkUntil;

        public static Face Build(Transform head, float scale, Color skin, Color iris, Color brows, bool zombie)
        {
            var root = new GameObject("Visage");
            root.layer = Layers.Enemy;
            root.transform.SetParent(head, false);
            root.transform.localScale = Vector3.one * scale;
            var f = root.AddComponent<Face>();
            f._head = head;
            var R = root.transform;
            skin.a = 1f;
            var sclera = zombie ? new Color(0.85f, 0.8f, 0.55f) : new Color(0.96f, 0.95f, 0.92f);
            var lidC = skin * 0.93f; lidC.a = 1f;
            for (int k = 0; k < 2; k++)
            {
                float x = k == 0 ? -0.072f : 0.072f;
                f._sclera[k] = Box(R, "Oeil", new Vector3(x, 0.035f, 0.1715f), new Vector3(0.066f, 0.042f, 0.004f), sclera, false, 0.6f).GetComponent<Renderer>();
                f._scleraC = sclera;
                var ir = new GameObject("Iris").transform;
                ir.SetParent(R, false); ir.localPosition = new Vector3(x, 0.034f, 0.1735f);
                Box(ir, "IrisC", Vector3.zero, new Vector3(0.028f, 0.028f, 0.002f), iris, zombie, 0.5f);
                Box(ir, "Pupille", new Vector3(0, 0, 0.0012f), new Vector3(0.013f, 0.013f, 0.001f), zombie ? new Color(0.35f, 0.02f, 0.02f) : new Color(0.02f, 0.02f, 0.02f), false, 0.9f);
                if (!zombie) Box(ir, "Reflet", new Vector3(0.005f, 0.006f, 0.0018f), new Vector3(0.005f, 0.005f, 0.001f), Color.white, true, 0f);
                f._iris[k] = ir;
                // Paupière supérieure : pivote depuis le haut de l'œil, descend pour cligner ou plisser
                var pv = new GameObject("Paupiere").transform;
                pv.SetParent(R, false); pv.localPosition = new Vector3(x, 0.057f, 0.1755f);
                Box(pv, "PaupiereH", new Vector3(0, -0.5f, 0), new Vector3(1f, 1f, 1f), lidC, false, 0.2f).localScale = new Vector3(1f, 1f, 1f);
                pv.localScale = new Vector3(0.072f, 0.01f, 0.006f);
                f._lidPivot[k] = pv;
                var lo = new GameObject("PaupiereB").transform;
                lo.SetParent(R, false); lo.localPosition = new Vector3(x, 0.013f, 0.1755f);
                Box(lo, "PaupiereBas", new Vector3(0, 0.5f, 0), Vector3.one, lidC, false, 0.2f);
                lo.localScale = new Vector3(0.072f, 0.006f, 0.006f);
                f._lowLid[k] = lo;
                // Sourcils
                var br = Box(R, "Sourcil", new Vector3(x, 0.083f, 0.176f), new Vector3(0.078f, 0.014f, 0.01f), brows, false, 0.1f);
                f._brow[k] = br; f._browBase[k] = br.localPosition;
                // Oreilles
                Box(R, "Oreille", new Vector3(k == 0 ? -0.176f : 0.176f, 0.01f, 0.0f), new Vector3(0.016f, 0.075f, 0.05f), skin * 0.95f, false, 0.2f);
            }
            f._irisBase0 = f._iris[0].localPosition; f._irisBase1 = f._iris[1].localPosition;
            // Nez : arête, bout, ailes et narines
            var noseC = skin * 0.96f; noseC.a = 1f;
            Box(R, "Nez", new Vector3(0, 0.0f, 0.182f), new Vector3(0.036f, 0.07f, 0.024f), noseC, false, 0.25f);
            Box(R, "BoutDuNez", new Vector3(0, -0.033f, 0.19f), new Vector3(0.046f, 0.03f, 0.03f), noseC, false, 0.3f);
            Box(R, "Aile", new Vector3(-0.026f, -0.04f, 0.183f), new Vector3(0.014f, 0.022f, 0.022f), noseC * 0.98f, false, 0.25f);
            Box(R, "Aile", new Vector3(0.026f, -0.04f, 0.183f), new Vector3(0.014f, 0.022f, 0.022f), noseC * 0.98f, false, 0.25f);
            Box(R, "Narine", new Vector3(-0.012f, -0.049f, 0.198f), new Vector3(0.011f, 0.007f, 0.004f), new Color(0.15f, 0.06f, 0.05f), false, 0f);
            Box(R, "Narine", new Vector3(0.012f, -0.049f, 0.198f), new Vector3(0.011f, 0.007f, 0.004f), new Color(0.15f, 0.06f, 0.05f), false, 0f);
            // Bouche : intérieur sombre, dents, lèvres en deux moitiés (pour sourire ou faire la moue)
            var jaw = new GameObject("Bouche").transform;
            jaw.SetParent(R, false); jaw.localPosition = new Vector3(0, -0.093f, 0.1715f);
            f._jaw = jaw;
            f._mouthIn = Box(jaw, "Interieur", Vector3.zero, new Vector3(0.082f, 0.01f, 0.003f), new Color(0.2f, 0.04f, 0.05f), false, 0.4f);
            f._teeth = Box(jaw, "Dents", new Vector3(0, 0.002f, 0.0015f), new Vector3(0.064f, 0.01f, 0.002f), zombie ? new Color(0.75f, 0.7f, 0.5f) : new Color(0.95f, 0.93f, 0.86f), false, 0.6f);
            var lip = zombie ? new Color(0.3f, 0.25f, 0.22f) : Color.Lerp(skin, new Color(0.7f, 0.3f, 0.3f), 0.55f);
            f._upL = Lip(jaw, -1, 0.006f, lip, new Vector3(0.046f, 0.012f, 0.009f));
            f._upR = Lip(jaw, 1, 0.006f, lip, new Vector3(0.046f, 0.012f, 0.009f));
            f._loL = Lip(jaw, -1, -0.006f, lip * 0.95f, new Vector3(0.044f, 0.014f, 0.009f));
            f._loR = Lip(jaw, 1, -0.006f, lip * 0.95f, new Vector3(0.044f, 0.014f, 0.009f));
            f._base = zombie ? Expression.Hungry : Expression.Neutral;
            f._expr = f._base;
            f._lid = 0.85f;
            f._nextBlink = Time.time + Random.Range(1f, 4f);
            return f;
        }

        static Transform Lip(Transform jaw, int side, float y, Color c, Vector3 size)
        {
            var pv = new GameObject(side < 0 ? "LevreG" : "LevreD").transform;
            pv.SetParent(jaw, false); pv.localPosition = new Vector3(0, y, 0.002f);
            Box(pv, "Levre", new Vector3(side * size.x * 0.5f, 0, 0), size, c, false, 0.5f);
            return pv;
        }

        static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Color c, bool unlit, float smooth)
        {
            // Pas de primitive (son collider ne peut pas être détruit pendant un contact physique)
            if (_cube == null) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube); _cube = tmp.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(tmp); }
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            g.GetComponent<MeshFilter>().sharedMesh = _cube;
            g.layer = Layers.Enemy;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            c.a = 1f;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = unlit ? Mats.Unlit(c) : Mats.Lit(c, smooth);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        // ───────────────────────── Commandes ─────────────────────────
        public override void SetBase(Expression e) { if (!_frozen) _base = e; }
        public override void Show(Expression e, float seconds) { if (_frozen) return; _expr = e; _exprUntil = Time.time + seconds; }
        public override void Talk(float seconds) { _talkUntil = Time.time + seconds; }
        public override void Chew(float seconds) { _chewUntil = Time.time + seconds; }

        /// <summary>Coup reçu au visage : grimace de douleur ; un coup sur l'œil le fait gonfler (œil au beurre noir).</summary>
        public override void Hit(Vector3 worldPoint, float dmg)
        {
            if (_frozen) return;
            Show(Expression.Pain, Mathf.Clamp(0.4f + dmg / 30f, 0.5f, 2f));
            var lp = transform.InverseTransformPoint(worldPoint);
            for (int k = 0; k < 2; k++)
            {
                float x = k == 0 ? -0.072f : 0.072f;
                if (Mathf.Abs(lp.x - x) < 0.06f && Mathf.Abs(lp.y - 0.035f) < 0.06f && lp.z > 0.1f)
                    _swell[k] = Mathf.Clamp01(_swell[k] + dmg / 40f);
            }
        }

        public override void Injure(Vector3 worldPoint, float dmg)
        {
            if (_frozen || dmg < 8f) return;
            var lp = transform.InverseTransformPoint(worldPoint);
            for (int k = 0; k < 2; k++)
            {
                float x = k == 0 ? -0.072f : 0.072f;
                if (Mathf.Abs(lp.x - x) < 0.065f && Mathf.Abs(lp.y - 0.035f) < 0.07f && lp.z > 0.09f)
                {
                    _redEye[k] = Mathf.Clamp01(_redEye[k] + dmg / 35f);
                    if (_sclera[k] != null) _sclera[k].sharedMaterial = Mats.Lit(Color.Lerp(_scleraC, new Color(0.78f, 0.12f, 0.1f), Mathf.Round(_redEye[k] * 5f) / 5f * 0.85f), 0.7f);
                    BlackEye(_head, transform.TransformPoint(new Vector3(x, 0.035f, 0.172f)), transform.forward, transform.up, 0.05f * transform.lossyScale.x, dmg);
                }
            }
        }

        /// <summary>Zone du visage touchée (repère du visage).</summary>
        public override bool IsNose(Vector3 worldPoint) { var p = transform.InverseTransformPoint(worldPoint); return Mathf.Abs(p.x) < 0.055f && p.y > -0.07f && p.y < 0.03f && p.z > 0.12f; }
        public override bool IsMouth(Vector3 worldPoint) { var p = transform.InverseTransformPoint(worldPoint); return Mathf.Abs(p.x) < 0.07f && p.y > -0.13f && p.y <= -0.07f && p.z > 0.12f; }
        public override Vector3 NosePoint => transform.TransformPoint(new Vector3(0, -0.05f, 0.2f));
        public override Vector3 MouthPoint => transform.TransformPoint(new Vector3(0, -0.1f, 0.18f));
        public override Vector3 Forward => transform.forward;

        /// <summary>Mort : yeux mi-clos et fixes, mâchoire qui tombe. Le visage ne bouge plus.</summary>
        public override void Kill()
        {
            if (_frozen) return;
            _expr = _base = Expression.Dead;
            _exprUntil = float.MaxValue;
            for (int k = 0; k < 40; k++) Animate(0.05f, true);
            _frozen = true;
        }

        // ───────────────────────── Animation ─────────────────────────
        void Update()
        {
            if (_frozen) return;
            if (_head == null || transform.parent != _head) { _frozen = true; return; }
            // Visage trop loin : pas d'animation (économie)
            var rig = VRRig.Instance;
            if (rig != null && (rig.Head.position - transform.position).sqrMagnitude > 22f * 22f) return;
            Animate(Time.deltaTime, false);
        }

        void Animate(float dt, bool instant)
        {
            var e = Time.time < _exprUntil ? _expr : _base;
            // Cibles : sourcils (angle +, colère), hauteur des sourcils, ouverture des yeux, paupière basse, sourire, bouche ouverte
            float tb, ty, tl, tlow, ts, to;
            switch (e)
            {
                case Expression.Happy: tb = -6f; ty = 0.004f; tl = 0.72f; tlow = 0.35f; ts = 1f; to = 0.12f; break;
                case Expression.Angry: tb = 24f; ty = -0.008f; tl = 0.62f; tlow = 0.2f; ts = -0.55f; to = 0.3f; break;
                case Expression.Pain: tb = -20f; ty = 0.003f; tl = 0.12f; tlow = 0.5f; ts = -0.9f; to = 0.75f; break;
                case Expression.Fear: tb = -16f; ty = 0.012f; tl = 1.15f; tlow = 0f; ts = -0.45f; to = 0.5f; break;
                case Expression.Dead: tb = 0f; ty = -0.002f; tl = 0.32f; tlow = 0.1f; ts = -0.25f; to = 0.45f; break;
                case Expression.Hungry: tb = 14f; ty = -0.004f; tl = 1.05f; tlow = 0f; ts = -0.3f; to = 0.55f + 0.2f * Mathf.Sin(Time.time * 3.1f); break;
                default: tb = 0f; ty = 0f; tl = 0.86f; tlow = 0.08f; ts = 0.08f; to = 0f; break;
            }
            // Parole : la mâchoire s'ouvre et se ferme en rythme irrégulier ; mastication
            if (Talking && e != Expression.Dead && e != Expression.Pain)
                to = Mathf.Max(to, 0.1f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 11f) * Mathf.Sin(Time.time * 4.3f + 1f)));
            if (Time.time < _chewUntil) { to = 0.15f + 0.3f * Mathf.Abs(Mathf.Sin(Time.time * 9f)); ts = Mathf.Max(ts, 0.3f); }
            // Clignement
            if (e != Expression.Dead)
            {
                if (_blinkT < 0f && Time.time > _nextBlink) _blinkT = 0f;
                if (_blinkT >= 0f)
                {
                    _blinkT += dt;
                    float b = 1f - Mathf.Abs(_blinkT / 0.07f - 1f);
                    tl *= 1f - Mathf.Clamp01(b);
                    if (_blinkT > 0.14f) { _blinkT = -1f; _nextBlink = Time.time + Random.Range(1.8f, 5.5f) * (Random.value < 0.15f ? 0.15f : 1f); }
                }
                // Regard : vers le joueur s'il est proche et devant, sinon petits mouvements au hasard
                if (Time.time > _nextGaze)
                {
                    _nextGaze = Time.time + Random.Range(0.4f, 1.8f);
                    var rig = VRRig.Instance;
                    Vector2 g = new Vector2(Random.Range(-1f, 1f), Random.Range(-0.6f, 0.6f));
                    if (rig != null)
                    {
                        var lp = transform.InverseTransformPoint(rig.Head.position);
                        if (lp.z > 0.1f && lp.magnitude < 12f * transform.lossyScale.x && Random.value < 0.8f)
                            g = new Vector2(Mathf.Clamp(lp.x / lp.z * 2.2f, -1f, 1f), Mathf.Clamp(lp.y / lp.z * 2.2f, -1f, 1f));
                    }
                    _gazeTarget = g;
                }
            }
            float k = instant ? 1f : 1f - Mathf.Exp(-dt * 14f);
            float kb = instant ? 1f : (_blinkT >= 0f ? 1f : 1f - Mathf.Exp(-dt * 22f));
            _brow0 = Mathf.Lerp(_brow0, tb, k); _browY = Mathf.Lerp(_browY, ty, k);
            _lid = Mathf.Lerp(_lid, tl, kb); _lowL = Mathf.Lerp(_lowL, tlow, k);
            _smile = Mathf.Lerp(_smile, ts, k); _open = Mathf.Lerp(_open, to, instant ? 1f : 1f - Mathf.Exp(-dt * 25f));
            _gaze = Vector2.Lerp(_gaze, _gazeTarget, instant ? 1f : 1f - Mathf.Exp(-dt * 30f));

            for (int s = 0; s < 2; s++)
            {
                // Paupière haute : de 0,008 (grand ouvert) à 0,047 (fermé) ; un œil gonflé reste mi-clos
                float open = Mathf.Clamp(_lid, 0f, 1.2f) * (1f - _swell[s] * 0.75f);
                float h = Mathf.Lerp(0.047f, 0.006f, Mathf.Clamp01(open)) - Mathf.Max(0f, open - 1f) * 0.01f;
                _lidPivot[s].localScale = new Vector3(0.072f + _swell[s] * 0.012f, Mathf.Max(0.002f, h), 0.006f + _swell[s] * 0.01f);
                _lowLid[s].localScale = new Vector3(0.072f, 0.005f + _lowL * 0.012f + _swell[s] * 0.012f, 0.006f + _swell[s] * 0.008f);
                float side = s == 0 ? -1f : 1f;
                _brow[s].localPosition = _browBase[s] + new Vector3(0, _browY, 0);
                _brow[s].localRotation = Quaternion.Euler(0, 0, side * _brow0);
            }
            var gz = new Vector3(_gaze.x * 0.012f, _gaze.y * 0.006f, 0f);
            _iris[0].localPosition = _irisBase0 + gz; _iris[1].localPosition = _irisBase1 + gz;
            // Bouche : sourire = coins qui montent, moue = coins qui descendent ; ouverture = lèvre du bas qui descend
            float a = _smile * 14f;
            float op = Mathf.Clamp01(_open);
            _upL.localRotation = Quaternion.Euler(0, 0, -a); _upR.localRotation = Quaternion.Euler(0, 0, a);
            _loL.localRotation = Quaternion.Euler(0, 0, -a * 0.8f); _loR.localRotation = Quaternion.Euler(0, 0, a * 0.8f);
            _upL.localPosition = new Vector3(0, 0.006f + op * 0.004f, 0.002f); _upR.localPosition = _upL.localPosition;
            _loL.localPosition = new Vector3(0, -0.006f - op * 0.03f, 0.002f); _loR.localPosition = _loL.localPosition;
            _mouthIn.localScale = new Vector3(0.082f - op * 0.012f, 0.01f + op * 0.032f, 0.003f);
            _mouthIn.localPosition = new Vector3(0, -op * 0.014f, 0f);
            _teeth.gameObject.SetActive(op > 0.18f || e == Expression.Angry);
        }
    }
}
