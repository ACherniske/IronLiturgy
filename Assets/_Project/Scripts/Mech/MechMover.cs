using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Drives the mech each frame: the throttle's notch sets the speed model's target, and the
    /// CharacterController moves the mech along its forward axis (so walls stop it). While the
    /// pilot holds the throttle, the turn stick pivots the mech and the dash button fires a roller dash.
    /// </summary>
    public class MechMover : MonoBehaviour
    {
        const float Gravity = 9.81f;

        [SerializeField] CharacterController controller;
        [SerializeField] ThrottleLever throttle;
        [SerializeField] MechHaptics haptics;
        [SerializeField] InputActionReference turnAction;
        [SerializeField] InputActionReference dashAction;

        [Tooltip("Plays the turn footfalls, snap thud, dash whine and overheat buzz. Created at runtime if empty.")]
        [SerializeField] AudioSource sfx;

        AudioClip _footfall;
        AudioClip _slam;
        AudioClip _whine;
        AudioClip _buzz;
        DriveControls _drive;

        public MechMotion Motion { get; private set; }
        public PivotTurn Turn { get; private set; }

        /// <summary>Yaw applied this frame in degrees; positive turns right.</summary>
        public float YawDeltaThisFrame { get; private set; }

        /// <summary>True on the frame a snap turn happened.</summary>
        public bool SnappedThisFrame { get; private set; }

        void Awake()
        {
            Motion = new MechMotion(new DashHeat());
            Turn = new PivotTurn();
            _drive = new DriveControls(Turn, Motion);

            // Cockpit parts (the throttle grip, later the stick and purge handle) need solid
            // colliders for the hands to grab them; keep the mech's own body from bumping into them.
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c != controller)
                {
                    Physics.IgnoreCollision(controller, c);
                }
            }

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
        }

        void OnEnable()
        {
            // Unity objects: compare with != null, not ?., so unassigned references are caught.
            if (turnAction != null) turnAction.action.Enable();
            if (dashAction != null) dashAction.action.Enable();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float stickX = turnAction != null ? turnAction.action.ReadValue<Vector2>().x : 0f;
            bool dashPressed = dashAction != null && dashAction.action.WasPressedThisFrame();

            var frame = _drive.Update(throttle.IsHeld, stickX, dashPressed, throttle.Step, dt);

            YawDeltaThisFrame = frame.Yaw;
            SnappedThisFrame = frame.Snapped;
            if (frame.Yaw != 0f)
            {
                transform.Rotate(Vector3.up, frame.Yaw, Space.World);
            }

            PlayFeedback(frame);

            Motion.Tick(throttle.Step, dt);
            controller.Move(transform.forward * (Motion.Speed * dt) + Vector3.down * (Gravity * dt));
        }

        void PlayFeedback(DriveFrame frame)
        {
            if (frame.Step != Foot.None)
            {
                sfx.PlayOneShot(_footfall, 0.8f);
                Pulse(frame.Step == Foot.Left ? Hand.Left : Hand.Right, 0.35f, 0.08f);
            }

            if (frame.Snapped)
            {
                sfx.PlayOneShot(_slam);
                Pulse(Hand.Left, 0.6f, 0.1f);
            }

            if (frame.Dash == DashOutcome.Started)
            {
                sfx.PlayOneShot(_whine);
                Pulse(Hand.Left, 0.5f, 0.3f);
                Pulse(Hand.Right, 0.5f, 0.3f);
            }
            else if (frame.Dash == DashOutcome.Refused)
            {
                sfx.PlayOneShot(_buzz);
            }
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
