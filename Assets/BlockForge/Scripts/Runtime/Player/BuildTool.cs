using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>
    /// Laser de construction (main vide, gâchette maintenue) :
    /// main droite = poser le bloc choisi (au relâchement), main gauche = retirer le bloc visé.
    /// </summary>
    public sealed class BuildTool : MonoBehaviour
    {
        PhysicsHand _hand;
        LineRenderer _line;
        GameObject _ghost;
        Material _ghostMat;
        bool _active;
        bool _hasTarget;
        Vector3Int _target;

        public void Init(PhysicsHand hand)
        {
            _hand = hand;
            var lg = new GameObject(hand.IsLeft ? "LaserL" : "LaserR");
            _line = lg.AddComponent<LineRenderer>();
            _line.positionCount = 2;
            _line.startWidth = 0.006f; _line.endWidth = 0.003f;
            _line.sharedMaterial = Mats.Unlit(hand.IsLeft ? new Color(1f, 0.45f, 0.35f) : new Color(0.5f, 0.9f, 1f));
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.useWorldSpace = true;
            _line.enabled = false;

            _ghost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(_ghost.GetComponent<Collider>());
            _ghost.name = "Ghost";
            _ghostMat = Mats.Transparent(hand.IsLeft ? new Color(1f, 0.25f, 0.2f, 0.35f) : new Color(1f, 1f, 1f, 0.3f));
            var r = _ghost.GetComponent<Renderer>();
            r.sharedMaterial = _ghostMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ghost.SetActive(false);
        }

        void LateUpdate()
        {
            var c = _hand.Ctrl;
            var w = VoxelWorld.Instance;
            if (w == null) return;
            if (_hand.Busy || UI.GameMenu.IsOpen) { Hide(); _active = false; return; }

            if (c.TriggerDown) _active = true;
            if (!_active) { Hide(); return; }

            var rig = VRRig.Instance;
            var origin = rig.TrackingToWorld(c.PointerPosition);
            var dir = rig.TrackingToWorld(c.PointerRotation) * Vector3.forward;
            float range = Settings.LaserRange;
            _hasTarget = w.Raycast(origin, dir, range, out var hit, out var normal);
            if (_hand.IsLeft && !Settings.LaserBreak) _hasTarget = false;
            Vector3 end = origin + dir * range;
            if (_hasTarget)
            {
                _target = _hand.IsLeft ? hit : hit + normal;
                end = VoxelWorld.Center(hit) + (Vector3)normal * 0.5f;
                if (Physics.Raycast(origin, dir, out var rh, range, Layers.WorldMask, QueryTriggerInteraction.Ignore)) end = rh.point;
                _ghost.SetActive(Settings.ShowGhost || _hand.IsLeft);
                _ghost.transform.position = VoxelWorld.Center(_target);
                _ghost.transform.localScale = Vector3.one * (_hand.IsLeft ? 1.02f : 0.98f);
            }
            else _ghost.SetActive(false);
            _line.enabled = true;
            _line.SetPosition(0, origin);
            _line.SetPosition(1, end);

            if (c.TriggerUp)
            {
                _active = false;
                if (_hasTarget)
                {
                    if (_hand.IsLeft) { w.Break(_target); c.Haptic(0.5f, 0.06f); }
                    else if (w.Place(_target, Sandbox.SelectedBlock)) c.Haptic(0.3f, 0.04f);
                }
                Hide();
            }
        }

        void Hide()
        {
            if (_line.enabled) _line.enabled = false;
            if (_ghost.activeSelf) _ghost.SetActive(false);
        }
    }
}
