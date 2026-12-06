using System;
using System.Collections.Generic;
using IronLiturgy.Core;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The settings screen's free swing arm (design 12.1, settings-screen plan Task 10). A hand on either handle
    /// puts the screen where it wants: each frame the held point moves toward the hand (in the bracket's frame,
    /// so the mech's motion under a still hand moves nothing) at no more than <see cref="MaxSpeed"/>, the
    /// joints from <see cref="FreeArm"/>: <see cref="upper"/> swivels, the parallelogram (Lift, Tie and the
    /// elbow block ForeMount, found by name under the upper link) lifts with the hand's height, <see cref="fore"/>
    /// swings, and the screen's yaw (<see cref="yoke"/>) and tilt (<see cref="screen"/>) turn its face to the
    /// pilot's head. A step that would put any moving part into a keep-out box (the scene's
    /// <see cref="keepOut"/> parts and the seat's knees) slides along it, one axis at a time, or stops. Let go,
    /// it stays (a stiff monitor arm), unless the held point is within <see cref="HomeRadius"/> of its stowed
    /// spot: then it eases home and lies flat with a clunk and a kick. Stowed, it takes a pull of more than
    /// <see cref="BreakOut"/> to come out. One hand at a time. The grab seam (<see cref="BeginGrab"/>,
    /// <see cref="Drag"/>, <see cref="EndGrab"/>, <see cref="Tick"/>) is what the XRI select calls, and what
    /// the tests drive.
    /// </summary>
    public class SwingArm : XRBaseInteractable
    {
        // Parts may touch a box this much: a hair under the cockpit sweep test's 2 mm, so float rounding at the
        // edge (the test sums in world space, the arm in the bracket's) can't let through what the test calls a hit.
        const float Slack = 0.0019f;
        const float MovedDeg = 1e-3f;   // a joint turning less than this didn't move
        const float SprungDoneDeg = 0.05f;   // a spring-back turn smaller than this: it's there (the solve's own noise)
        const float StillHand = 1e-4f;  // the held point this near the hand (metres): nothing to do

        [Tooltip("Swings about +Y at the shoulder hinge; its parent is the bracket (the arm's frame).")]
        [SerializeField] Transform upper;
        [Tooltip("Swings about +Y at the elbow; it hangs off the elbow block (Upper/Lift/ForeMount/Fore), or straight off the upper link.")]
        [SerializeField] Transform fore;
        [Tooltip("The screen's yaw about +Y at the wrist; its rest position is the forearm's length along +Z.")]
        [SerializeField] Transform yoke;
        [Tooltip("The screen's tilt about its +X.")]
        [SerializeField] Transform screen;
        [Tooltip("The right grip's middle, in the screen's frame (where a hand is taken to hold when it's lost at the grab).")]
        [SerializeField] Vector3 handle = new Vector3(0.152f, 0.113f, -0.019f);
        [Tooltip("The middle of the face, in the screen's frame: what turns to the pilot's head. The face looks along -Z.")]
        [SerializeField] Vector3 faceCentre = new Vector3(0f, 0.113f, -0.0195f);
        [Tooltip("Stowed: shoulder yaw, elbow yaw, screen yaw, screen tilt (degrees); lift 0.")]
        [SerializeField] Vector4 stowedPose = new Vector4(180f, -180f, -90f, 0f);
        [Tooltip("Out (spot A, owner's Task 9 ruling): shoulder yaw, elbow yaw, screen yaw, screen tilt (degrees).")]
        [SerializeField] Vector4 deployedPose = new Vector4(180f, -170f, -60f, 10f);
        [Tooltip("Out: the parallelogram's lift (degrees).")]
        [SerializeField] float deployedLift = 60f;
        [Tooltip("The parallelogram's highest lift (degrees).")]
        [SerializeField] float maxLift = 60f;
        [Tooltip("The screen's yaw on the yoke, min and max (degrees).")]
        [SerializeField] Vector2 screenYawLimits = new Vector2(-170f, 10f);
        [Tooltip("The screen's tilt, min and max (degrees).")]
        [SerializeField] Vector2 tiltLimits = new Vector2(0f, 45f);
        [Tooltip("Where it starts, 0 (stowed) to 1 (out).")]
        [SerializeField] float start;
        [Tooltip("The pilot's head (the XR camera): the face turns to it while the arm moves.")]
        [SerializeField] Transform head;
        [Tooltip("Where the face turns when there is no head (the seated eye point).")]
        [SerializeField] Transform eyePoint;
        [Tooltip("Parts the arm must never enter (their renderers' bounds): the sticks, the levers, the wall, the console, the front panel...")]
        [SerializeField] Transform[] keepOut = Array.Empty<Transform>();
        [Tooltip("The seat: the pilot's knees are kept out too (two boxes in front of it, as the cockpit's sweep test).")]
        [SerializeField] Transform seat;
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

        /// <summary>The grip's fastest speed toward the hand, metres per second (it has some weight).</summary>
        public float MaxSpeed = 1.5f;
        /// <summary>The face's fastest turn toward the head, degrees per second.</summary>
        public float AimSpeed = 240f;
        /// <summary>Let go with the held point this near its stowed spot (metres), it goes home by itself.</summary>
        public float HomeRadius = 0.12f;
        /// <summary>Stowed, the hand must pull this far (metres) to bring it out: a jolt can't shake it loose.</summary>
        public float BreakOut = 0.04f;
        /// <summary>How long going home takes, seconds.</summary>
        public float HomeSeconds = 0.4f;
        /// <summary>Still this long (seconds), the arm counts as still (the keys come alive).</summary>
        public float StillSeconds = 0.2f;
        /// <summary>The fastest any joint turns, degrees per second: no link ever jumps, and each frame's step is small enough to check.</summary>
        public float MaxJointSpeed = 360f;
        /// <summary>The longest frame the arm moves for, seconds: a hitch moves it no further than this.</summary>
        public float MaxStepSeconds = 1f / 30f;
        /// <summary>The shortest step the arm takes, seconds: at a faster frame rate it saves the time up (above 240 Hz the
        /// joints' cap is a turn too small to come out of the fold).</summary>
        public float MinStepSeconds = 1f / 240f;
        /// <summary>Going home and blocked this long (seconds), it gives up and stays out.</summary>
        public float HomeWaitSeconds = 1f;
        /// <summary>The most a big give may take, seconds (a 60 deg give at the joints' cap takes 0.17 s).</summary>
        public float GiveSeconds = 0.4f;

        /// <summary>Gone home flat.</summary>
        public event Action Stowed;

        FreeArm _free;
        ArmJoints _j, _stowedJ, _deployedJ;
        float _value;
        bool _stowed;
        bool _homeBound;
        ArmJoints _homeFrom;
        float _homeT;
        float _homeSeconds = 0.4f;
        float _homeWait;
        float _jointStep;      // this frame's most any joint may turn, degrees
        ArmJoints _frameStart; // the joints as this frame began: the cap is on the whole frame's turn
        int _give;             // the way the yoke gave last (Give: yaw +/-, tilt -/+)
        bool _giving;          // a big give under way: the yoke turns toward _giveYaw/_giveTilt, the grip held at _giveGrip
        bool _sprung;          // the yoke gave: it springs back toward the eye, even under a still hand
        Vector3 _giveGrip;
        float _giveYaw, _giveTilt;   // the screen's aim the give turns to: yaw in the bracket's frame, tilt
        float _giveLeft;       // seconds the give may still take
        float _owed;           // frame time saved up toward the next step (MinStepSeconds)
        bool _hit;             // this frame a try went into a box (not just over the joints' cap)
        static readonly float[] BigGives = { 10f, -10f, 20f, -20f, 30f, -30f, 40f, -40f, 50f, -50f, 60f, -60f };
        const int DemoHolder = 2;   // the showcase demo's hand (past the two Hand values)
        int _holder = -1;
        int _lastHolder = -1;
        bool _pending;         // held, but the hand was lost at the grab: the first good point takes hold
        Vector3 _lastHand;     // the holding hand's last good point, in the bracket's frame
        Vector3 _held;         // the point the hand holds, in the screen's frame
        bool _moving;
        float _stillFor;
        AudioClip _clunk;
        bool _ready;

        MeshRenderer[] _parts = Array.Empty<MeshRenderer>();   // what moves: everything under the upper link
        Renderer[][] _keepOutParts = Array.Empty<Renderer[]>();
        KeepOutVolume[][] _keepOutVolumes = Array.Empty<KeepOutVolume[]>();
        Bounds[] _boxes = Array.Empty<Bounds>();               // the keep-out boxes, in the bracket's frame
        int _boxCount;
        Bounds _kneeL, _kneeR;                                 // in the seat's parent's frame
        bool _knees;

        /// <summary>
        /// Where the arm is on the way out, 0 (stowed) to 1 (out at the deployed pose), each joint in a straight
        /// line between them. Setting it (a demo, a builder) places it there at once, with no sound and no events;
        /// a change counts as a move (the keys wait for it to be still). Reading it gives the last number set (the
        /// hand moves the arm off this line).
        /// </summary>
        public float Value
        {
            get
            {
                Init();
                return _value;
            }
            set
            {
                Init();
                if (float.IsNaN(value)) return;
                _value = Mathf.Clamp01(value);
                var was = _j;
                _j = ArmJoints.Lerp(_stowedJ, _deployedJ, _value);
                if (Moved(was, _j)) _stillFor = 0f;
                _stowed = _value <= 0f;
                _homeBound = false;
                _giving = false;
                _sprung = false;
                _moving = false;
                Apply(_j);
                // Under a holding hand, the hand now holds it here (else the next drag pulls it back).
                if (_holder >= 0 && !_pending) _held = HeldPoint(_lastHand);
            }
        }

        /// <summary>Stowed flat on the wall.</summary>
        public bool IsStowed => Ready && _stowed;

        /// <summary>Out: neither stowed nor on its way home.</summary>
        public bool IsOut => Ready && !_stowed && !_homeBound;

        /// <summary>Let go near home: easing home by itself.</summary>
        public bool IsHomeBound => Ready && _homeBound;

        /// <summary>The last frame moved it.</summary>
        public bool IsMoving => _moving;

        /// <summary>Nothing has moved it for <see cref="StillSeconds"/>.</summary>
        public bool IsStill => Ready && _stillFor >= StillSeconds;

        public bool IsHeld => _holder >= 0;

        /// <summary>Held by a hand (not the demo's).</summary>
        public bool IsHandHeld => _holder == (int)Hand.Left || _holder == (int)Hand.Right;

        /// <summary>Steps refused (or cut back) by a keep-out box so far. For tests.</summary>
        public int Refused { get; private set; }

        /// <summary>The joints as they are.</summary>
        public ArmJoints Joints => Ready ? _j : default;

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
        /// ForeMount/SpringRod (an arm without them has no lift). Binding again starts the arm afresh: a grab or a
        /// trip home under way is dropped.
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

        /// <summary>What the arm looks at and keeps out of (builders and tests): the eye point, the keep-out parts, the seat.</summary>
        public void BindSurroundings(Transform eye, Transform[] keepOutParts, Transform seatPart)
        {
            eyePoint = eye;
            keepOut = keepOutParts ?? Array.Empty<Transform>();
            seat = seatPart;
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
            // Shoulder to elbow: the lift bar's pin to pin, else measured in the upper link's frame. The solve takes
            // the links as lying along the bracket's +Z at rest, in one level plane (the models are built so; the
            // pins' small heights are the joints' own offsets and don't change the reach).
            float upperLength = hasLift ? foreMount.localPosition.magnitude
                : fore != null && upper != null ? upper.InverseTransformPoint(fore.position).magnitude : 0.22f;
            float foreLength = yoke != null ? yoke.localPosition.magnitude : 0.20f;
            _free = new FreeArm(Mathf.Max(upperLength, 1e-3f), Mathf.Max(foreLength, 1e-3f), hasLift ? maxLift : 0f, screenYawLimits, tiltLimits)
            {
                ScreenPivot = screen != null ? Quaternion.Inverse(yokeRest) * screen.localPosition : Vector3.zero,
                HandleOffset = handle,
                FaceCentre = faceCentre,
            };
            _stowedJ = new ArmJoints(stowedPose.x, 0f, stowedPose.y, stowedPose.z, stowedPose.w);
            _deployedJ = new ArmJoints(deployedPose.x, hasLift ? deployedLift : 0f, deployedPose.y, deployedPose.z, deployedPose.w);
            _holder = -1;
            _pending = false;
            _giving = false;
            _sprung = false;
            _held = handle;
            CollectParts();

            if (sound == null && Application.isPlaying)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }

            if (sound != null) sound.playOnAwake = false;
            _clunk = MechSounds.BoxSeat();
            Value = start;
        }

        // The arm's moving parts and the keep-out parts' renderers (text has no body).
        void CollectParts()
        {
            var list = new List<MeshRenderer>();
            if (upper != null)
                foreach (var r in upper.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.GetComponent<TMP_Text>() == null) list.Add(r);
            _parts = list.ToArray();

            var outs = keepOut ?? Array.Empty<Transform>();
            _keepOutParts = new Renderer[outs.Length][];
            _keepOutVolumes = new KeepOutVolume[outs.Length][];
            for (int i = 0; i < outs.Length; i++)
            {
                var rs = new List<Renderer>();
                if (outs[i] != null)
                    foreach (var r in outs[i].GetComponentsInChildren<MeshRenderer>(true))
                        if (r.GetComponent<TMP_Text>() == null) rs.Add(r);
                _keepOutParts[i] = rs.ToArray();
                _keepOutVolumes[i] = outs[i] != null ? outs[i].GetComponentsInChildren<KeepOutVolume>(true) : Array.Empty<KeepOutVolume>();
            }

            _knees = false;
            if (seat != null && seat.parent != null)
            {
                // The knees in front of the seat, in its parent's frame (the cabin's): as the cockpit's sweep test.
                Matrix4x4 toCabin = seat.parent.worldToLocalMatrix;
                bool any = false;
                float top = 0f;
                foreach (var r in seat.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var b = ToFrame(toCabin * r.localToWorldMatrix, r.localBounds);
                    top = any ? Mathf.Max(top, b.max.y) : b.max.y;
                    any = true;
                }

                if (any)
                {
                    Vector3 at = seat.localPosition, size = new Vector3(0.35f, 0.25f, 0.35f);
                    _kneeL = new Bounds(new Vector3(at.x - 0.15f, top - 0.1f, at.z + 0.45f), size);
                    _kneeR = new Bounds(new Vector3(at.x + 0.15f, top - 0.1f, at.z + 0.45f), size);
                    _knees = true;
                }
            }

            _boxes = new Bounds[_keepOutParts.Length + 2];
        }

        // ---- the grab seam -----------------------------------------------------------------------

        /// <summary>A hand takes a handle at <paramref name="handWorld"/>. False (ignored) while the other hand holds it.</summary>
        public bool BeginGrab(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder >= 0 && _holder != (int)hand && _holder != DemoHolder) return false;   // the demo gives way
            _holder = (int)hand;
            _lastHolder = _holder;
            _pending = true;
            _homeBound = false;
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
        }

        // Takes hold at a good hand point (a lost one leaves the grab pending): the hand holds the screen there.
        void TakeHold(Vector3 local)
        {
            if (!Finite(local)) return;
            _pending = false;
            _giving = false;
            _sprung = false;
            _lastHand = local;
            _held = HeldPoint(local);
        }

        // A bracket-frame point in the screen's frame, at the arm's joints as they are.
        Vector3 HeldPoint(Vector3 local)
        {
            _free.HandleOffset = Vector3.zero;
            Vector3 hinge = _free.GripAt(_j);   // the screen's hinge (the held point at zero offset)
            return Quaternion.Inverse(FreeArm.ScreenTurn(_j)) * (local - hinge);
        }

        // ---- the demo's hand ---------------------------------------------------------------------

        /// <summary>
        /// The showcase demo takes the right handle where it is, as a hand would (Task 13): the arm follows
        /// <see cref="DemoDrag"/> under the same speed, joint cap and keep-out, and let go near home it goes home.
        /// False while a hand holds it; a hand's grab takes it from the demo at once. No controller buzzes for it.
        /// </summary>
        public bool DemoGrab()
        {
            Init();
            if (_holder >= 0) return _holder == DemoHolder;
            _holder = DemoHolder;
            _lastHolder = -1;   // no hand to kick when it lands home
            _pending = true;
            _homeBound = false;
            TakeHold(HandleNow());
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

        /// <summary>
        /// Where the right handle is at <paramref name="value"/> along the way out (as <see cref="Value"/> would put
        /// it), in the world, without moving the arm: the demo's route.
        /// </summary>
        public Vector3 GripWorld(float value)
        {
            Init();
            Vector3 offset = _free.HandleOffset;
            _free.HandleOffset = handle;
            Vector3 local = _free.GripAt(ArmJoints.Lerp(_stowedJ, _deployedJ, Mathf.Clamp01(value)));
            _free.HandleOffset = offset;
            return World(local);
        }

        // The right handle as the arm stands, in the bracket's frame.
        Vector3 HandleNow()
        {
            Vector3 offset = _free.HandleOffset;
            _free.HandleOffset = handle;
            Vector3 local = _free.GripAt(_j);
            _free.HandleOffset = offset;
            return local;
        }

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        /// <summary>The holding hand lets go: the arm stays where it is, or near home goes home. Any other hand is ignored.</summary>
        public void EndGrab(Hand hand) => EndBy((int)hand);

        void EndBy(int holder)
        {
            Init();
            if (_holder != holder) return;
            _holder = -1;
            _pending = false;
            _giving = false;
            _sprung = false;
            if (_stowed) return;

            _free.HandleOffset = _held;
            if (Vector3.Distance(_free.GripAt(_j), _free.GripAt(_stowedJ)) <= HomeRadius)
            {
                _homeBound = true;
                _homeFrom = _j;
                _homeT = 0f;
                _homeWait = 0f;
                // Slow enough that no joint outruns its cap (smoothstep peaks at 1.5x the mean rate).
                _homeSeconds = Mathf.Max(HomeSeconds, 1.5f * Turn(_j, _stowedJ) / Mathf.Max(MaxJointSpeed, 1f));
            }
        }

        /// <summary>
        /// One frame: follows the hand, or eases home. A paused frame (dt 0) moves nothing; a long one (a hitch)
        /// moves no more than <see cref="MaxStepSeconds"/>' worth, so a step is never too big to check; a frame
        /// shorter than <see cref="MinStepSeconds"/> is saved up, and the arm steps when it has that much.
        /// </summary>
        public void Tick(float dt)
        {
            Init();
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            _owed += dt;
            if (_owed < MinStepSeconds) return;
            dt = _owed;
            _owed = 0f;
            float step = Mathf.Min(dt, MaxStepSeconds);
            var before = _j;
            if (_holder >= 0 && !_pending) Follow(step);
            else if (_homeBound) GoHome(step, dt);

            _moving = Moved(before, _j);
            _stillFor = _moving ? 0f : Mathf.Min(_stillFor + dt, StillSeconds);
        }

        void Follow(float dt)
        {
            _free.HandleOffset = _held;
            Vector3 grip = _free.GripAt(_j);
            Vector3 step = _lastHand - grip;
            if (_stowed)
            {
                if (step.magnitude <= BreakOut) return;   // held flat by its catch
                _stowed = false;
            }

            float aim = AimSpeed * dt;
            _jointStep = MaxJointSpeed * dt;
            _frameStart = _j;
            Vector3 eye = Eye();
            if (step.magnitude < StillHand)
            {
                // A still hand holds it still (the face turns only while it moves), but a yoke that gave
                // springs back toward the eye, the grip held.
                if (_sprung) SpringBack(grip, eye, aim);
                return;
            }

            float max = MaxSpeed * dt;
            if (step.magnitude > max) step *= max / step.magnitude;

            UpdateBoxes();
            float now = Penetration();
            _hit = false;
            if (_giving && GiveOn(dt, ref now)) return;
            if (TryStep(grip, step, eye, aim, ref now)) return;
            Refused++;
            if (TryStep(grip, step, eye, 0f, ref now)) return;   // the turn of the face was what hit: keep the aim

            // The screen's edge bumped something: the yoke gives, turning or tipping the screen away (as a hand
            // pushing it would), a joint step at a time, the way it gave last first.
            if (Give(grip + step, ref now, true)) return;

            // Still caught (near the fold the links can't swing round in one step): a bigger give. The yoke turns
            // up to 60 deg with the grip held and the links round it, to a pose from which the step (or half of
            // it) is clear; it turns there over the next frames at the joints' cap, each frame checked, and then
            // the step goes on. Turn first, then move: as a hand would work it free.
            if (_hit && PlanGive(grip, step, ref now) && GiveOn(dt, ref now)) return;

            // Slide along the box: one axis at a time (an axis that would go in is left out).
            Vector3 was = grip;
            for (int axis = 0; axis < 3; axis++)
            {
                if (Mathf.Abs(step[axis]) < 1e-6f) continue;
                Vector3 one = Vector3.zero;
                one[axis] = step[axis];
                Vector3 from = _free.GripAt(_j);
                if (!TryStep(from, one, eye, aim, ref now)) TryStep(from, one, eye, 0f, ref now);
            }

            // No headway (the slides only shuffle it sideways): the yoke gives where it stands, so the next frame's
            // step may pass: with the grip held, else the yoke alone (the held point shifts a little, and the hand
            // pulls it on).
            float headway = Vector3.Distance(_lastHand, was) - Vector3.Distance(_lastHand, _free.GripAt(_j));
            if (headway < 0.25f * step.magnitude)
            {
                _j = _frameStart;   // the shuffle undone: the give is this frame's one joint step
                Apply(_j);
                now = Penetration();
                if (!Give(was, ref now, true)) Give(was, ref now, false);
            }

            Apply(_j);   // as far as it got (a refused try leaves the parts where it tried)
        }

        // A step toward the hand, cut while it would turn a joint faster than its cap (near the fold the links
        // swing far for a small move of the grip: up to ~7 deg a mm). Each cut is by the overshoot (at least half),
        // not a fixed halving: the step is capped by speed, not by the joints, and at a high frame rate the cap is
        // a small turn, so a fixed 1/8 of the step could overshoot every frame and the arm stall for good (Task 13:
        // 600 Hz, 0.6 deg a frame). The aim's turn is cut with it.
        bool TryStep(Vector3 grip, Vector3 step, Vector3 eye, float aim, ref float pen)
        {
            for (int i = 0; i < 6; i++)
            {
                var j = _free.Solve(grip + step, eye, _j, aim);
                float turn = Turn(_frameStart, j);   // the whole frame's turn: tries stack
                if (turn <= _jointStep + 1e-3f) return Keep(j, ref pen);
                float cut = Mathf.Min(0.5f, 0.9f * _jointStep / turn);
                step *= cut;
                aim *= cut;
            }

            return false;
        }

        // The yoke gives up to one joint step (yaw either way, tilt either way), the way it gave last first: with
        // the grip at `target` (`solve`; a smaller give where the links would outrun their cap), or the yoke
        // alone. Lowering from high up, the screen's tilted-back edge catches on the wall top: there the tilt is
        // what has to give.
        bool Give(Vector3 target, ref float pen, bool solve)
        {
            for (int k = 0; k < (solve ? 12 : 4); k++)
            {
                int g = (_give + k) % 4;
                var turned = _j;
                float d = (g % 2 == 0 ? 1f : -1f) * _jointStep / (1 << (k / 4));   // all four ways, then smaller
                if (g < 2) turned.ScreenYaw = Mathf.Clamp(turned.ScreenYaw + d, screenYawLimits.x, screenYawLimits.y);
                else turned.Tilt = Mathf.Clamp(turned.Tilt - d, tiltLimits.x, tiltLimits.y);   // tipping the face down first
                if (Turn(turned, _j) < 1e-4f) continue;   // on its stop: no give that way
                if (solve ? TryFrom(turned, target, ref pen) : Keep(turned, ref pen))
                {
                    _give = g;
                    _sprung = true;
                    return true;
                }
            }

            return false;
        }

        // The smallest big give either way after which the step (or half of it) is clear: the yoke turned, the
        // grip held at `grip`, the links round it; what the joints turn toward next. Only while blocked: up to
        // 36 solves.
        bool PlanGive(Vector3 grip, Vector3 step, ref float pen)
        {
            var at = _j;
            var lost = new Vector3(float.NaN, 0f, 0f);   // the aim held as turned
            for (int i = 0; i < BigGives.Length; i++)
            {
                var turned = at;
                turned.ScreenYaw = Mathf.Clamp(turned.ScreenYaw + BigGives[i], screenYawLimits.x, screenYawLimits.y);
                if (Turn(turned, at) < 1e-3f) continue;
                var there = _free.Solve(grip, lost, turned, 0f);
                Apply(there);
                if (Penetration() > pen + 1e-7f) continue;
                bool on = false;
                for (float part = 1f; part >= 0.5f && !on; part -= 0.5f)
                {
                    Apply(_free.Solve(grip + part * step, lost, there, 0f));
                    on = Penetration() <= pen + 1e-7f;
                }

                if (!on) continue;
                _giving = true;
                _giveGrip = grip;
                _giveYaw = there.Shoulder + there.Elbow + there.ScreenYaw;
                _giveTilt = there.Tilt;
                _giveLeft = GiveSeconds;
                Apply(at);
                return true;
            }

            Apply(at);
            return false;
        }

        // One frame of the give under way: the yoke turns toward the planned aim, no further than the cap (less
        // where the links round the held grip would outrun theirs), each pose a held one, kept only if clear.
        // False when it's there (the step goes on this frame) or blocked (it stops trying).
        bool GiveOn(float seconds, ref float pen)
        {
            var lost = new Vector3(float.NaN, 0f, 0f);
            float dy = Mathf.DeltaAngle(_j.Shoulder + _j.Elbow + _j.ScreenYaw, _giveYaw), dt = _giveTilt - _j.Tilt;
            float left = Mathf.Abs(dy) + Mathf.Abs(dt);
            _giveLeft -= seconds;
            if (left < SprungDoneDeg || _giveLeft < 0f)
            {
                _giving = false;
                return false;
            }

            float most = _jointStep;
            for (int i = 0; i < 5; i++, most *= 0.5f)
            {
                var turned = _j;
                turned.ScreenYaw += Mathf.Clamp(dy, -most, most);
                turned.Tilt += Mathf.Clamp(dt, -most, most);
                var j = _free.Solve(_giveGrip, lost, turned, 0f);
                if (Turn(_frameStart, j) > _jointStep + 1e-3f) continue;
                // It must close in on the aim (the yoke's stops can leave the aim out of its reach).
                float after = Mathf.Abs(Mathf.DeltaAngle(j.Shoulder + j.Elbow + j.ScreenYaw, _giveYaw)) + Mathf.Abs(_giveTilt - j.Tilt);
                if (after > left - 0.5f * SprungDoneDeg) break;
                if (!Keep(j, ref pen)) break;
                _sprung = true;
                return true;
            }

            _giving = false;
            return false;
        }

        // The yoke back toward the eye at the aim's speed, the grip where it is: the whole turn, else the yaw
        // alone, else the tilt alone (one may pass where both together brush something), each smaller where the
        // links would outrun their cap (near the fold a small turn of the face swings them far). Done when it's
        // there, or blocked every way.
        void SpringBack(Vector3 grip, Vector3 eye, float aim)
        {
            UpdateBoxes();
            float now = Penetration();
            var lost = new Vector3(float.NaN, 0f, 0f);
            for (int i = 0; i < 6; i++, aim *= 0.5f)
            {
                var whole = _free.Solve(grip, eye, _j, aim);
                if (i == 0 && Turn(_j, whole) < SprungDoneDeg) break;   // there
                var yawOnly = _j;
                yawOnly.ScreenYaw += (whole.Shoulder + whole.Elbow + whole.ScreenYaw) - (_j.Shoulder + _j.Elbow + _j.ScreenYaw);
                var tiltOnly = _j;
                tiltOnly.Tilt = whole.Tilt;
                for (int c = 0; c < 3; c++)
                {
                    var j = c == 0 ? whole : _free.Solve(grip, lost, c == 1 ? yawOnly : tiltOnly, 0f);
                    float turn = Turn(_j, j);
                    if (turn < SprungDoneDeg || turn > _jointStep + 1e-3f) continue;
                    if (Keep(j, ref now)) return;
                }
            }

            _sprung = false;
            Apply(_j);
        }

        // As a step, with the screen's aim taken from `from` (a turned yoke) and held.
        bool TryFrom(ArmJoints from, Vector3 target, ref float pen)
        {
            var j = _free.Solve(target, new Vector3(float.NaN, 0f, 0f), from, 0f);
            return Turn(_frameStart, j) <= _jointStep + 1e-3f && Keep(j, ref pen);
        }

        // Poses the arm; keeps it if no part goes deeper into a box than it was.
        bool Keep(ArmJoints j, ref float pen)
        {
            Apply(j);
            float p = Penetration();
            if (p > pen + 1e-7f)
            {
                _hit = true;
                return false;
            }
            _j = j;
            pen = p;
            return true;
        }

        // The most any joint turns between two poses, degrees.
        static float Turn(ArmJoints a, ArmJoints b) =>
            Mathf.Max(Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(a.Shoulder, b.Shoulder)), Mathf.Abs(a.Lift - b.Lift)),
                Mathf.Max(Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(a.Elbow, b.Elbow)), Mathf.Abs(Mathf.DeltaAngle(a.ScreenYaw, b.ScreenYaw))),
                    Mathf.Abs(a.Tilt - b.Tilt)));

        void GoHome(float dt, float realDt)
        {
            float t = Mathf.Min(1f, _homeT + dt / _homeSeconds);
            float s = t * t * (3f - 2f * t);
            var j = t >= 1f ? _stowedJ : ArmJoints.Lerp(_homeFrom, _stowedJ, s);
            UpdateBoxes();
            float now = Penetration();
            Apply(j);
            if (Penetration() > now + 1e-7f)
            {
                // Something is in the way (the cabin jolts under it): it waits, and tries again; blocked for good,
                // it stops where it is, out.
                Apply(_j);
                Refused++;
                _homeWait += realDt;
                if (_homeWait >= HomeWaitSeconds) _homeBound = false;
                return;
            }

            _homeT = t;
            _homeWait = 0f;
            _j = j;
            if (_homeT < 1f) return;
            _homeBound = false;
            _stowed = true;
            Clunk(0.6f);
            if (haptics != null && _lastHolder >= 0) haptics.Pulse((Hand)_lastHolder, 0.6f, 0.06f);
            Stowed?.Invoke();
        }

        static bool Moved(ArmJoints a, ArmJoints b) => Turn(a, b) > MovedDeg;

        // The pilot's head (else the eye point) in the bracket's frame; NaN with neither (the aim stays). The head
        // only in play: out of it the XR camera sits at the rig's floor offset, not where a head would be.
        Vector3 Eye()
        {
            Transform t = head != null && Application.isPlaying && head.gameObject.activeInHierarchy ? head : eyePoint;
            return t != null ? Local(t.position) : new Vector3(float.NaN, float.NaN, float.NaN);
        }

        // ---- keep-out ----------------------------------------------------------------------------

        Transform Frame => upper != null && upper.parent != null ? upper.parent : transform;

        // The keep-out boxes as they are now (the cabin jolts), in the bracket's frame.
        void UpdateBoxes()
        {
            Matrix4x4 toFrame = Frame.worldToLocalMatrix;
            _boxCount = 0;
            for (int i = 0; i < _keepOutParts.Length; i++)
            {
                // A part's renderers and its keep-out volumes (a control's whole travel), as one box.
                var rs = _keepOutParts[i];
                var vs = _keepOutVolumes[i];
                if (rs.Length + vs.Length == 0) continue;
                Bounds b = rs.Length > 0 ? ToFrame(toFrame * rs[0].localToWorldMatrix, rs[0].localBounds)
                    : ToFrame(toFrame * vs[0].transform.localToWorldMatrix, vs[0].Box);
                for (int k = 1; k < rs.Length; k++) b.Encapsulate(ToFrame(toFrame * rs[k].localToWorldMatrix, rs[k].localBounds));
                for (int k = 0; k < vs.Length; k++) b.Encapsulate(ToFrame(toFrame * vs[k].transform.localToWorldMatrix, vs[k].Box));
                _boxes[_boxCount++] = b;
            }

            if (_knees)
            {
                Matrix4x4 m = toFrame * seat.parent.localToWorldMatrix;
                _boxes[_boxCount++] = ToFrame(m, _kneeL);
                _boxes[_boxCount++] = ToFrame(m, _kneeR);
            }
        }

        // How far the moving parts are into the boxes, summed (0: clear).
        float Penetration()
        {
            if (_boxCount == 0) return 0f;
            Matrix4x4 toFrame = Frame.worldToLocalMatrix;
            float sum = 0f;
            for (int i = 0; i < _parts.Length; i++)
            {
                var r = _parts[i];
                Bounds a = ToFrame(toFrame * r.localToWorldMatrix, r.localBounds);
                for (int k = 0; k < _boxCount; k++)
                {
                    Bounds b = _boxes[k];
                    float d = Mathf.Min(b.max.x - Slack - a.min.x, a.max.x - b.min.x - Slack);
                    if (d <= 0f) continue;
                    d = Mathf.Min(d, Mathf.Min(b.max.y - Slack - a.min.y, a.max.y - b.min.y - Slack));
                    if (d <= 0f) continue;
                    d = Mathf.Min(d, Mathf.Min(b.max.z - Slack - a.min.z, a.max.z - b.min.z - Slack));
                    if (d > 0f) sum += d;
                }
            }

            return sum;
        }

        // A box through a matrix, as the box around it.
        static Bounds ToFrame(Matrix4x4 m, Bounds local)
        {
            Vector3 c = m.MultiplyPoint3x4(local.center), e = local.extents;
            var ext = new Vector3(
                Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
            return new Bounds(c, ext * 2f);
        }

        // ---- posing ------------------------------------------------------------------------------

        // A bracket-frame point in the world (Local's inverse).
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

        void Apply(ArmJoints j)
        {
            if (upper == null || fore == null || yoke == null || screen == null) return;
            upper.localRotation = upperRest * Quaternion.Euler(0f, j.Shoulder, 0f);
            if (lift != null && foreMount != null)
            {
                lift.localRotation = liftRest * Quaternion.Euler(-j.Lift, 0f, 0f);
                if (tie != null) tie.localRotation = tieRest * Quaternion.Euler(-j.Lift, 0f, 0f);
                foreMount.localRotation = mountRest * Quaternion.Euler(j.Lift, 0f, 0f);   // turned back: the forearm stays level
            }

            fore.localRotation = foreRest * Quaternion.Euler(0f, j.Elbow, 0f);
            yoke.localRotation = yokeRest * Quaternion.Euler(0f, j.ScreenYaw, 0f);
            screen.localRotation = screenRest * Quaternion.Euler(j.Tilt, 0f, 0f);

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
