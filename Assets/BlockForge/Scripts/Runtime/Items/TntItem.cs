using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>TNT à lancer : gâchette en la tenant = allumer la mèche (3 s). Explose aussi sur un gros choc après allumage.</summary>
    public sealed class TntItem : MonoBehaviour, IUsable
    {
        float _fuse = -1f;
        float _blink;
        Renderer _body;
        Material _normal;
        bool _white;
        bool _done;

        void Awake()
        {
            _body = GetComponentInChildren<Renderer>();
            if (_body != null) _normal = _body.sharedMaterial;
        }

        public void Use(PhysicsHand hand)
        {
            if (_fuse < 0f) { Prime(3f); hand.Ctrl.Haptic(0.5f, 0.1f); }
        }

        public void Prime(float delay)
        {
            if (_done) return;
            if (_fuse < 0f || delay < _fuse) _fuse = delay;
            Sfx.Play(Sfx.Fuse, transform.position, 0.6f, 1f);
        }

        void Update()
        {
            if (_fuse < 0f || _done) return;
            _fuse -= Time.deltaTime;
            _blink -= Time.deltaTime;
            if (_blink <= 0f)
            {
                _blink = Mathf.Lerp(0.06f, 0.3f, Mathf.Clamp01(_fuse / 3f));
                _white = !_white;
                if (_body != null) _body.sharedMaterial = _white ? Mats.Unlit(Color.white) : _normal;
                FX.Sparks(transform.position + transform.up * 0.22f, 3);
            }
            if (_fuse <= 0f)
            {
                _done = true;
                Explosion.Detonate(transform.position, 4f, 1f);
                Destroy(gameObject);
            }
        }
    }
}
