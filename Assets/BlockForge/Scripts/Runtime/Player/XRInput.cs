using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace BlockForge.Player
{
    /// <summary>Lecture des manettes Touch et du casque (API XR InputDevices, compatible OpenXR).</summary>
    public sealed class XRController
    {
        public readonly XRNode Node;
        InputDevice _dev;

        public Vector3 Position;
        public Quaternion Rotation = Quaternion.identity;
        public Vector3 PointerPosition;
        public Quaternion PointerRotation = Quaternion.identity;
        public Vector3 Velocity;
        public Vector2 Stick;
        public float Grip, Trigger;
        public bool Tracked;
        public bool Primary, Secondary, StickClick, Menu;
        public bool PrimaryDown, SecondaryDown, StickClickDown, MenuDown;
        public bool GripDown, GripUp, TriggerDown, TriggerUp;

        bool _gripHeld, _triggerHeld;
        static readonly InputFeatureUsage<Vector3> PointerPos = new InputFeatureUsage<Vector3>("PointerPosition");
        static readonly InputFeatureUsage<Quaternion> PointerRot = new InputFeatureUsage<Quaternion>("PointerRotation");

        public XRController(XRNode node) { Node = node; }

        /// <summary>Entrées simulées (vérifications automatiques, sans casque).</summary>
        public bool Sim, SimPrimary, SimStickClick; public Vector2 SimStick; public float SimGrip, SimTrigger;

        // Noms des contrôles résolus à l'exécution : OpenXR et les anciens pilotes ne les nomment pas tous pareil.
        InputFeatureUsage<Vector3> _uPos, _uPtrPos, _uVel;
        InputFeatureUsage<Quaternion> _uRot, _uPtrRot;
        InputFeatureUsage<Vector2> _uStick;
        InputFeatureUsage<float> _uGrip, _uTrigger;
        InputFeatureUsage<bool> _uPrimary, _uSecondary, _uStickClick, _uMenu, _uTracked;
        bool _hasPtr;
        static readonly List<InputFeatureUsage> Usages = new List<InputFeatureUsage>();

        void Resolve()
        {
            Usages.Clear();
            _dev.TryGetFeatureUsages(Usages);
            _uPos = Find(CommonUsages.devicePosition, "deviceposition", "gripposition");
            _uRot = Find(CommonUsages.deviceRotation, "devicerotation", "griporientation", "griprotation");
            _uVel = Find(CommonUsages.deviceVelocity, "devicevelocity");
            _uStick = Find(CommonUsages.primary2DAxis, "primary2daxis", "thumbstick", "joystick");
            _uGrip = Find(CommonUsages.grip, "grip", "squeeze", "gripaxis");
            _uTrigger = Find(CommonUsages.trigger, "trigger");
            _uPrimary = Find(CommonUsages.primaryButton, "primarybutton", "a", "x", "buttona", "buttonx");
            _uSecondary = Find(CommonUsages.secondaryButton, "secondarybutton", "b", "y", "buttonb", "buttony");
            _uStickClick = Find(CommonUsages.primary2DAxisClick, "primary2daxisclick", "thumbstickclicked", "thumbstickclick", "joystickclicked");
            _uMenu = Find(CommonUsages.menuButton, "menubutton", "menu", "start");
            _uTracked = Find(CommonUsages.isTracked, "istracked");
            _hasPtr = Has("pointerposition") && (Has("pointerrotation") || Has("pointerorientation"));
            _uPtrPos = Find(PointerPos, "pointerposition", "aimposition");
            _uPtrRot = Find(PointerRot, "pointerrotation", "pointerorientation", "aimorientation");
        }

        static bool Has(string name)
        {
            foreach (var u in Usages) if (string.Equals(u.name, name, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static InputFeatureUsage<T> Find<T>(InputFeatureUsage<T> fallback, params string[] names)
        {
            foreach (var n in names)
                foreach (var u in Usages)
                    if (string.Equals(u.name, n, System.StringComparison.OrdinalIgnoreCase) && u.type == typeof(T))
                        return new InputFeatureUsage<T>(u.name);
            return fallback;
        }

        public void Poll()
        {
            if (!_dev.isValid)
            {
                _dev = InputDevices.GetDeviceAtXRNode(Node);
                if (_dev.isValid) Resolve();
            }
            bool prevP = Primary, prevS = Secondary, prevC = StickClick, prevM = Menu;
            if (!_dev.isValid)
            {
                Tracked = false;
                Primary = Secondary = StickClick = Menu = false;
                Grip = Trigger = 0f; Stick = Vector2.zero;
                if (Sim) { Primary = SimPrimary; StickClick = SimStickClick; Stick = SimStick; Grip = SimGrip; Trigger = SimTrigger; }
            }
            else
            {
                if (!_dev.TryGetFeatureValue(_uTracked, out Tracked)) Tracked = true;
                if (_dev.TryGetFeatureValue(_uPos, out var p)) Position = p;
                if (_dev.TryGetFeatureValue(_uRot, out var r)) Rotation = r;
                if (_hasPtr && _dev.TryGetFeatureValue(_uPtrPos, out var pp) && _dev.TryGetFeatureValue(_uPtrRot, out var pr) && (pr.x * pr.x + pr.y * pr.y + pr.z * pr.z + pr.w * pr.w) > 0.5f)
                {
                    PointerPosition = pp; PointerRotation = pr;
                }
                else
                {
                    PointerPosition = Position; PointerRotation = Rotation * Quaternion.Euler(55f, 0f, 0f); // poignée → visée (vers l'avant de la main)
                }
                if (!_dev.TryGetFeatureValue(_uVel, out Velocity)) Velocity = Vector3.zero;
                _dev.TryGetFeatureValue(_uStick, out Stick);
                _dev.TryGetFeatureValue(_uGrip, out Grip);
                _dev.TryGetFeatureValue(_uTrigger, out Trigger);
                _dev.TryGetFeatureValue(_uPrimary, out Primary);
                _dev.TryGetFeatureValue(_uSecondary, out Secondary);
                _dev.TryGetFeatureValue(_uStickClick, out StickClick);
                _dev.TryGetFeatureValue(_uMenu, out Menu);
            }
            PrimaryDown = Primary && !prevP;
            SecondaryDown = Secondary && !prevS;
            StickClickDown = StickClick && !prevC;
            MenuDown = Menu && !prevM;

            // Hystérésis pour gâchettes analogiques
            bool g = _gripHeld ? Grip > 0.35f : Grip > 0.6f;
            GripDown = g && !_gripHeld; GripUp = !g && _gripHeld; _gripHeld = g;
            bool t = _triggerHeld ? Trigger > 0.35f : Trigger > 0.65f;
            TriggerDown = t && !_triggerHeld; TriggerUp = !t && _triggerHeld; _triggerHeld = t;
        }

        public bool GripHeld => _gripHeld;
        public bool TriggerHeld => _triggerHeld;

        public void Haptic(float amplitude, float duration)
        {
            if (_dev.isValid && Settings.Haptics > 0.001f) _dev.SendHapticImpulse(0, Mathf.Clamp01(amplitude * Settings.Haptics), duration);
        }
    }

    public static class XRInput
    {
        public static readonly XRController Left = new XRController(XRNode.LeftHand);
        public static readonly XRController Right = new XRController(XRNode.RightHand);
        public static Vector3 HeadPosition;
        public static Quaternion HeadRotation = Quaternion.identity;
        public static bool HeadTracked;

        static InputDevice _head;
        static int _frame = -1;
        static readonly List<XRInputSubsystem> Subsystems = new List<XRInputSubsystem>();
        static float _nextOriginTry;

        /// <summary>Met à jour toutes les entrées (une fois par image, appelable plusieurs fois).</summary>
        public static void Poll()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            Left.Poll();
            Right.Poll();
            PollHead();
            if (Time.unscaledTime > _nextOriginTry) { _nextOriginTry = Time.unscaledTime + 2f; EnsureFloorOrigin(); }
        }

        /// <summary>Relit seulement la pose du casque (juste avant le rendu, pour moins de latence).</summary>
        public static void PollHead()
        {
            if (!_head.isValid)
            {
                _head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                if (!_head.isValid) { HeadTracked = false; return; }
                HeadUsages.Clear();
                _head.TryGetFeatureUsages(HeadUsages);
                _hPos = FindHead(CommonUsages.centerEyePosition, "centereyeposition", "deviceposition");
                _hRot = FindHead(CommonUsages.centerEyeRotation, "centereyerotation", "devicerotation");
            }
            HeadTracked = true;
            if (_head.TryGetFeatureValue(_hPos, out var p)) HeadPosition = p;
            if (_head.TryGetFeatureValue(_hRot, out var r)) HeadRotation = r;
        }

        static InputFeatureUsage<Vector3> _hPos;
        static InputFeatureUsage<Quaternion> _hRot;
        static readonly List<InputFeatureUsage> HeadUsages = new List<InputFeatureUsage>();

        static InputFeatureUsage<T> FindHead<T>(InputFeatureUsage<T> fallback, params string[] names)
        {
            foreach (var n in names)
                foreach (var u in HeadUsages)
                    if (string.Equals(u.name, n, System.StringComparison.OrdinalIgnoreCase) && u.type == typeof(T))
                        return new InputFeatureUsage<T>(u.name);
            return fallback;
        }

        static bool _floorOk;
        static void EnsureFloorOrigin()
        {
            if (_floorOk) return;
            SubsystemManager.GetSubsystems(Subsystems);
            foreach (var s in Subsystems)
            {
                if ((s.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0)
                    _floorOk = s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            }
        }

        public static XRController Get(bool left) => left ? Left : Right;
    }
}
