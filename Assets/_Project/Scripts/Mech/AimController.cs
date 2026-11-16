using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Turns the aim stick into motion each frame, after <see cref="MechMover"/> has turned the
    /// hull: the stick swings the arm cannon inside its window, pushing past a yaw stop twists
    /// the torso (the cockpit rides on it), and the head can nudge the aim. Both guns converge
    /// on one point along the aim at the set range. A servo whir follows the motion; the arm
    /// and torso stops knock.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class AimController : MonoBehaviour
    {
        [SerializeField] MechMover mover;
        [SerializeField] AimStick stick;
        [Tooltip("Twists about its own up axis against the hull. Carries the cockpit and the arm.")]
        [SerializeField] Transform torso;
        [Tooltip("The pilot's design eye: aim lines and the rangefinder start here.")]
        [SerializeField] Transform eyePoint;
        [SerializeField] Transform armPivot;
        [Tooltip("The Main Camera: the pilot's head.")]
        [SerializeField] Transform head;
        [Tooltip("What the rangefinder sees (Default | Target). Used from Task 8.")]
        [SerializeField] LayerMask rangeMask;
        [Tooltip("Off: pull the stick back to aim up. On: push forward to aim up.")]
        [SerializeField] bool invertPitch;

        [Header("Inputs (right hand, count only while the aim stick is held)")]
        [SerializeField] InputActionReference fireAction;
        [SerializeField] InputActionReference laseAction;
        [SerializeField] InputActionReference rangeStickAction;
        [SerializeField] InputActionReference rangeModeAction;
        [Tooltip("B (the Recenter action): with the stick in hand it winds the torso back to centre.")]
        [SerializeField] InputActionReference returnTorsoAction;

        [Header("Feedback")]
        [Tooltip("Looping servo whir, 3D at the right shoulder. Created at runtime if empty.")]
        [SerializeField] AudioSource servo;
        [Tooltip("Plays the torso-stop thud in the cockpit. Created at runtime if empty.")]
        [SerializeField] AudioSource knock;
        [SerializeField] MechHaptics haptics;
        [SerializeField] float servoMaxVolume = 0.5f;

        [Header("Arm window")]
        [SerializeField] float yawLimit = 20f;
        [SerializeField] float pitchMin = -10f;
        [SerializeField] float pitchMax = 20f;
        [SerializeField] float armDegreesPerSecond = 45f;
        [SerializeField] float deadzone = 0.15f;

        [Header("Torso twist")]
        [SerializeField] float twistLimit = 45f;
        [SerializeField] float twistDegreesPerSecond = 30f;
        [SerializeField] float twistEaseSeconds = 0.25f;
        [Tooltip("Hull turn rate plus twist rate stays within this (comfort).")]
        [SerializeField] float viewRateCap = 35f;

        [Header("Head nudge and lock")]
        [SerializeField] float lockCone = 4f;
        [SerializeField] float releaseCone = 6f;
        [SerializeField] float breakStick = 0.7f;
        [SerializeField] float rearmStick = 0.5f;
        [SerializeField] float pullDegreesPerSecond = 90f;

        readonly AimControls _controls = new AimControls();
        readonly ServoFeedback _servoFeedback = new ServoFeedback();
        readonly CentreDetent _detent = new CentreDetent();
        AudioClip _whir;
        AudioClip _thud;
        AudioClip _click;
        Vector2 _lastArmAim;

        public AimSwing Swing { get; private set; }
        public GazeLock Lock { get; private set; }
        public RangeSetting Range { get; private set; }

        /// <summary>This frame's right-hand aim inputs (default while the stick is not held).</summary>
        public AimInput Input { get; private set; }

        /// <summary>Head-forward as (yaw, pitch) against the torso.</summary>
        public Vector2 Gaze { get; private set; }

        /// <summary>Where the arm points, (yaw, pitch) against the torso: the effective aim inside the arm window.</summary>
        public Vector2 ArmAim { get; private set; }

        /// <summary>The point both guns converge on.</summary>
        public Vector3 AimPointWorld { get; private set; }

        /// <summary>Torso twist applied this frame in degrees; positive twists right.</summary>
        public float TwistDeltaThisFrame { get; private set; }

        void Awake()
        {
            Swing = new AimSwing();
            Lock = new GazeLock();
            Range = new RangeSetting();
            PushSettings();

            if (servo == null)
            {
                servo = (armPivot != null ? armPivot.gameObject : gameObject).AddComponent<AudioSource>();
                servo.spatialBlend = 1f;
            }

            if (knock == null)
            {
                knock = gameObject.AddComponent<AudioSource>();
                knock.spatialBlend = 0f;   // the pilot sits inside the torso; keep it in-head
            }

            knock.playOnAwake = false;
            _whir = MechSounds.ServoWhir();
            _thud = MechSounds.TorsoStopThud();
            _click = MechSounds.DetentClick();
            servo.playOnAwake = false;
            servo.clip = _whir;
            servo.loop = true;
            servo.volume = 0f;
        }

        void OnValidate() => PushSettings();

        void OnEnable()
        {
            // No InputActionManager lists Mech.inputactions, so enable what this reads.
            if (fireAction != null) fireAction.action.Enable();
            if (laseAction != null) laseAction.action.Enable();
            if (rangeStickAction != null) rangeStickAction.action.Enable();
            if (rangeModeAction != null) rangeModeAction.action.Enable();
            if (returnTorsoAction != null) returnTorsoAction.action.Enable();
            if (servo != null && _whir != null) servo.Play();   // loops silently while still
        }

        void OnDisable()
        {
            TwistDeltaThisFrame = 0f;
            if (servo != null) servo.Stop();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            TwistDeltaThisFrame = 0f;

            // A paused frame moves nothing (and the hull's rate below would divide by 0).
            if (!(dt > 0f))
            {
                Input = default;   // a press from before the pause must not repeat every paused frame
                return;
            }

            bool held = stick != null && stick.IsHeld;
            Input = _controls.Update(
                held,
                stick != null ? stick.Tilt : Vector2.zero,
                Pressed(fireAction),
                Pressed(laseAction),
                rangeStickAction != null ? rangeStickAction.action.ReadValue<Vector2>().y : 0f,
                Pressed(rangeModeAction),
                Pressed(returnTorsoAction));

            if (Input.ReturnTorso)
            {
                Swing.ReturnToCentre();
            }

            Vector2 tilt = Input.Tilt;
            var swingStick = new Vector2(tilt.x, invertPitch ? tilt.y : -tilt.y);
            float hullRate = mover != null ? mover.YawDeltaThisFrame / dt : 0f;

            TwistDeltaThisFrame = Swing.Update(swingStick, hullRate, dt);
            torso.localRotation = Quaternion.Euler(0f, Swing.Twist, 0f);

            Gaze = AimMath.YawPitch(torso.InverseTransformDirection(head.forward));
            Lock.Update(Swing.Aim, Gaze, false, Vector2.zero, false, Mathf.Min(1f, tilt.magnitude), dt);
            Range.Tick(-1f, dt);

            // The head can nudge the aim a little past the window; the arm stops at its stops.
            ArmAim = Swing.Clamp(Lock.Aim);
            PointArm();
            PlayFeedback(dt);
        }

        void PointArm()
        {
            Vector3 eye = torso.InverseTransformPoint(eyePoint.position);
            Vector3 aimPoint = Convergence.AimPoint(eye, ArmAim, Range.Current);
            Vector3 pivot = torso.InverseTransformPoint(armPivot.position);
            Vector3 dir = Convergence.ArmDirection(pivot, aimPoint);

            armPivot.rotation = torso.rotation * Quaternion.LookRotation(dir, Vector3.up);
            AimPointWorld = torso.TransformPoint(aimPoint);
        }

        void PlayFeedback(float dt)
        {
            float armRate = (ArmAim - _lastArmAim).magnitude / dt;
            _lastArmAim = ArmAim;

            _servoFeedback.Update(
                armRate,
                Swing.TwistRate,
                Mathf.Abs(Swing.Aim.x) >= Swing.YawLimit,
                Mathf.Abs(Swing.Twist) >= Swing.TwistLimit);

            float level = _servoFeedback.Level;
            servo.volume = level * servoMaxVolume;
            servo.pitch = Mathf.Lerp(0.8f, 1.25f, level);

            if (_servoFeedback.ArmStopHit)
            {
                Pulse(Hand.Right, 0.25f, 0.05f);
            }

            // The centre detent: a light click as the torso lines up with the legs again.
            if (_detent.Update(Swing.Twist))
            {
                knock.PlayOneShot(_click, 0.6f);
                Pulse(Hand.Right, 0.15f, 0.03f);
            }

            if (_servoFeedback.TwistStopHit)
            {
                knock.PlayOneShot(_thud);
                Pulse(Hand.Left, 0.3f, 0.08f);
                Pulse(Hand.Right, 0.3f, 0.08f);
            }
        }

        static bool Pressed(InputActionReference action)
        {
            return action != null && action.action.WasPressedThisFrame();
        }

        void Pulse(Hand hand, float amplitude, float duration)
        {
            if (haptics != null)
            {
                haptics.Pulse(hand, amplitude, duration);
            }
        }

        void PushSettings()
        {
            if (Swing != null)
            {
                Swing.YawLimit = yawLimit;
                Swing.PitchMin = pitchMin;
                Swing.PitchMax = pitchMax;
                Swing.ArmDegreesPerSecond = armDegreesPerSecond;
                Swing.Deadzone = deadzone;
                Swing.TwistLimit = twistLimit;
                Swing.TwistDegreesPerSecond = twistDegreesPerSecond;
                Swing.TwistEaseSeconds = twistEaseSeconds;
                Swing.ViewRateCap = viewRateCap;
            }

            if (Lock != null)
            {
                Lock.LockCone = lockCone;
                Lock.ReleaseCone = releaseCone;
                Lock.BreakStick = breakStick;
                Lock.RearmStick = rearmStick;
                Lock.PullDegreesPerSecond = pullDegreesPerSecond;
            }

            _servoFeedback.ArmFullRate = armDegreesPerSecond;
            _servoFeedback.TwistFullRate = twistDegreesPerSecond;
        }
    }
}
