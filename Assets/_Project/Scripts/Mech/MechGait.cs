using System;
using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The walk felt from the seat. Reads the mover each frame (after the mover and the aim have
    /// run) and feeds the simulated gait; moves the Hips pivot with the slow hip motion (the whole
    /// torso, view included, rides it) and the Cabin pivot with the landing jolt (only the shell
    /// rides it); plays each landing from that foot's position with a pulse on both hands, harder on
    /// the foot's side; sings the swinging leg's servo; rumbles while rolling on a dash; and raises
    /// <see cref="Planted"/> for the cockpit props.
    /// </summary>
    // Before the default order: the hips and the cockpit are where this frame puts them before anything mounted in the
    // cockpit (the chains, the wires, the HUD) works out its own pose in LateUpdate.
    [DefaultExecutionOrder(-50)]
    public class MechGait : MonoBehaviour
    {
        const float ServoMaxVolume = 0.35f;
        const float RumblePulseEvery = 0.1f;
        // The mover's dash launch kick (0.5 for 0.3 s): a new impulse replaces the one playing, so the
        // rumble's first pulse waits it out (final review).
        const float LaunchKickSeconds = 0.3f;

        [SerializeField] MechMover mover;
        [SerializeField] MechHaptics haptics;
        [Tooltip("Body/Hips: the slow hip motion moves it.")]
        [SerializeField] Transform hips;
        [Tooltip("The cockpit: the landing jolt moves it.")]
        [SerializeField] Transform cabin;
        [Tooltip("PilotEyePoint (the rig), the cabin's sibling: with RIDE JOLT it rides the jolt, so the controls stay put under the hands.")]
        [SerializeField] Transform pilot;
        [Tooltip("Powered, the mech sags onto its legs (start-up step 5): the hips lower by sagMetres over sagSeconds.")]
        [SerializeField] MechPower power;
        [SerializeField] float sagMetres = 0.04f;
        [SerializeField] float sagSeconds = 1.5f;
        [Tooltip("The greybox foot boxes; moved to the virtual feet so their sound sits at the real foot.")]
        [SerializeField] Transform footLeft;
        [SerializeField] Transform footRight;
        [Tooltip("The foot AudioSources the mover sets up (looping leg servo); landings play on them too.")]
        [SerializeField] AudioSource footLeftAudio;
        [SerializeField] AudioSource footRightAudio;
        [Tooltip("Plays the dash rumble loop while rolling.")]
        [SerializeField] AudioSource rumble;

        AudioClip _thud;
        AudioClip _clank;
        AudioClip _hiss;
        Vector3 _hipsRestPos;
        float _sag;
        bool _sagSet;
        Quaternion _hipsRestRot;
        Vector3 _cabinRestPos;
        Vector3 _pilotRestPos;
        Quaternion _pilotRestRot;
        Quaternion _cabinRestRot;
        Vector3 _footLeftRest;
        Vector3 _footRightRest;
        float _rumblePulseLeft;
        bool _ready;

        public GaitPlanner Planner { get; private set; }
        public HipMotion Hip { get; private set; }
        public StepJolt Jolt { get; private set; }

        /// <summary>The sway setting, 0-1 (hip motion under the whole cockpit).</summary>
        public float Sway
        {
            get { Init(); return Hip.Scale; }
            set { Init(); Hip.Scale = Mathf.Clamp01(value); }
        }

        /// <summary>The shake setting, 0-1 (the cabin jolt on each landing).</summary>
        public float Shake
        {
            get { Init(); return Jolt.Scale; }
            set { Init(); Jolt.Scale = Mathf.Clamp01(value); }
        }

        /// <summary>RIDE JOLT: the pilot rides the cabin's jolt (on), or stays at rest while the cabin jolts (off).</summary>
        public bool RideJolt { get; set; } = true;

        /// <summary>This frame's gait.</summary>
        public GaitFrame Last { get; private set; }

        /// <summary>Raised once per foot landing.</summary>
        public event Action<FootPlant> Planted;

        void Awake() => Init();

        /// <summary>Builds the rules once and records the rest poses: from Awake in play, or on first use in an EditMode test.</summary>
        public void Init()
        {
            if (_ready) return;
            _ready = true;

            Planner = new GaitPlanner();
            Hip = new HipMotion();
            Jolt = new StepJolt();

            _thud = MechSounds.Footfall();
            _clank = MechSounds.MetalClank();
            _hiss = MechSounds.HydraulicHiss();

            if (hips != null) { _hipsRestPos = hips.localPosition; _hipsRestRot = hips.localRotation; }
            if (cabin != null) { _cabinRestPos = cabin.localPosition; _cabinRestRot = cabin.localRotation; }
            if (pilot != null) { _pilotRestPos = pilot.localPosition; _pilotRestRot = pilot.localRotation; }
            if (footLeft != null) _footLeftRest = footLeft.localPosition;
            if (footRight != null) _footRightRest = footRight.localPosition;

            if (rumble != null)
            {
                rumble.playOnAwake = false;
                rumble.loop = true;
                rumble.clip = MechSounds.DashRumble();
                rumble.spatialBlend = 0f;
                rumble.volume = 0.5f;
            }
        }

        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>One frame (LateUpdate calls it; EditMode tests call it with their own dt).</summary>
        public void Tick(float dt)
        {
            Init();
            if (mover == null || mover.Motion == null) return;

            var motion = mover.Motion;
            bool rolling = motion.IsRolling;
            Last = Planner.Update(motion.Speed * dt, mover.YawDeltaThisFrame, rolling, mover.SnappedThisFrame, dt);

            var plant = Last.Plant;
            if (plant.Foot != Foot.None)
            {
                Jolt.Kick(plant.Foot, plant.Strength);
                Land(plant);
            }

            var hip = Hip.Update(Last, dt);
            float sagTo = power != null && power.Powered ? sagMetres : 0f;
            if (!_sagSet)
            {
                _sagSet = true;
                if (power != null && power.StartPowered) _sag = sagTo;   // a restart starts already sagged
            }

            if (sagSeconds > 0f) _sag = Mathf.MoveTowards(_sag, sagTo, sagMetres / sagSeconds * dt);
            else _sag = sagTo;
            if (hips != null)
            {
                hips.localPosition = _hipsRestPos + new Vector3(hip.Sway, hip.Bob - _sag, 0f);
                hips.localRotation = _hipsRestRot * Quaternion.Euler(0f, 0f, -hip.Roll);
            }

            var jolt = Jolt.Update(rolling, dt);
            if (cabin != null)
            {
                cabin.localPosition = _cabinRestPos + new Vector3(0f, -jolt.Drop + jolt.Rumble, 0f);
                cabin.localRotation = _cabinRestRot * Quaternion.Euler(0f, 0f, -jolt.Tilt);
                if (pilot != null)
                {
                    // The cabin's move from rest, applied to its sibling the pilot: rigid with the cabin, so the sticks
                    // and switches keep their place in the pilot's view and under the hands.
                    Quaternion turn = RideJolt ? cabin.localRotation * Quaternion.Inverse(_cabinRestRot) : Quaternion.identity;
                    pilot.localPosition = RideJolt ? cabin.localPosition + turn * (_pilotRestPos - _cabinRestPos) : _pilotRestPos;
                    pilot.localRotation = turn * _pilotRestRot;
                }
            }

            PlaceFoot(footLeft, _footLeftRest, Last.Left);
            PlaceFoot(footRight, _footRightRest, Last.Right);

            float servo = ServoMaxVolume * Mathf.Sin(Mathf.PI * Mathf.Clamp01(Last.Phase));
            if (footLeftAudio != null) footLeftAudio.volume = Last.Swinging == Foot.Left ? servo : 0f;
            if (footRightAudio != null) footRightAudio.volume = Last.Swinging == Foot.Right ? servo : 0f;

            Rumble(rolling, dt);

            if (plant.Foot != Foot.None)
            {
                Planted?.Invoke(plant);
            }
        }

        void Land(in FootPlant plant)
        {
            float s = plant.Strength;
            var source = plant.Foot == Foot.Left ? footLeftAudio : footRightAudio;
            if (source != null)
            {
                source.PlayOneShot(_thud, 0.6f + 0.4f * s);
                source.PlayOneShot(_clank, 0.5f * s);
                source.PlayOneShot(_hiss, 0.3f * s);
            }

            if (haptics != null)
            {
                Hand near = plant.Foot == Foot.Left ? Hand.Left : Hand.Right;
                Hand far = near == Hand.Left ? Hand.Right : Hand.Left;
                haptics.Pulse(near, 0.8f * s, 0.1f);
                haptics.Pulse(far, 0.35f * s, 0.08f);
            }
        }

        static void PlaceFoot(Transform foot, Vector3 rest, Vector2 at)
        {
            if (foot == null) return;
            // The gait's feet start square at z 0; the boxes' rest sits a little forward of the ankle.
            foot.localPosition = new Vector3(at.x, rest.y, at.y + rest.z);
        }

        void Rumble(bool rolling, float dt)
        {
            if (rumble != null)
            {
                if (rolling && !rumble.isPlaying && rumble.clip != null && Application.isPlaying) rumble.Play();
                else if (!rolling && rumble.isPlaying) rumble.Stop();
            }

            if (!rolling)
            {
                _rumblePulseLeft = LaunchKickSeconds;
                return;
            }

            _rumblePulseLeft -= dt;
            if (_rumblePulseLeft <= 0f && haptics != null)
            {
                haptics.Pulse(Hand.Left, 0.15f, RumblePulseEvery);
                haptics.Pulse(Hand.Right, 0.15f, RumblePulseEvery);
                _rumblePulseLeft = RumblePulseEvery;
            }
        }
    }
}
