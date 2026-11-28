using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronLiturgy.Mech
{
    /// <summary>How the left hand drives the mech.</summary>
    public enum DriveScheme
    {
        /// <summary>
        /// Default. The gear lever picks a gear; tilting the move stick walks that way as the
        /// pilot sees it, and the legs step round by themselves without turning the view.
        /// </summary>
        Modern,

        /// <summary>
        /// The original scheme: the lever is a set-and-hold throttle and the move stick's
        /// left-right tilt pivots the legs. Legs and torso are independent.
        /// </summary>
        Classic,
    }

    /// <summary>
    /// Drives the mech's legs each frame and moves it with the CharacterController (so walls stop it).
    /// Modern: the move stick and the gear feed <see cref="LegSteer"/>, the legs turn under a torso
    /// that holds its heading, and the mech walks along the legs' line, forward or backward.
    /// Classic: the throttle notch sets the speed and the move stick pivots the legs.
    /// X with the left hand on the move stick fires a roller dash in either scheme.
    /// </summary>
    public class MechMover : MonoBehaviour
    {
        const float Gravity = 9.81f;

        [SerializeField] DriveScheme scheme = DriveScheme.Modern;
        [SerializeField] CharacterController controller;
        [Tooltip("The gear lever (Modern) or throttle (Classic).")]
        [SerializeField] ThrottleLever throttle;
        [Tooltip("The left-hand grab-and-tilt stick.")]
        [SerializeField] AimStick moveStick;
        [Tooltip("Runs after this each frame; the legs turning under the torso are handed to it.")]
        [SerializeField] AimController aim;
        [SerializeField] MechHaptics haptics;
        [SerializeField] InputActionReference dashAction;
        [Tooltip("Main power: the mech drives only while powered and once the gear lever has passed through Stop. Empty = always powered.")]
        [SerializeField] MechPower power;

        [Tooltip("Plays the snap thud, dash whine and overheat buzz in the cockpit. Created at runtime if empty.")]
        [SerializeField] AudioSource sfx;
        [Tooltip("3D sources at the feet: footfalls and the leg servos play from where the legs really are.")]
        [SerializeField] AudioSource footLeft;
        [SerializeField] AudioSource footRight;
        [SerializeField] float legServoMaxVolume = 0.35f;

        AudioClip _footfall;
        AudioClip _slam;
        AudioClip _whine;
        AudioClip _buzz;
        AudioClip _legServo;
        DriveControls _drive;
        readonly MoveControls _moveControls = new MoveControls();
        readonly TurnSteps _dragSteps = new TurnSteps();
        float _legTurnThisFrame;
        bool _ready;
        readonly NeutralInterlock _interlock = new NeutralInterlock();

        public MechMotion Motion { get; private set; }
        public PivotTurn Turn { get; private set; }
        public LegSteer Legs { get; private set; }

        public DriveScheme Scheme => scheme;

        /// <summary>The gear lever's notch (Classic: the throttle notch).</summary>
        public ThrottleStep Gear => throttle != null ? throttle.Step : ThrottleStep.Stop;

        /// <summary>Modern: the left hand holds the move stick tilted past its deadzone (the legs are being driven).</summary>
        /// <summary>Powered, and the gear lever has passed through Stop since power-on: the mech may drive.</summary>
        public bool CanDrive { get; private set; }

        public bool MoveStickTilted =>
            scheme == DriveScheme.Modern && moveStick != null && moveStick.IsHeld &&
            moveStick.Tilt.magnitude >= Legs.Deadzone;

        /// <summary>Leg yaw applied this frame in degrees; positive turns right.</summary>
        public float YawDeltaThisFrame { get; private set; }

        /// <summary>True on the frame a snap turn happened (Classic).</summary>
        public bool SnappedThisFrame { get; private set; }

        void Awake() => Init();

        /// <summary>Builds the drive once: from Awake in play, or on first use in an EditMode test.</summary>
        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            Motion = new MechMotion(new DashHeat());
            Turn = new PivotTurn();
            Legs = new LegSteer();
            _drive = new DriveControls(Turn, Motion);

            // The mech body (layer MechBody) never collides with its own cockpit parts (MechParts):
            // that pair is switched off in the collision matrix, so it holds for parts added later too.

            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false;
                sfx.spatialBlend = 0f;   // the pilot sits inside the source; keep it in-head
            }

            _footfall = MechSounds.Footfall();
            _slam = MechSounds.SpikeSlam();
            _whine = MechSounds.RollerWhine();
            _buzz = MechSounds.OverheatBuzz();
            _legServo = MechSounds.ServoWhir();

            SetUpFoot(footLeft);
            SetUpFoot(footRight);
        }

        void SetUpFoot(AudioSource foot)
        {
            if (foot == null) return;
            foot.playOnAwake = false;
            foot.clip = _legServo;
            foot.loop = true;
            foot.volume = 0f;
            foot.pitch = 0.6f;   // heavier than the arm's servo
        }

        void OnEnable()
        {
            // Unity objects: compare with != null, not ?., so unassigned references are caught.
            if (dashAction != null) dashAction.action.Enable();
            if (footLeft != null && _legServo != null) footLeft.Play();   // loops silently while still
            if (footRight != null && _legServo != null) footRight.Play();
        }

        void OnDisable()
        {
            if (footLeft != null) footLeft.Stop();
            if (footRight != null) footRight.Stop();
        }

        void Update()
        {
            Tick(Time.deltaTime, dashAction != null && dashAction.action.WasPressedThisFrame());
        }

        /// <summary>One frame of driving (Update calls it; EditMode tests call it with their own dt).</summary>
        public void Tick(float dt, bool dashPressed = false)
        {
            Init();
            YawDeltaThisFrame = 0f;
            SnappedThisFrame = false;
            _legTurnThisFrame = 0f;

            // Dead until start-up, then held still until the gear lever has passed through Stop (the
            // neutral interlock). Meanwhile the drive runs as if in Stop with no hands on the controls,
            // so a moving mech ramps down to a stop; the lever and the stick still move and click.
            bool powered = power == null || power.Powered;
            CanDrive = _interlock.Update(powered, Gear);
            ThrottleStep gear = CanDrive ? Gear : ThrottleStep.Stop;
            bool moveHeld = CanDrive && moveStick != null && moveStick.IsHeld;
            Vector2 moveTilt = moveHeld ? moveStick.Tilt : Vector2.zero;
            dashPressed &= CanDrive;

            float targetSpeed;
            if (scheme == DriveScheme.Modern)
            {
                targetSpeed = UpdateModern(moveHeld, moveTilt, dashPressed, gear, dt);
            }
            else
            {
                // Classic: either hand-hold enables the pivot and the dash, as the throttle alone did.
                bool leverHeld = CanDrive && throttle != null && throttle.IsHeld;
                var frame = _drive.Update(leverHeld || moveHeld, moveHeld ? moveTilt.x : 0f, dashPressed, gear, dt);
                SnappedThisFrame = frame.Snapped;
                RotateLegs(frame.Yaw);
                PlayFeedback(frame.Step, frame.Snapped, frame.Dash);
                targetSpeed = ThrottleDetents.TargetSpeed(gear);
            }

            Motion.Tick(targetSpeed, dt);
            if (controller != null)
            {
                controller.Move(transform.forward * (Motion.Speed * dt) + Vector3.down * (Gravity * dt));
            }
        }

        void LateUpdate()
        {
            // Leg servos: louder the faster the legs turn (from the steering and from the torso dragging them).
            float dt = Time.deltaTime;
            float level = dt > 0f ? Mathf.Clamp01(Mathf.Abs(_legTurnThisFrame) / dt / Legs.TurnDegreesPerSecond) : 0f;
            if (footLeft != null) footLeft.volume = level * legServoMaxVolume;
            if (footRight != null) footRight.volume = level * legServoMaxVolume;
        }

        float UpdateModern(bool moveHeld, Vector2 moveTilt, bool dashPressed, ThrottleStep gear, float dt)
        {
            var input = _moveControls.Update(moveHeld, moveTilt, dashPressed);
            float twist = aim != null && aim.Swing != null ? aim.Swing.Twist : 0f;
            var leg = Legs.Update(input.Tilt, twist, GearSpeed(gear), dt);

            // The legs turn under the torso; the torso keeps its heading, so the view does not turn.
            // What the torso cannot take up at its stop the legs do not turn either.
            float leftOver = aim != null && aim.Swing != null
                ? aim.Swing.FollowLegs(leg.Yaw, input.Tilt.magnitude >= Legs.Deadzone)
                : 0f;
            RotateLegs(leg.Yaw - leftOver);

            var dash = DashOutcome.None;
            if (input.Dash && !Motion.IsDashing)
            {
                bool backward = Legs.WalkingBackward && input.Tilt.magnitude >= Legs.Deadzone;
                dash = Motion.RequestDash(backward ? -1f : 1f) ? DashOutcome.Started : DashOutcome.Refused;
            }

            PlayFeedback(leg.Step, false, dash);
            return leg.TargetSpeed;
        }

        /// <summary>
        /// Modern: turns the legs because the torso is on its twist stop and still turning
        /// (<see cref="AimSwing.LegDrag"/>). The torso turns with them, so the view keeps turning.
        /// Call every frame (0 included) so the turn footfalls keep count.
        /// </summary>
        public void TurnLegs(float degrees)
        {
            RotateLegs(degrees);
            var foot = _dragSteps.Update(degrees);
            if (foot != Foot.None) PlayFootfall(foot);
        }

        void RotateLegs(float degrees)
        {
            if (degrees == 0f) return;
            transform.Rotate(Vector3.up, degrees, Space.World);
            YawDeltaThisFrame += degrees;
            _legTurnThisFrame += degrees;
        }

        static float GearSpeed(ThrottleStep step)
        {
            // Stop and Reverse are neutral in Modern; reversing is done with the stick.
            return step == ThrottleStep.Walk || step == ThrottleStep.FastWalk ? ThrottleDetents.TargetSpeed(step) : 0f;
        }

        void PlayFeedback(Foot step, bool snapped, DashOutcome dash)
        {
            if (step != Foot.None)
            {
                PlayFootfall(step);
            }

            if (snapped)
            {
                sfx.PlayOneShot(_slam);
                Pulse(Hand.Left, 0.6f, 0.1f);
            }

            if (dash == DashOutcome.Started)
            {
                sfx.PlayOneShot(_whine);
                Pulse(Hand.Left, 0.5f, 0.3f);
                Pulse(Hand.Right, 0.5f, 0.3f);
            }
            else if (dash == DashOutcome.Refused)
            {
                sfx.PlayOneShot(_buzz);
            }
        }

        void PlayFootfall(Foot foot)
        {
            var source = foot == Foot.Left ? footLeft : footRight;
            (source != null ? source : sfx).PlayOneShot(_footfall, 0.8f);
            Pulse(foot == Foot.Left ? Hand.Left : Hand.Right, 0.35f, 0.08f);
        }

        void Pulse(Hand hand, float amplitude, float duration)
        {
            if (haptics != null)
            {
                haptics.Pulse(hand, amplitude, duration);
            }
        }
    }
}
