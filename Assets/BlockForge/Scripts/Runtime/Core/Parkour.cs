using BlockForge.Player;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Plateforme qui fait des allers-retours ou qui tourne ; elle emporte le joueur posé dessus.</summary>
    public sealed class MovingPlatform : MonoBehaviour
    {
        public Vector3 A, B;
        public float Period = 5f, Phase;
        public bool Rotate;
        public Vector3 Center;
        public float DegPerSec = 25f;

        Vector3 Pos(float t) => Vector3.Lerp(A, B, 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (t / Period + Phase)));

        void Update()
        {
            if (Rotate) transform.RotateAround(Center, Vector3.up, DegPerSec * Time.deltaTime);
            else transform.position = Pos(Time.time);
        }

        /// <summary>Déplacement à appliquer à un point posé sur la plateforme pendant dt.</summary>
        public Vector3 Carry(Vector3 p, float dt)
        {
            if (Rotate) return Center + Quaternion.Euler(0f, DegPerSec * dt, 0f) * (p - Center) - p;
            return Pos(Time.time) - Pos(Time.time - dt);
        }

        public float YawRate => Rotate ? DegPerSec : 0f;
    }

    /// <summary>Trampoline : propulse le joueur vers le haut (hauteur réglée pour atteindre la plateforme suivante).</summary>
    public sealed class JumpPad : MonoBehaviour
    {
        public float Height = 5f;
        float _squash;
        Vector3 _scale;

        void Awake() => _scale = transform.localScale;

        public void Bounce()
        {
            _squash = 1f;
            Sfx.Play("combat/bow_release", transform.position, 0.6f, 0.55f);
            FX.Poof(transform.position + Vector3.up * 0.5f, new Color(0.6f, 1f, 0.6f), 10);
        }

        void Update()
        {
            if (_squash <= 0f) return;
            _squash = Mathf.MoveTowards(_squash, 0f, Time.deltaTime * 4f);
            float s = Mathf.Sin(_squash * Mathf.PI);
            transform.localScale = new Vector3(_scale.x * (1f + s * 0.15f), _scale.y * (1f - s * 0.35f), _scale.z * (1f + s * 0.15f));
        }
    }

    /// <summary>Bloc de verre fragile : il se fissure quand on marche dessus, se brise, puis se reforme.</summary>
    public sealed class FragileBlock : MonoBehaviour
    {
        float _breakAt = -1f, _backAt = -1f;
        Collider _col;
        Renderer _r;

        void Awake() { _col = GetComponent<Collider>(); _r = GetComponent<Renderer>(); }

        public void Touch()
        {
            if (_breakAt > 0f || _backAt > 0f) return;
            _breakAt = Time.time + 0.75f;
            Sfx.Play("blocks/place_glass", transform.position, 0.5f, 1.4f);
        }

        void Update()
        {
            if (_breakAt > 0f)
            {
                // Tremble avant de casser
                float k = 1f - (_breakAt - Time.time) / 0.75f;
                transform.localRotation = Quaternion.Euler(Random.Range(-2f, 2f) * k, 0f, Random.Range(-2f, 2f) * k);
                if (Time.time >= _breakAt)
                {
                    _breakAt = -1f;
                    _backAt = Time.time + 4f;
                    _col.enabled = false; _r.enabled = false;
                    transform.localRotation = Quaternion.identity;
                    Sfx.Play("blocks/break_glass", transform.position, 0.8f, 1f);
                    FX.Poof(transform.position, new Color(0.8f, 0.95f, 1f), 18);
                }
            }
            else if (_backAt > 0f && Time.time >= _backAt)
            {
                _backAt = -1f;
                _col.enabled = true; _r.enabled = true;
                FX.Poof(transform.position, Color.white, 8);
            }
        }
    }

    /// <summary>Surface trop lisse pour s'y agripper (le mur de la tour d'escalade : seules les prises comptent).</summary>
    public sealed class NoClimb : MonoBehaviour { }
}
