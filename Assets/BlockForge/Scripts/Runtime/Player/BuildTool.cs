using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>
    /// Laser de construction (main vide, gâchette maintenue) :
    /// main droite = poser ce qui est dans la case choisie de l'inventaire (bloc, personnage, animal ou objet,
    /// exactement là où l'on vise, posé au sol), main gauche = retirer le bloc visé.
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
        Vector3 _feet;
        float _yaw;
        Entry _entry;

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
            if (_hand.Busy || UI.GameMenu.AnyOpen || Powers.HandsBusy) { Hide(); _active = false; return; }

            if (c.TriggerDown) _active = true;
            if (!_active) { Hide(); return; }

            var rig = VRRig.Instance;
            var origin = rig.TrackingToWorld(c.PointerPosition);
            var dir = rig.TrackingToWorld(c.PointerRotation) * Vector3.forward;
            float range = Settings.LaserRange;
            _entry = _hand.IsLeft ? new Entry(EntryType.Block, 0) : Inventory.Current;
            bool entity = !_hand.IsLeft && (_entry.Type == EntryType.Character || _entry.Type == EntryType.Animal || _entry.Type == EntryType.Item);
            if (!_hand.IsLeft && _entry.Type == EntryType.None) { Hide(); return; }
            _hasTarget = w.Raycast(origin, dir, range, out var hit, out var normal);
            if (_hand.IsLeft && !Settings.LaserBreak) _hasTarget = false;
            Vector3 end = origin + dir * range;
            if (_hasTarget)
            {
                _target = _hand.IsLeft ? hit : hit + normal;
                end = VoxelWorld.Center(hit) + (Vector3)normal * 0.5f;
                if (Physics.Raycast(origin, dir, out var rh, range, Layers.WorldMask, QueryTriggerInteraction.Ignore)) end = rh.point;
                if (entity)
                {
                    // Silhouette de la créature / de l'objet, posée au sol à l'endroit visé, tournée vers le joueur
                    Vector3 size = EntitySize(_entry, out int headroom);
                    var cell = VoxelWorld.Center(_target);
                    bool waterAnimal = _entry.Type == EntryType.Animal && Enemies.Species.All[_entry.Index].Habitat == Enemies.Habitat.Water;
                    _feet = waterAnimal && w.IsWater(cell) ? cell - Vector3.up * 0.3f : w.FeetAt(cell, _target.y, headroom);
                    var look = rig.Head.position - _feet; look.y = 0f;
                    _yaw = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look).eulerAngles.y : 0f;
                    _ghost.SetActive(true);
                    _ghost.transform.SetPositionAndRotation(_feet + Vector3.up * size.y * 0.5f, Quaternion.Euler(0, _yaw, 0));
                    _ghost.transform.localScale = size;
                }
                else
                {
                    _ghost.SetActive(Settings.ShowGhost || _hand.IsLeft);
                    _ghost.transform.SetPositionAndRotation(VoxelWorld.Center(_target), Quaternion.identity);
                    _ghost.transform.localScale = Vector3.one * (_hand.IsLeft ? 1.02f : 0.98f);
                }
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
                    else if (entity) { Sandbox.Instance.SpawnEntryAt(_entry, _feet, _yaw); c.Haptic(0.4f, 0.05f); }
                    else if (w.Place(_target, Sandbox.SelectedBlock)) c.Haptic(0.3f, 0.04f);
                }
                Hide();
            }
        }

        static Vector3 EntitySize(Entry e, out int headroom)
        {
            headroom = 2;
            switch (e.Type)
            {
                case EntryType.Character:
                {
                    bool golem = e.Index == Enemies.CharacterSpec.All.Count + 1;
                    if (golem) headroom = 3;
                    return golem ? new Vector3(0.75f, 2.5f, 0.45f) : new Vector3(0.55f, 1.85f, 0.35f);
                }
                case EntryType.Animal:
                {
                    var sp = Enemies.Species.All[e.Index];
                    float h = sp.LegHeight + sp.Body.y + Mathf.Max(0f, sp.Neck * 0.8f);
                    headroom = Mathf.Max(1, Mathf.CeilToInt(h));
                    return new Vector3(Mathf.Max(0.2f, sp.Body.x), Mathf.Max(0.2f, h), Mathf.Max(0.2f, sp.Body.z + sp.Head.z));
                }
                default: headroom = 1; return new Vector3(0.35f, 0.35f, 0.35f);
            }
        }

        void Hide()
        {
            if (_line.enabled) _line.enabled = false;
            if (_ghost.activeSelf) _ghost.SetActive(false);
        }
    }
}
