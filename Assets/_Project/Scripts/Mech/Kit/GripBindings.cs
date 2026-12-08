using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace IronLiturgy.Mech
{
    /// <summary>What the holding hand's controller is doing this frame.</summary>
    public struct GripInputs
    {
        public float Trigger;
        public bool Primary, Secondary, StickClick;
        public Vector2 Stick;
    }

    /// <summary>
    /// How a grip control moves. Pull: a hinged lever about the grip's X through its origin. Press: in along
    /// -out. Tilt: about the axes square to out, toward the grip's +Z (stick forward) and +X (stick right).
    /// Flip: a toggle bat about its own X, -amount or +amount, each press of its button the other side.
    /// Spin: a free knob about out, amount degrees a second at full deflection.
    /// </summary>
    public enum GripMotion { Pull, Press, Tilt, Flip, Spin }

    /// <summary>Which of the controller's inputs drives a control. StickX: the thumbstick's left/right only.</summary>
    public enum GripInput { Trigger, Primary, Secondary, Stick, StickClick, StickX }

    [Serializable]
    public struct GripBinding
    {
        public Transform control;
        public GripMotion motion;
        public GripInput input;
        [Tooltip("Degrees (Pull, Tilt, Flip), metres (Press) or degrees a second (Spin), from the part's CONTROL_TRAVEL.")]
        public float amount;
    }

    /// <summary>
    /// Grip bindings (pilot chair plan Task 4g): the grip's modelled controls move with the real controller
    /// in the hand that holds it, so the cockpit feels wired. Visual only: the game's actions read the
    /// controller themselves. Each control's out axis is the direction from its origin to its mesh's
    /// bounds centre (the K14/K15 parts grow each control out of its face). While the grip is held its
    /// controls follow the inputs; let go, everything that springs is back at rest the same frame, the
    /// toggle stays on its side and the knob keeps its angle. Thumbstick deadzone 0.15. Rests are taken
    /// once, from the controls as built. Nothing allocates per frame.
    /// </summary>
    public class GripBindings : MonoBehaviour
    {
        const float Deadzone = 0.15f;

        [SerializeField] GripBinding[] bindings = new GripBinding[0];
        [Tooltip("The grip the hand holds (the stick's AimStick, the throttle's KitLever): the controls move only while it is selected.")]
        [SerializeField] XRBaseInteractable holder;
        [Tooltip("The holding hand's actions, from Mech.inputactions' Grips map.")]
        [SerializeField] InputActionReference trigger, primary, secondary, stick, stickClick;

        Vector3[] _restPos;
        Quaternion[] _restRot;
        Vector3[] _out;     // out, in the control's parent frame
        Vector3[] _towardZ; // the grip's +Z square to out (stick forward)
        Vector3[] _towardX; // the grip's +X square to out (stick right)
        float[] _spin;
        bool _hasFlip;
        bool _lastSecondary;
        bool _ready;

        /// <summary>The flip toggle is up (+amount). Starts off (-amount).</summary>
        public bool ToggleOn { get; private set; }

        void Awake() => Init();

        void OnEnable()
        {
            Enable(trigger, true);
            Enable(primary, true);
            Enable(secondary, true);
            Enable(stick, true);
            Enable(stickClick, true);
        }

        void OnDisable()
        {
            Enable(trigger, false);
            Enable(primary, false);
            Enable(secondary, false);
            Enable(stick, false);
            Enable(stickClick, false);
        }

        void Update()
        {
            var input = new GripInputs
            {
                Trigger = trigger != null && trigger.action != null ? trigger.action.ReadValue<float>() : 0f,
                Primary = Pressed(primary),
                Secondary = Pressed(secondary),
                StickClick = Pressed(stickClick),
                Stick = stick != null && stick.action != null ? stick.action.ReadValue<Vector2>() : Vector2.zero,
            };
            Pose(input, holder != null && holder.isSelected, Time.deltaTime);
        }

        static void Enable(InputActionReference r, bool on)
        {
            if (r == null || r.action == null) return;
            if (on) r.action.Enable();
            else r.action.Disable();
        }

        static bool Pressed(InputActionReference r) => r != null && r.action != null && r.action.IsPressed();

        void Init()
        {
            if (_ready) return;
            _ready = true;
            int n = bindings.Length;
            _restPos = new Vector3[n];
            _restRot = new Quaternion[n];
            _out = new Vector3[n];
            _towardZ = new Vector3[n];
            _towardX = new Vector3[n];
            _spin = new float[n];
            for (int i = 0; i < n; i++)
            {
                Transform t = bindings[i].control;
                if (t == null) continue;
                _restPos[i] = t.localPosition;
                _restRot[i] = t.localRotation;
                var mf = t.GetComponent<MeshFilter>();
                Vector3 centre = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.up;
                Vector3 o = (t.localRotation * Vector3.Scale(t.localScale, centre)).normalized;
                _out[i] = o;
                _towardZ[i] = Vector3.ProjectOnPlane(Vector3.forward, o).normalized;
                _towardX[i] = Vector3.ProjectOnPlane(Vector3.right, o).normalized;
                if (bindings[i].motion == GripMotion.Flip) _hasFlip = true;
            }

            ApplyAll(default, false, 0f);
        }

        /// <summary>
        /// Poses every control for this frame's <paramref name="input"/>; <paramref name="held"/> false
        /// rests what springs and ignores the inputs. The toggle flips on Y going down while held only.
        /// </summary>
        public void Pose(in GripInputs input, bool held, float dt)
        {
            Init();
            bool press = held && input.Secondary && !_lastSecondary;
            _lastSecondary = input.Secondary;
            if (press && _hasFlip) ToggleOn = !ToggleOn;
            ApplyAll(input, held, dt);
        }

        void ApplyAll(in GripInputs input, bool held, float dt)
        {
            for (int i = 0; i < bindings.Length; i++)
            {
                Transform t = bindings[i].control;
                if (t == null) continue;
                float amount = bindings[i].amount;
                Vector3 pos = _restPos[i];
                Quaternion rot = _restRot[i];
                switch (bindings[i].motion)
                {
                    case GripMotion.Pull:
                        rot = Quaternion.AngleAxis(amount * Value(bindings[i].input, input, held), Vector3.right) * rot;
                        break;
                    case GripMotion.Press:
                        pos -= _out[i] * (amount * Value(bindings[i].input, input, held));
                        break;
                    case GripMotion.Tilt:
                    {
                        Vector2 s = held ? Dead(input.Stick) : Vector2.zero;
                        Vector3 toward = _towardX[i] * s.x + _towardZ[i] * s.y;
                        float mag = s.magnitude;
                        if (mag > 0f && toward.sqrMagnitude > 1e-12f)
                            rot = Quaternion.AngleAxis(amount * mag, Vector3.Cross(_out[i], toward).normalized) * rot;
                        break;
                    }
                    case GripMotion.Flip:
                        rot *= Quaternion.AngleAxis(ToggleOn ? amount : -amount, Vector3.right);
                        break;
                    case GripMotion.Spin:
                        if (held) _spin[i] = Mathf.Repeat(_spin[i] + amount * DeadAxis(input.Stick.x) * dt, 360f);
                        rot = Quaternion.AngleAxis(_spin[i], _out[i]) * rot;
                        break;
                }

                t.SetLocalPositionAndRotation(pos, rot);
            }
        }

        static float Value(GripInput which, in GripInputs input, bool held)
        {
            if (!held) return 0f;
            switch (which)
            {
                case GripInput.Trigger: return Mathf.Clamp01(input.Trigger);
                case GripInput.Primary: return input.Primary ? 1f : 0f;
                case GripInput.Secondary: return input.Secondary ? 1f : 0f;
                case GripInput.StickClick: return input.StickClick ? 1f : 0f;
                case GripInput.StickX: return DeadAxis(input.Stick.x);
                default: return Dead(input.Stick).magnitude;
            }
        }

        // The thumbstick clamped to its circle, nothing inside the deadzone, full at the rim.
        static Vector2 Dead(Vector2 s)
        {
            float m = s.magnitude;
            if (m <= Deadzone) return Vector2.zero;
            return s * ((Mathf.Min(m, 1f) - Deadzone) / (1f - Deadzone) / m);
        }

        static float DeadAxis(float x)
        {
            float a = Mathf.Abs(x);
            if (a <= Deadzone) return 0f;
            return Mathf.Sign(x) * (Mathf.Min(a, 1f) - Deadzone) / (1f - Deadzone);
        }
    }
}
