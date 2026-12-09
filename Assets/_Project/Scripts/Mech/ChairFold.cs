using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The pilot chair's fold-in plates (pilot chair plan 2026-12-06, Task 4): with power and the sticks
    /// switch (AUX 1) on, both plates swing in over the thighs, carrying the sticks to the hands; off, they flip up
    /// and out of the way. <see cref="FoldSwing"/> holds the rule: about 1.5 s eased, turning back from
    /// wherever it is, and a held stick keeps both plates in until both sticks are let go. Each plate
    /// turns from its in pose (the FBX's) by (1 - eased) x its fold angle about its fold axis. A whir
    /// plays from a start to the next lock, a clack at each lock. Nothing allocates per frame.
    /// </summary>
    public class ChairFold : MonoBehaviour
    {
        [Tooltip("The battery master (in Cockpit_Fitting, POWER's guarded BATT): on folds the plates in. Empty reads as off.")]
        [SerializeField] GuardedToggle battery;
        [Tooltip("Stands in for the battery while it is empty. Wired nowhere now: the throttle's AUX 2, once demo power, is FLOODS (overhead panels plan Task 8).")]
        [SerializeField] PokeSwitch powerSwitch;
        [Tooltip("Lowers the sticks: with power, on folds the plates in (the throttle's AUX 1). Empty: the battery alone.")]
        [SerializeField] PokeSwitch sticksSwitch;
        [SerializeField] Transform plateL;
        [SerializeField] Transform plateR;
        [Tooltip("Each plate's fold axis, in its own (in pose) frame.")]
        [SerializeField] Vector3 foldAxisL = Vector3.forward;
        [SerializeField] Vector3 foldAxisR = Vector3.forward;
        [Tooltip("How far each plate turns from in to out, degrees about its axis.")]
        [SerializeField] float foldDegreesL = 90f;
        [SerializeField] float foldDegreesR = -90f;
        [Tooltip("The sticks on the plates: either one held keeps both plates in.")]
        [SerializeField] AimStick stickL;
        [SerializeField] AimStick stickR;
        [SerializeField] AudioSource whir;
        [SerializeField] AudioSource clack;
        [Tooltip("One fold, end to end, in seconds.")]
        [SerializeField] float seconds = 1.5f;
        [SerializeField, HideInInspector] Quaternion inPoseL = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion inPoseR = Quaternion.identity;
        [SerializeField, HideInInspector] bool hasInPose;

        FoldSwing _rule;
        float _posed = float.NaN;
        bool _ready;

        /// <summary>The fold rule (made on first use).</summary>
        public FoldSwing Rule
        {
            get
            {
                Init();
                return _rule;
            }
        }

        /// <summary>
        /// A hand may take a stick: the plates locked in and the battery on. While a held stick keeps the
        /// plates in with the battery off, no new grab is let in (owner ruling, 2026-12-07 review).
        /// </summary>
        public bool SticksFree => _rule != null && _rule.LockedIn && BatteryOn;

        /// <summary>
        /// The chair has power: the battery master on (POWER's BATT; it works without the MASTER KEY, design
        /// 12.2), or with no battery a stand-in power switch on (none is wired now); both empty read as off.
        /// The throttle's lamps and the fitting's settings screen read it too.
        /// </summary>
        public bool BatteryOn => battery != null ? battery.IsOn : powerSwitch != null && powerSwitch.IsOn;

        public AimStick StickL => stickL;
        public AimStick StickR => stickR;
        public AudioSource Whir => whir;
        public AudioSource Clack => clack;

        /// <summary>The whir is on: from a start to the next lock.</summary>
        public bool Whirring { get; private set; }

        /// <summary>How many times the whir has started, and the clack sounded (the tests read them).</summary>
        public int WhirStarts { get; private set; }
        public int Clacks { get; private set; }

        void Awake() => Init();

        void Update() => Tick(Time.deltaTime);

        /// <summary>
        /// Makes the rule and the sounds and poses the plates out. The in pose is the FBX's, written by
        /// the builder (CS3_Chair.cs); only a ChairFold set up without it takes the plates' rotations here.
        /// </summary>
        public void Init()
        {
            if (_ready) return;
            _ready = true;
            if (!hasInPose)
            {
                if (plateL != null) inPoseL = plateL.localRotation;
                if (plateR != null) inPoseR = plateR.localRotation;
                hasInPose = true;
            }

            _rule = new FoldSwing(seconds);
            if (whir != null)
            {
                whir.playOnAwake = false;
                whir.loop = true;
                whir.clip = MechSounds.ServoWhir();
            }

            if (clack != null)
            {
                clack.playOnAwake = false;
                clack.loop = false;
                clack.clip = MechSounds.MetalClank();
            }

            Pose();
        }

        /// <summary>Advances the fold by <paramref name="dt"/> seconds and turns the plates.</summary>
        public void Tick(float dt)
        {
            Init();
            bool wantIn = BatteryOn && (sticksSwitch == null || sticksSwitch.IsOn);
            bool held = (stickL != null && stickL.IsHeld) || (stickR != null && stickR.IsHeld);
            switch (_rule.Tick(wantIn, held, dt))
            {
                case FoldEvent.StartedIn:
                case FoldEvent.StartedOut:
                    StartWhir();
                    break;
                case FoldEvent.LockedIn:
                case FoldEvent.LockedOut:
                    StopWhir();
                    Clack1();
                    break;
            }

            Pose();
        }

        // A turn-back mid-swing starts the rule again but not the whir, which is already on.
        void StartWhir()
        {
            if (Whirring) return;
            Whirring = true;
            WhirStarts++;
            if (whir != null) whir.Play();
        }

        void StopWhir()
        {
            Whirring = false;
            if (whir != null) whir.Stop();
        }

        void Clack1()
        {
            Clacks++;
            if (clack != null) clack.Play();
        }

        void Pose()
        {
            float eased = _rule.Eased;
            if (eased == _posed) return;
            _posed = eased;
            float outward = 1f - eased;
            if (plateL != null) plateL.localRotation = inPoseL * Quaternion.AngleAxis(outward * foldDegreesL, foldAxisL);
            if (plateR != null) plateR.localRotation = inPoseR * Quaternion.AngleAxis(outward * foldDegreesR, foldAxisR);
        }
    }
}
