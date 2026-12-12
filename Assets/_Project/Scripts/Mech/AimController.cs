using System;
using System.Collections.Generic;
using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Turns the aim stick into motion each frame, after <see cref="MechMover"/> has turned the
    /// legs. Left-right tilt twists the torso (the cockpit rides on it); with the default yaw
    /// window of 0 the gun is pinned to the torso, and a wider window swings the arm first.
    /// With head-led pitch (default) the gun's pitch follows the head and a forward-back flick
    /// steps the range; with it off, forward-back tilt raises and lowers the gun. The head can
    /// nudge the aim. Both guns
    /// converge on one point along the aim at the set range. In Modern drive the legs step
    /// round when the torso reaches its twist stop, so the view keeps turning. A servo whir
    /// follows the motion; the arm stops and (Classic) the torso stops knock.
    /// Looking at a <see cref="Lockable"/> inside the arm's reach locks the aim onto it; the
    /// rangefinder then measures to it (otherwise along the aim) and sets the gun range in Auto.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class AimController : MonoBehaviour
    {
        [SerializeField] MechMover mover;
        [SerializeField] AimStick stick;
        [Tooltip("Main power: unpowered, the stick and buttons do nothing and the servo is silent. Empty = always powered.")]
        [SerializeField] MechPower power;
        [Tooltip("Twists about its own up axis against the hull. Carries the cockpit and the arm.")]
        [SerializeField] Transform torso;
        [Tooltip("The pilot's design eye: aim lines and the rangefinder start here.")]
        [SerializeField] Transform eyePoint;
        [SerializeField] Transform armPivot;
        [Tooltip("The Main Camera: the pilot's head.")]
        [SerializeField] Transform head;
        [Tooltip("What the gaze ray and the rangefinder see (Default | Target).")]
        [SerializeField] LayerMask rangeMask;
        [Tooltip("Farthest the gaze ray and the rangefinder reach (m).")]
        [SerializeField] float sightRange = 200f;
        [Tooltip("Head-led pitch (default): the stick swings yaw only, the gun's pitch follows the head, and a flick of the stick forward or back steps the range. Off: the stick pitches the gun.")]
        [SerializeField] bool pitchFromHead = true;
        [Tooltip("Head-led pitch: degrees below the lowest gun pitch past which the head is reading the cockpit and the gun holds its pitch.")]
        [SerializeField] float headHoldBelow = 5f;
        [Tooltip("Head-led pitch: seconds for the gun to cover about two thirds of the way to the head's pitch.")]
        [SerializeField] float headPitchSeconds = 0.6f;
        [Tooltip("Head-led pitch: the gun starts following only once the head is this many degrees away.")]
        [SerializeField] float headStartBand = 2f;
        [Tooltip("Head-led pitch: looking more than this many degrees to the side of the gun holds its pitch.")]
        [SerializeField] float headFollowYawCone = 25f;
        [Tooltip("Stick pitch only (head-led pitch off). Off: pull the stick back to aim up. On: push forward to aim up.")]
        [SerializeField] bool invertPitch;

        [Header("Inputs (right hand, count only while the aim stick is held)")]
        [SerializeField] InputActionReference fireAction;
        [SerializeField] InputActionReference laseAction;
        [SerializeField] InputActionReference rangeStickAction;
        [SerializeField] InputActionReference rangeModeAction;
        [Tooltip("B (the ReturnTorso action): with the stick in hand it winds the torso back to centre.")]
        [SerializeField] InputActionReference returnTorsoAction;

        [Header("Feedback")]
        [Tooltip("Looping servo whir, 3D at the right shoulder. Created at runtime if empty.")]
        [SerializeField] AudioSource servo;
        [Tooltip("Plays the cockpit cues (torso-stop thud, detent, lock tones, range clicks). Created at runtime if empty.")]
        [SerializeField] AudioSource knock;
        [SerializeField] MechHaptics haptics;
        [SerializeField] float servoMaxVolume = 0.5f;

        [Header("Arm window")]
        [Tooltip("Stick yaw window either side. 0 pins the gun to the torso (default); 20 is the fallback window.")]
        [SerializeField] float yawLimit = 0f;
        [Tooltip("Arm yaw either side the lock, head nudge and toe-in may use beyond the stick window.")]
        [SerializeField] float armYawAllowance = 6f;
        [SerializeField] float pitchMin = -10f;
        [SerializeField] float pitchMax = 20f;
        [SerializeField] float armDegreesPerSecond = 45f;
        [SerializeField] float deadzone = 0.15f;

        [Header("Torso twist")]
        [SerializeField] float twistLimit = 90f;
        [SerializeField] float twistDegreesPerSecond = 30f;
        [SerializeField] float twistEaseSeconds = 0.25f;
        [Tooltip("Hull turn rate plus twist rate stays within this (comfort).")]
        [SerializeField] float viewRateCap = 35f;

        [Header("Head nudge and lock")]
        [Tooltip("Half width (yaw degrees) of the box round the stick's aim where the gaze takes over: nudges the aim, or locks a target it rests on. Outlined on the HUD. 0 = the round lock/release cones instead.")]
        [SerializeField] float zoneHalfYaw = 10f;
        [Tooltip("Half height (pitch degrees) of the take-over box.")]
        [SerializeField] float zoneHalfPitch = 5f;
        [Tooltip("Degrees past the box's edge the gaze must stray to leave it.")]
        [SerializeField] float zoneMargin = 2f;
        [Tooltip("With no box: the gaze takes over inside this cone round the aim.")]
        [SerializeField] float lockCone = 4f;
        [Tooltip("With no box: the gaze leaves past this cone. Also how far the gaze may stray off a locked target.")]
        [SerializeField] float releaseCone = 6f;
        [SerializeField] float breakStick = 0.7f;
        [SerializeField] float rearmStick = 0.5f;
        [SerializeField] float pullDegreesPerSecond = 90f;
        [Tooltip("Seconds for the aim to ease about two thirds of the way onto the gaze or a locked target (0 = snap at the pull rate).")]
        [SerializeField] float pullSeconds = 0.3f;   // owner, walk headset check 2026-11-28 (was 0.6)
        [Tooltip("A plate within this many degrees of the gaze is the one looked at, though the gaze ray misses it (the nearest wins).")]
        [SerializeField] float nearGazeDegrees = 2f;

        [Header("Torso assist")]
        [Tooltip("A plate the pilot looks at inside the take-over box, but past the gun's lock reach, turns the torso toward it (and a locked plate is kept inside the reach).")]
        [SerializeField] bool torsoAssist = true;
        [Tooltip("Seconds the plate must stay past the reach before the torso turns (a glance turns nothing).")]
        [SerializeField] float assistDelay = 0.3f;
        [Tooltip("The turn rate is the degrees still to go over this (an ease into the stop), capped at the twist rate.")]
        [SerializeField] float assistSeconds = 0.5f;
        [Tooltip("Degrees inside the lock reach the torso brings the plate to.")]
        [SerializeField] float assistInset = 1f;

        readonly AimControls _controls = new AimControls();
        readonly ServoFeedback _servoFeedback = new ServoFeedback();
        readonly CentreDetent _detent = new CentreDetent();
        readonly LockTracker<Lockable> _tracker = new LockTracker<Lockable>();
        AudioClip _whir;
        AudioClip _thud;
        AudioClip _click;
        AudioClip _lockTone;
        AudioClip _lockLost;
        AudioClip _rangeClick;
        AudioClip _laseChirp;
        AudioClip _buzz;
        Vector2 _lastArmAim;
        float _lastTwist;
        float _lastInverseRange;

        /// <summary>What the gaze ray and the rangefinder see (Default | Target); the cannon's shells hit the same.</summary>
        public LayerMask RangeMask => rangeMask;

        public AimSwing Swing { get; private set; }
        public GazeLock Lock { get; private set; }
        public RangeSetting Range { get; private set; }

        /// <summary>The target the aim is locked onto, or null.</summary>
        public Lockable LockedTarget => _tracker.Locked;

        /// <summary>A lock was taken (after the lock tone's frame).</summary>
        public event Action<Lockable> LockGained;

        /// <summary>The lock dropped.</summary>
        public event Action LockLost;

        /// <summary>This frame's rangefinder reading in metres, or -1 with no return.</summary>
        public float MeasuredRange { get; private set; } = -1f;

        /// <summary>This frame's right-hand aim inputs (default while the stick is not held).</summary>
        public AimInput Input { get; private set; }

        /// <summary>Head-forward as (yaw, pitch) against the torso.</summary>
        public Vector2 Gaze { get; private set; }

        /// <summary>Where the arm points, (yaw, pitch) against the torso: the effective aim inside the arm window.</summary>
        public Vector2 ArmAim { get; private set; }

        /// <summary>The point both guns converge on.</summary>
        public Vector3 AimPointWorld { get; private set; }

        /// <summary>World direction of the stick's aim from the eye: the centre of the gaze take-over box.</summary>
        public Vector3 StickAimDirectionWorld => torso.TransformDirection(AimMath.Direction(Swing.Aim));

        /// <summary>The torso's up: the take-over box's up (its sides run along yaw).</summary>
        public Vector3 TorsoUp => torso.up;

        /// <summary>
        /// Change in torso twist this frame in degrees, positive right, including the change from
        /// the legs turning underneath (so leg yaw plus this is the view's turn).
        /// </summary>
        public float TwistDeltaThisFrame { get; private set; }

        AimMode _mode;
        float _lockScale = 1f;

        /// <summary>
        /// The AIM setting. Stick only: no head lock, nudge or torso assist, the stick pitches the gun
        /// and a forward-back flick does not step the range. Back to stick + head lock restores the
        /// Inspector's head-led pitch. A value pushed at run time wins over the Inspector.
        /// </summary>
        public AimMode Mode
        {
            get => _mode;
            set
            {
                _mode = value;
                PushSettings();
            }
        }

        /// <summary>The INVERT PITCH setting: stick pitch only; on, push forward to aim up.</summary>
        public bool InvertPitch
        {
            get => invertPitch;
            set => invertPitch = value;
        }

        /// <summary>
        /// The LOCK CONE setting: multiplies the take-over box (half yaw, half pitch, margin) and the
        /// lock and release cones. 1 is the Inspector's sizes; anything not above 0 (or not finite) is 1.
        /// </summary>
        public float LockScale
        {
            get => _lockScale;
            set
            {
                _lockScale = value > 0f && !float.IsInfinity(value) ? value : 1f;
                PushSettings();
            }
        }

        /// <summary>The TWIST setting: smooth or snap torso twist (passed to <see cref="AimSwing.TwistMode"/>).</summary>
        public TurnMode TwistMode
        {
            get { Init(); return Swing.TwistMode; }
            set { Init(); Swing.TwistMode = value; }
        }

        /// <summary>Degrees of one snap twist step (passed to <see cref="AimSwing.SnapDegrees"/>).</summary>
        public float SnapDegrees
        {
            get { Init(); return Swing.SnapDegrees; }
            set { Init(); Swing.SnapDegrees = value; }
        }

        /// <summary>
        /// True on the frame a snap twist stepped the torso (or, at the stop in Modern, the legs). The
        /// thud plays; the vignette counts it as a snap. Never true on a dead or paused frame.
        /// </summary>
        public bool SnappedThisFrame { get; private set; }

        bool _ready;

        void Awake() => Init();

        /// <summary>Builds the aim once: from Awake in play, or on first use in an EditMode test.</summary>
        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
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
            _lockTone = MechSounds.LockTone();
            _lockLost = MechSounds.LockLost();
            _rangeClick = MechSounds.RangeClick();
            _laseChirp = MechSounds.LaseChirp();
            _buzz = MechSounds.OverheatBuzz();
            _lastInverseRange = 1f / Range.Current;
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
            Input = default;   // a trigger held as it was disabled must not keep firing (P2E-1)
            TwistDeltaThisFrame = 0f;
            if (servo != null) servo.Stop();
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>One frame of aiming (Update calls it; EditMode tests call it with their own dt).</summary>
        public void Tick(float dt)
        {
            Init();
            TwistDeltaThisFrame = 0f;
            SnappedThisFrame = false;

            // A paused frame moves nothing (and the hull's rate below would divide by 0).
            if (!(dt > 0f))
            {
                Input = default;   // a press from before the pause must not repeat every paused frame
                return;
            }

            // Dead until start-up: the stick and the buttons do nothing (no swing, twist, lock, lase,
            // range change or B torso return) and the servo stays quiet; the arm and torso stay put.
            // It stays enabled so the lock and HUD bookkeeping carry on.
            bool powered = power == null || power.Powered;
            bool held = powered && stick != null && stick.IsHeld;
            Input = _controls.Update(
                held,
                held ? stick.Tilt : Vector2.zero,
                powered && Pressed(fireAction),
                powered && Pressed(laseAction),
                powered && rangeStickAction != null ? rangeStickAction.action.ReadValue<Vector2>().y : 0f,
                powered && Pressed(rangeModeAction),
                powered && Pressed(returnTorsoAction));

            bool modern = mover != null && mover.Scheme == DriveScheme.Modern;

            // In Modern, B waits while the left hand drives: the legs are already chasing the stick.
            if (Input.ReturnTorso && !(modern && mover.MoveStickTilted))
            {
                Swing.ReturnToCentre();
            }

            Vector2 tilt = Input.Tilt;
            var swingStick = new Vector2(tilt.x, invertPitch ? tilt.y : -tilt.y);

            // Modern: the legs never turn the view, so the comfort cap sees only the twist.
            float hullRate = modern ? 0f : mover != null ? mover.YawDeltaThisFrame / dt : 0f;
            Swing.LegsFollowAtStop = modern;

            // Dead: the arm and torso stay where they are (a B return under way stops too).
            if (powered)
            {
                Swing.Update(swingStick, hullRate, dt);
                SnappedThisFrame = Swing.SnappedThisFrame;
            }

            TwistDeltaThisFrame = Swing.Twist - _lastTwist;
            _lastTwist = Swing.Twist;
            torso.localRotation = Quaternion.Euler(0f, Swing.Twist, 0f);

            // At the twist stop the legs step round so the torso, and the view, keep turning. A snap
            // step's overflow is a snap for the legs too, so the gait lands it as one (owner, 2026-12-05).
            if (modern)
            {
                mover.TurnLegs(powered ? Swing.LegDrag : 0f, SnappedThisFrame);
            }

            Gaze = AimMath.YawPitch(torso.InverseTransformDirection(head.forward));

            // Head-led pitch: the gun's pitch follows the head (a lock below overrides it).
            if (powered)
            {
                Swing.FollowHeadPitch(Gaze, dt);
            }


            // The lock is handed the target under the gaze (while locked, the locked target);
            // a hop to another target drops the lock for a frame so it is never silent.
            // While locked, the stick's aim is parked on the lock's aim before the lock updates, so
            // if the lock drops this frame its free aim (the stick's) is where the gun already is.
            if (Lock.State == AimState.Locked)
            {
                Swing.HoldAim(Lock.Aim);
            }

            // Dead, or stick only: nothing is offered, so nothing locks, the torso assist has nothing to
            // turn toward, and a held lock drops (silently when dead, below).
            Lockable offered = _tracker.Offer(powered && _mode != AimMode.StickOnly ? Candidate() : null);
            bool hasTarget = offered != null;
            Vector2 targetAim = hasTarget
                ? AimMath.YawPitch(torso.InverseTransformDirection(offered.AimPoint - eyePoint.position))
                : Vector2.zero;
            // A held lock keeps the arm's full reach; a new one must start a degree inside it, so a
            // target near the edge does not flicker locked and lost (review R4).
            bool inReach = hasTarget && (Lock.State == AimState.Locked
                ? Swing.InArmReach(targetAim)
                : Swing.InGainReach(targetAim));
            Lock.Update(Swing.Aim, Gaze, hasTarget, targetAim, inReach, Swing.StickStrength(tilt), dt);
            bool locked = Lock.State == AimState.Locked;
            LockChange change = _tracker.Settle(locked);

            // While locked the stick's aim follows the lock inside the stick's window, so the stick
            // pins and twists the torso as it does unlocked; the hold above covers a dropped lock.
            if (locked)
            {
                Swing.SetAim(Lock.Aim);
            }

            // The head can nudge the aim a little past the window; the arm stops at its stops.
            ArmAim = Swing.ClampArm(Lock.Aim);

            // Torso assist (owner ruling 2026-11-28): a plate looked at inside the take-over box but
            // past the gun's lock reach turns the torso toward it, from the next frame; AimSwing
            // waits out a glance and eases the turn. A locked plate is kept inside the reach.
            bool nudging = Lock.State == AimState.Nudge;
            bool inBox = Lock.ZoneHalfYaw > 0f && Lock.ZoneHalfPitch > 0f
                ? Lock.InZone(Gaze, Swing.Aim, nudging)
                : nudging;
            Swing.SetTwistAssist(powered && torsoAssist && hasTarget && (locked || inBox) ? targetAim.x : float.NaN);

            MeasuredRange = Measure(locked);
            bool clicked = false;
            if (Input.ToggleMode)
            {
                Range.ToggleMode();
                clicked = true;
            }

            if (Input.RangeStep != 0 && Range.Step(Input.RangeStep))
            {
                clicked = true;
            }

            int lase = Input.Lase ? (Range.Lase(MeasuredRange) ? 1 : -1) : 0;
            if (powered)
            {
                Range.Tick(MeasuredRange, dt);
            }


            PointArm();
            PlayFeedback(dt);
            PlayCues(change, clicked, lase, quiet: !powered);
        }

        /// <summary>The locked target while it can still be locked; otherwise a lockable target under the gaze.</summary>
        Lockable Candidate()
        {
            // Unity objects: != null also catches a destroyed target.
            Lockable current = _tracker.Locked;
            if (current != null && current.IsLockable)
            {
                return current;
            }

            if (Physics.Raycast(head.position, head.forward, out RaycastHit hit, sightRange, rangeMask, QueryTriggerInteraction.Ignore))
            {
                Lockable found = hit.collider.GetComponentInParent<Lockable>();
                if (found != null && found.IsLockable)
                {
                    return found;
                }
            }

            return NearGaze();
        }

        readonly List<Lockable> _near = new List<Lockable>();
        readonly List<Vector2> _nearAims = new List<Vector2>();

        /// <summary>The lockable plate nearest the gaze within <c>nearGazeDegrees</c> that the eye can see; null if none (owner ruling 2026-11-28).</summary>
        Lockable NearGaze()
        {
            _near.Clear();
            _nearAims.Clear();
            Vector3 eye = eyePoint.position;
            IReadOnlyList<Lockable> all = Lockable.All;
            for (int i = 0; i < all.Count; i++)
            {
                Lockable p = all[i];
                if (p == null || !p.IsLockable) continue;
                Vector3 to = p.AimPoint - eye;
                if (to.sqrMagnitude > sightRange * sightRange) continue;
                _near.Add(p);
                _nearAims.Add(AimMath.YawPitch(torso.InverseTransformDirection(to)));
            }

            int best = GazePick.Nearest(Gaze, _nearAims, nearGazeDegrees);
            if (best < 0) return null;

            // Only a plate the eye can see: the first thing on the line to it must be the plate.
            Lockable pick = _near[best];
            Vector3 line = pick.AimPoint - eye;
            if (Physics.Raycast(eye, line, out RaycastHit hit, line.magnitude, rangeMask, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Lockable>() != pick)
            {
                return null;
            }

            return pick;
        }

        /// <summary>Locked: the distance to the target. Otherwise a ray from the eye along the aim; -1 with no return.</summary>
        float Measure(bool locked)
        {
            Lockable target = _tracker.Locked;
            if (locked && target != null)
            {
                return Vector3.Distance(eyePoint.position, target.AimPoint);
            }

            Vector3 dir = torso.TransformDirection(AimMath.Direction(ArmAim));
            return Physics.Raycast(eyePoint.position, dir, out RaycastHit hit, sightRange, rangeMask, QueryTriggerInteraction.Ignore)
                ? hit.distance
                : -1f;
        }

        // quiet: a dead mech raises the lock events (bookkeeping) without a tone or a pulse.
        void PlayCues(LockChange change, bool clicked, int lase, bool quiet = false)
        {
            if (change == LockChange.Gained)
            {
                if (!quiet)
                {
                    knock.PlayOneShot(_lockTone);
                    Pulse(Hand.Right, 0.4f, 0.06f);
                }

                LockGained?.Invoke(_tracker.Locked);
            }
            else if (change == LockChange.Lost)
            {
                if (!quiet) knock.PlayOneShot(_lockLost);
                LockLost?.Invoke();
            }

            if (clicked)
            {
                knock.PlayOneShot(_rangeClick);
                Pulse(Hand.Right, 0.2f, 0.03f);
            }

            if (lase > 0)
            {
                knock.PlayOneShot(_laseChirp);
            }
            else if (lase < 0)
            {
                knock.PlayOneShot(_buzz);
            }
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

            // The toe-in is slewing when the range moves faster than a quarter of the slew rate
            // (walking toward a plate changes it far slower than that, so it stays quiet).
            float inverseRange = 1f / Range.Current;
            bool slewing = Mathf.Abs(inverseRange - _lastInverseRange) > 0.25f * Range.InverseSlewPerSecond * dt;
            _lastInverseRange = inverseRange;

            // A pinned gun (window 0) has no arm stop; with the legs following there is no twist stop.
            _servoFeedback.Update(
                armRate,
                Swing.TwistRate,
                Swing.YawLimit > 0f && Mathf.Abs(Swing.Aim.x) >= Swing.YawLimit,
                !Swing.LegsFollowAtStop && Mathf.Abs(Swing.Twist) >= Swing.TwistLimit,
                slewing);

            float level = _servoFeedback.Level;
            servo.volume = power == null || power.Powered ? level * servoMaxVolume : 0f;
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

            // The torso stop, and each snap twist step, land with the thud.
            if (_servoFeedback.TwistStopHit || SnappedThisFrame)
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

        // The Inspector's values plus the ones pushed at run time (Mode, LockScale), which win.
        void PushSettings()
        {
            bool stickOnly = _mode == AimMode.StickOnly;
            bool headPitch = pitchFromHead && !stickOnly;
            if (Swing != null)
            {
                Swing.YawLimit = yawLimit;
                Swing.ArmYawAllowance = armYawAllowance;
                Swing.PitchMin = pitchMin;
                Swing.PitchMax = pitchMax;
                Swing.ArmDegreesPerSecond = armDegreesPerSecond;
                Swing.Deadzone = deadzone;
                Swing.TwistLimit = twistLimit;
                Swing.TwistDegreesPerSecond = twistDegreesPerSecond;
                Swing.TwistEaseSeconds = twistEaseSeconds;
                Swing.ViewRateCap = viewRateCap;
                Swing.PitchFollowsHead = headPitch;
                Swing.HeadHoldBelow = headHoldBelow;
                Swing.HeadPitchSeconds = headPitchSeconds;
                Swing.HeadStartBand = headStartBand;
                Swing.HeadFollowYawCone = headFollowYawCone;
                Swing.AssistDelay = assistDelay;
                Swing.AssistSeconds = assistSeconds;
                Swing.AssistInset = assistInset;
            }

            _controls.StickFlicksRange = headPitch;

            if (Lock != null)
            {
                Lock.Enabled = !stickOnly;
                Lock.ZoneHalfYaw = zoneHalfYaw * _lockScale;
                Lock.ZoneHalfPitch = zoneHalfPitch * _lockScale;
                Lock.ZoneMargin = zoneMargin * _lockScale;
                Lock.LockCone = lockCone * _lockScale;
                Lock.ReleaseCone = releaseCone * _lockScale;
                Lock.BreakStick = breakStick;
                Lock.RearmStick = rearmStick;
                Lock.PullDegreesPerSecond = pullDegreesPerSecond;
                Lock.PullSeconds = pullSeconds;
            }

            _servoFeedback.ArmFullRate = armDegreesPerSecond;
            _servoFeedback.TwistFullRate = twistDegreesPerSecond;
        }
    }
}
