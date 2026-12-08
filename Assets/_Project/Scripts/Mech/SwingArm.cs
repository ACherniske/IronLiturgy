using System;
using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The settings screen's swing arm on one designed path (design 7.2 and 13, settings-screen plan Task 16).
    /// One number, <see cref="Value"/>, 0 stowed flat on the wall to 1 out at the reading spot, poses every joint
    /// through <see cref="ArmPath"/>: <see cref="upper"/> swivels, the parallelogram (Lift, Tie and the elbow block
    /// ForeMount, found by name under the upper link) lifts and keeps the forearm level, <see cref="fore"/> swings,
    /// and the screen turns (<see cref="yoke"/>) and tilts (<see cref="screen"/>). The path runs stowed, then any
    /// middle stops, then deployed, each joint in a straight line between stops. A hand on either handle drags it
    /// along the path (hand points in the bracket's frame, so the mech moving under a still hand moves nothing);
    /// pulled out it latches with a clunk and a kick; let go it stays, unless near home: then it goes home and
    /// stows with a softer clunk. <see cref="SendHome"/> takes it home by itself in about a second (the chair
    /// folding the sticks up), <see cref="Stop"/> ends that trip where it is. One hand at a time. The grab seam
    /// (<see cref="BeginGrab"/>, <see cref="Drag"/>, <see cref="EndGrab"/>, <see cref="Tick"/>) is what the XRI
    /// select calls, and what the tests drive.
    /// </summary>
    public class SwingArm : XRBaseInteractable
    {
        const int DemoHolder = 2;   // the showcase demo's hand: not a controller

        [Tooltip("Swings about +Y at the shoulder hinge; its parent is the bracket (the arm's frame).")]
        [SerializeField] Transform upper;
        [Tooltip("Swings about +Y at the elbow; it hangs off the elbow block (Upper/Lift/ForeMount/Fore), or straight off the upper link.")]
        [SerializeField] Transform fore;
        [Tooltip("The screen's yaw about +Y at the wrist; its rest position is the forearm's length along +Z.")]
        [SerializeField] Transform yoke;
        [Tooltip("The screen's tilt about its +X.")]
        [SerializeField] Transform screen;
        [Tooltip("The right grip's middle, in the screen's frame.")]
        [SerializeField] Vector3 handle = new Vector3(0.152f, 0.113f, -0.019f);
        [Tooltip("The middle of the face, in the screen's frame. The face looks along -Z.")]
        [SerializeField] Vector3 faceCentre = new Vector3(0f, 0.113f, -0.0195f);
        [Tooltip("Stowed: shoulder yaw, elbow yaw, screen yaw, screen tilt (degrees); lift 0.")]
        [SerializeField] Vector4 stowedPose = new Vector4(180f, -180f, -90f, 0f);
        [Tooltip("Out at the reading spot: shoulder yaw, elbow yaw, screen yaw, screen tilt (degrees).")]
        [SerializeField] Vector4 deployedPose = new Vector4(180f, -170f, -60f, 10f);
        [Tooltip("Out: the parallelogram's lift (degrees).")]
        [SerializeField] float deployedLift = 60f;
        [Tooltip("Middle stops along the path, rising between 0 and 1 (empty: straight from stowed to out). The default rises off the wall before it turns out (Task 16: straight, the screen's back edge swings into the wall).")]
        [SerializeField] float[] midStops = { 0.5f };
        [Tooltip("The pose at each middle stop: shoulder yaw, elbow yaw, screen yaw, screen tilt (degrees).")]
        [SerializeField] Vector4[] midPoses = { new Vector4(180f, -175f, -90f, 0f) };
        [Tooltip("The lift at each middle stop (degrees).")]
        [SerializeField] float[] midLifts = { 45f };
        [Tooltip("Out: the drop, metres straight down the bracket (the overhead hatch mount; 0 for a wall arm).")]
        [SerializeField] float deployedDrop;
        [Tooltip("The drop at each middle stop (metres; empty: no drop).")]
        [SerializeField] float[] midDrops = Array.Empty<float>();
        [Tooltip("Where it starts, 0 (stowed) to 1 (out).")]
        [SerializeField] float start;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;
        [SerializeField, HideInInspector] Quaternion upperRest = Quaternion.identity;
        [SerializeField, HideInInspector] Vector3 upperRestPosition;
        [SerializeField, HideInInspector] Quaternion foreRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion yokeRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion screenRest = Quaternion.identity;
        [SerializeField, HideInInspector] bool hasRest;
        [SerializeField, HideInInspector] Transform lift, tie, foreMount, springBody, springRod;
        [SerializeField, HideInInspector] Quaternion liftRest = Quaternion.identity, tieRest = Quaternion.identity, mountRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion bodyRest = Quaternion.identity, rodRest = Quaternion.identity;
        [SerializeField, HideInInspector] float springRestPitch;
        [SerializeField, HideInInspector] Transform rodMid;   // the hatch mount's middle rod tube: slides half the drop
        [SerializeField, HideInInspector] Vector3 rodMidRest;

        /// <summary>Highest speed along the path under a hand, path numbers per second.</summary>
        public float MaxSpeed = 2.5f;
        /// <summary>Let go nearer home than this (path numbers), it goes home by itself.</summary>
        public float HomeAt = 0.15f;
        /// <summary>A trip home by <see cref="SendHome"/>, end to end, in seconds.</summary>
        public float HomeSeconds = 1f;
        /// <summary>How far (path numbers) a hand must pull off the latch or out of the stow.</summary>
        public float BreakOut = 0.08f;
        /// <summary>Unmoved this long, it is still (the keys go live).</summary>
        public float StillSeconds = 0.2f;

        /// <summary>Pulled out to the latch.</summary>
        public event Action Latched;
        /// <summary>Home and flat.</summary>
        public event Action Stowed;

        ArmPath _path;
        int _holder = -1;
        int _lastHolder = -1;  // the hand that last let go: kicked when it lands home
        bool _pending;         // held, but the hand was lost at the grab: the first good point takes hold
        Vector3 _lastHand;     // the holding hand's last good point, in the bracket's frame
        bool _moving;
        float _stillFor;
        float _posed = float.NaN;
        AudioClip _clunk;
        bool _ready;

        /// <summary>
        /// Where the arm is on its path, 0 (stowed) to 1 (out). Setting it (a demo, a builder) places it there at
        /// once, latched or stowed at an end, with no sound and no events; a change counts as a move (the keys
        /// wait for it to be still).
        /// </summary>
        public float Value
        {
            get
            {
                Init();
                return _path.Value;
            }
            set
            {
                Init();
                if (float.IsNaN(value)) return;
                float was = _path.Value;
                _path.Value = value;
                if (_path.Value != was) _stillFor = 0f;
                // Under a holding hand, the hand now holds it here (else the next drag pulls it back).
                if (_holder >= 0 && !_pending) _path.BeginGrab(_lastHand);
                _moving = false;
                Pose();
            }
        }

        /// <summary>Stowed flat on the wall.</summary>
        public bool IsStowed => Path.IsStowed;

        /// <summary>Latched at the reading spot.</summary>
        public bool IsLatched => Path.IsLatched;

        /// <summary>Not held, and on its way home by itself (let go near home, or sent).</summary>
        public bool IsHomeBound => !IsHeld && !Path.IsStowed && Path.Goal <= 0f;

        /// <summary>Out: neither stowed nor on its way home.</summary>
        public bool IsOut => !IsStowed && !IsHomeBound;

        /// <summary>The last frame moved it.</summary>
        public bool IsMoving => _moving;

        /// <summary>Nothing has moved it for <see cref="StillSeconds"/>.</summary>
        public bool IsStill => Ready && _stillFor >= StillSeconds;

        public bool IsHeld => _holder >= 0;

        /// <summary>Held by a hand (not the demo's).</summary>
        public bool IsHandHeld => _holder == (int)Hand.Left || _holder == (int)Hand.Right;

        /// <summary>The path's pose where the arm is.</summary>
        public ArmPose CurrentPose => Path.Pose();

        ArmPath Path
        {
            get
            {
                Init();
                return _path;
            }
        }

        bool Ready
        {
            get
            {
                Init();
                return true;
            }
        }

        /// <summary>
        /// Sets the arm up from code (builders and tests); the joints must be at their authored rest (zero pose).
        /// The parallelogram is found under the upper link by name: Lift, Tie, Lift/ForeMount, SpringBody,
        /// ForeMount/SpringRod (an arm without them has no lift). Binding again starts the arm afresh.
        /// </summary>
        public void Bind(Transform upperLink, Transform foreLink, Transform yokeJoint, Transform screenJoint, Vector3 grip)
        {
            Transform liftBar = upperLink.Find("Lift");
            Transform mount = liftBar != null ? liftBar.Find("ForeMount") : null;
            // Bound again to the same joints (a builder on a placed, posed arm): the rests it has stand.
            if (!hasRest || upper != upperLink || fore != foreLink || yoke != yokeJoint || screen != screenJoint || lift != liftBar)
            {
                upperRest = upperLink.localRotation;
                upperRestPosition = upperLink.localPosition;
                foreRest = foreLink.localRotation;
                yokeRest = yokeJoint.localRotation;
                screenRest = screenJoint.localRotation;
                lift = liftBar;
                foreMount = mount;
                tie = upperLink.Find("Tie");
                springBody = upperLink.Find("SpringBody");
                springRod = mount != null ? mount.Find("SpringRod") : null;
                liftRest = lift != null ? lift.localRotation : Quaternion.identity;
                tieRest = tie != null ? tie.localRotation : Quaternion.identity;
                mountRest = foreMount != null ? foreMount.localRotation : Quaternion.identity;
                bodyRest = springBody != null ? springBody.localRotation : Quaternion.identity;
                rodRest = springRod != null ? springRod.localRotation : Quaternion.identity;
                upper = upperLink;
                springRestPitch = SpringPitch();
                rodMid = upperLink.parent != null ? upperLink.parent.Find("RodMid") : null;
                rodMidRest = rodMid != null ? rodMid.localPosition : Vector3.zero;
            }

            upper = upperLink;
            fore = foreLink;
            yoke = yokeJoint;
            screen = screenJoint;
            handle = grip;
            hasRest = true;
            _ready = false;
            Init();
        }

        /// <summary>
        /// The path (builders and tests): stowed, the middle stops, out, each joint straight between stops.
        /// <paramref name="drops"/> and <paramref name="dropOut"/> slide it straight down (the overhead hatch mount);
        /// stowed never drops.
        /// </summary>
        public void SetPath(Vector4 stowed, Vector4 deployed, float liftOut, float[] stops = null, Vector4[] poses = null, float[] lifts = null,
            float[] drops = null, float dropOut = 0f)
        {
            stowedPose = stowed;
            deployedPose = deployed;
            deployedLift = liftOut;
            midStops = stops ?? Array.Empty<float>();
            midPoses = poses ?? Array.Empty<Vector4>();
            midLifts = lifts ?? Array.Empty<float>();
            midDrops = drops ?? Array.Empty<float>();
            deployedDrop = dropOut;
            _ready = false;
            Init();
        }

        protected override void Awake()
        {
            base.Awake();
            Init();
        }

        void Init()
        {
            if (_ready) return;
            _ready = true;
            if (!hasRest && upper != null && fore != null && yoke != null && screen != null)
            {
                upperRest = upper.localRotation;
                upperRestPosition = upper.localPosition;
                foreRest = fore.localRotation;
                yokeRest = yoke.localRotation;
                screenRest = screen.localRotation;
                hasRest = true;
            }

            bool hasLift = lift != null && foreMount != null;
            // Shoulder to elbow: the lift bar's pin to pin, else measured in the upper link's frame.
            float upperLength = hasLift ? foreMount.localPosition.magnitude
                : fore != null && upper != null ? upper.InverseTransformPoint(fore.position).magnitude : 0.22f;
            float foreLength = yoke != null ? yoke.localPosition.magnitude : 0.20f;
            _path = new ArmPath(Mathf.Max(upperLength, 0f), Mathf.Max(foreLength, 0f), Stops(), Poses(hasLift))
            {
                HandleOffset = handle,
                ScreenPivot = screen != null ? Quaternion.Inverse(yokeRest) * screen.localPosition : Vector3.zero,
                MaxSpeed = MaxSpeed,
                HomeAt = HomeAt,
                HomeSpeed = 1f / Mathf.Max(HomeSeconds, 1e-3f),
                BreakOut = BreakOut,
                PullDown = deployedDrop > 0f,   // the hatch mount: a straight pull down runs it (headset check, owner 2026-12-08)
            };
            _holder = -1;
            _lastHolder = -1;
            _pending = false;
            _moving = false;
            _posed = float.NaN;

            if (sound == null && Application.isPlaying)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }

            if (sound != null) sound.playOnAwake = false;
            _clunk = MechSounds.BoxSeat();
            _path.Value = start;
            _stillFor = StillSeconds;
            Pose();
        }

        bool MidsGood()
        {
            int n = midStops != null ? midStops.Length : 0;
            if (n == 0 || midPoses == null || midPoses.Length != n || midLifts == null || midLifts.Length != n) return false;
            float last = 0f;
            for (int i = 0; i < n; i++)
            {
                if (!(midStops[i] > last) || !(midStops[i] < 1f)) return false;
                last = midStops[i];
            }

            return true;
        }

        float[] Stops()
        {
            if (!MidsGood()) return new[] { 0f, 1f };
            var s = new float[midStops.Length + 2];
            for (int i = 0; i < midStops.Length; i++) s[i + 1] = midStops[i];
            s[s.Length - 1] = 1f;
            return s;
        }

        ArmPose[] Poses(bool hasLift)
        {
            int mids = MidsGood() ? midStops.Length : 0;
            var p = new ArmPose[mids + 2];
            bool drops = midDrops != null && midDrops.Length == mids;
            p[0] = ToPose(stowedPose, 0f, 0f);
            for (int i = 0; i < mids; i++) p[i + 1] = ToPose(midPoses[i], hasLift ? midLifts[i] : 0f, drops ? midDrops[i] : 0f);
            p[mids + 1] = ToPose(deployedPose, hasLift ? deployedLift : 0f, deployedDrop);
            return p;
        }

        static ArmPose ToPose(Vector4 v, float liftDeg, float drop) => new ArmPose(v.x, liftDeg, v.y, v.z, v.w, drop);

        // ---- the grab seam -----------------------------------------------------------------------

        /// <summary>A hand takes a handle at <paramref name="handWorld"/>. False (ignored) while the other hand holds it.</summary>
        public bool BeginGrab(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder >= 0 && _holder != (int)hand && _holder != DemoHolder) return false;   // the demo gives way
            if (_holder == DemoHolder) _path.EndGrab();
            _holder = (int)hand;
            _lastHolder = _holder;
            _pending = true;
            TakeHold(Local(handWorld));
            return true;
        }

        /// <summary>The holding hand is at <paramref name="handWorld"/> this frame; any other hand is ignored.</summary>
        public void Drag(Hand hand, Vector3 handWorld) => DragBy((int)hand, handWorld);

        void DragBy(int holder, Vector3 handWorld)
        {
            Init();
            if (_holder != holder) return;
            Vector3 local = Local(handWorld);
            if (_pending)
            {
                TakeHold(local);
                return;
            }

            if (!Finite(local)) return;   // a lost frame: no jump
            _lastHand = local;
            _path.Drag(local);
        }

        // Starts the path's grab at a good hand point (a lost one leaves the grab pending).
        void TakeHold(Vector3 local)
        {
            if (!Finite(local)) return;
            _pending = false;
            _lastHand = local;
            _path.BeginGrab(local);
        }

        /// <summary>The holding hand lets go: the arm stays where it is, or near home goes home. Any other hand is ignored.</summary>
        public void EndGrab(Hand hand) => EndBy((int)hand);

        void EndBy(int holder)
        {
            Init();
            if (_holder != holder) return;
            _holder = -1;
            _pending = false;
            _path.EndGrab();
        }

        /// <summary>Sends it home by itself (about <see cref="HomeSeconds"/> end to end). Ignored while held.</summary>
        public void SendHome()
        {
            Init();
            if (_holder >= 0) return;
            _path.SendHome();
        }

        /// <summary>Sends it out by itself to latch (about <see cref="HomeSeconds"/> end to end; the menu button). Ignored while held.</summary>
        public void SendOut()
        {
            Init();
            if (_holder >= 0) return;
            _path.SendOut();
        }

        /// <summary>The menu button: out if stowed or going home, else home. Ignored while held.</summary>
        public void Toggle()
        {
            Init();
            if (_holder >= 0) return;
            if (IsStowed || IsHomeBound) _path.SendOut();
            else _path.SendHome();
        }

        /// <summary>Ends a trip home or out where it is.</summary>
        public void Stop()
        {
            Init();
            _path.Stop();
        }

        // ---- the demo's hand ---------------------------------------------------------------------

        /// <summary>
        /// The showcase demo takes the right handle where it is, as a hand would: the arm follows
        /// <see cref="DemoDrag"/> along its path, and let go near home it goes home. False while a hand holds it;
        /// a hand's grab takes it from the demo at once. No controller buzzes for it.
        /// </summary>
        public bool DemoGrab()
        {
            Init();
            if (_holder >= 0) return _holder == DemoHolder;
            _holder = DemoHolder;
            _lastHolder = -1;   // no hand to kick when it lands home
            _pending = true;
            TakeHold(_path.HandleAt(_path.Value));
            return true;
        }

        /// <summary>Where the demo's hand is this frame (ignored unless the demo holds it).</summary>
        public void DemoDrag(Vector3 handWorld)
        {
            if (_holder == DemoHolder) DragBy(DemoHolder, handWorld);
        }

        /// <summary>The demo lets go (ignored unless the demo holds it).</summary>
        public void DemoRelease()
        {
            if (_holder == DemoHolder) EndBy(DemoHolder);
        }

        /// <summary>Where the right handle is at <paramref name="value"/> along the path, in the world, without moving the arm.</summary>
        public Vector3 GripWorld(float value)
        {
            Init();
            return World(_path.HandleAt(Mathf.Clamp01(value)));
        }

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        /// <summary>One frame along the path: follows the hand, or goes home. A paused frame (dt 0) moves nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            float before = _path.Value;
            bool wasLatched = _path.IsLatched, wasStowed = _path.IsStowed;
            _path.Tick(dt);
            _moving = _path.Value != before;
            _stillFor = _moving ? 0f : Mathf.Min(_stillFor + dt, StillSeconds);
            Pose();

            if (_path.IsLatched && !wasLatched)
            {
                Clunk(1f);
                if (haptics != null && IsHandHeld) haptics.Pulse((Hand)_holder, 0.8f, 0.08f);
                Latched?.Invoke();
            }

            if (_path.IsStowed && !wasStowed)
            {
                Clunk(0.5f);
                int kick = IsHandHeld ? _holder : _lastHolder;
                if (haptics != null && (kick == (int)Hand.Left || kick == (int)Hand.Right)) haptics.Pulse((Hand)kick, 0.6f, 0.06f);
                Stowed?.Invoke();
            }
        }

        // A bracket-frame point in the world.
        Vector3 World(Vector3 local)
        {
            Vector3 p = upperRest * local + upperRestPosition;
            return upper != null && upper.parent != null ? upper.parent.TransformPoint(p) : p;
        }

        // A world point in the bracket's frame: from the shoulder hinge, in the upper link's rest axes.
        Vector3 Local(Vector3 world)
        {
            Vector3 p = upper != null && upper.parent != null ? upper.parent.InverseTransformPoint(world) : world;
            return Quaternion.Inverse(upperRest) * (p - upperRestPosition);
        }

        void Clunk(float volume)
        {
            if (sound != null && _clunk != null) sound.PlayOneShot(_clunk, volume);
        }

        void Pose()
        {
            if (upper == null || fore == null || yoke == null || screen == null) return;
            float v = _path.Value;
            if (v == _posed) return;   // unchanged: don't make the grips' colliders re-sync
            _posed = v;
            ArmPose p = _path.Pose();
            upper.localRotation = upperRest * Quaternion.Euler(0f, p.ShoulderYaw, 0f);
            upper.localPosition = upperRestPosition + upperRest * (Vector3.down * p.Drop);
            if (rodMid != null) rodMid.localPosition = rodMidRest + upperRest * (Vector3.down * (p.Drop * 0.5f));
            if (lift != null && foreMount != null)
            {
                lift.localRotation = liftRest * Quaternion.Euler(-p.Lift, 0f, 0f);
                if (tie != null) tie.localRotation = tieRest * Quaternion.Euler(-p.Lift, 0f, 0f);
                foreMount.localRotation = mountRest * Quaternion.Euler(p.Lift, 0f, 0f);   // turned back: the forearm stays level
            }

            fore.localRotation = foreRest * Quaternion.Euler(0f, p.ElbowYaw, 0f);
            yoke.localRotation = yokeRest * Quaternion.Euler(0f, p.ScreenYaw, 0f);
            screen.localRotation = screenRest * Quaternion.Euler(p.ScreenTilt, 0f, 0f);

            if (springBody != null && springRod != null)
            {
                // The gas spring's two halves pitch together to stay on the line between their eyes.
                var turn = Quaternion.Euler(-(SpringPitch() - springRestPitch), 0f, 0f);
                springBody.localRotation = bodyRest * turn;
                springRod.localRotation = rodRest * turn;
            }
        }

        // The pitch (degrees, up) of the line from the spring body's eye to the rod's, in the upper link's frame.
        float SpringPitch()
        {
            if (upper == null || springBody == null || springRod == null) return 0f;
            Vector3 d = upper.InverseTransformPoint(springRod.position) - springBody.localPosition;
            return Mathf.Atan2(d.y, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>The face's middle in the world (tests and builders read where it faces).</summary>
        public Vector3 FaceCentreWorld => screen != null ? screen.TransformPoint(faceCentre) : transform.position;

        // ---- XRI ---------------------------------------------------------------------------------

        public override bool IsSelectableBy(IXRSelectInteractor interactor) =>
            base.IsSelectableBy(interactor) && (!isSelected || IsSelected(interactor));

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            BeginGrab(HandOf(args.interactorObject), args.interactorObject.GetAttachTransform(this).position);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            EndGrab(HandOf(args.interactorObject));
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic) return;
            if (isSelected && Time.deltaTime > 0f)
            {
                var interactor = interactorsSelecting[0];
                Drag(HandOf(interactor), interactor.GetAttachTransform(this).position);
            }

            Tick(Time.deltaTime);
        }

        public override Transform GetAttachTransform(IXRInteractor interactor) => screen != null ? screen : transform;

        // As the other kit controls: Right is Right, anything else Left.
        static Hand HandOf(IXRInteractor interactor) =>
            interactor.handedness == InteractorHandedness.Right ? Hand.Right : Hand.Left;
    }
}
