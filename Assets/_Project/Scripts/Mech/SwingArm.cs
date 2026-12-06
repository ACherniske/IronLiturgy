using System;
using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The settings screen's swing arm (settings-screen plan Task 5, design D7.2). One number,
    /// <see cref="Value"/>, 0 stowed flat on the wall to 1 deployed in front of the pilot, poses the four
    /// joints through <see cref="ArmPath"/>: <see cref="upper"/> (shoulder yaw about +Y), <see cref="fore"/>
    /// (elbow yaw), <see cref="yoke"/> (screen yaw) and <see cref="screen"/> (tilt about its +X). The hand
    /// on the grip drags it along the path; hand points are taken into the bracket's frame (the upper
    /// link's parent), so the mech moving under a still hand moves nothing. Pulled out it latches with a
    /// clunk and a kick in the hand; pushed home it stows with a softer clunk; let go it stays. One hand at
    /// a time. The grab seam (<see cref="BeginGrab"/>, <see cref="Drag"/>, <see cref="EndGrab"/>,
    /// <see cref="Tick"/>) is what the XRI select calls, and what the tests drive.
    /// </summary>
    public class SwingArm : XRBaseInteractable
    {
        [Tooltip("Swings about +Y at the shoulder hinge; its parent is the bracket (the arm's frame).")]
        [SerializeField] Transform upper;
        [Tooltip("Swings about +Y at the elbow, the upper link's length along +Z from the shoulder (it may hang off an elbow block: Upper/Lift/ForeMount/Fore).")]
        [SerializeField] Transform fore;
        [Tooltip("The screen's yaw about +Y at the wrist; its rest position is the forearm's length along +Z.")]
        [SerializeField] Transform yoke;
        [Tooltip("The screen's tilt about its +X.")]
        [SerializeField] Transform screen;
        [Tooltip("The grip's middle, in the screen's frame.")]
        [SerializeField] Vector3 handle = new Vector3(0.152f, 0.113f, -0.019f);
        [Tooltip("Stowed: shoulder yaw, elbow yaw, screen yaw, screen tilt (degrees).")]
        [SerializeField] Vector4 stowedPose = new Vector4(180f, -180f, -90f, 0f);
        [Tooltip("Deployed: shoulder yaw, elbow yaw, screen yaw, screen tilt (degrees).")]
        [SerializeField] Vector4 deployedPose = new Vector4(54f, -36f, -52f, 15f);
        [Tooltip("Where it starts, 0 (stowed) to 1 (deployed).")]
        [SerializeField] float start;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;
        [SerializeField, HideInInspector] Quaternion upperRest = Quaternion.identity;
        [SerializeField, HideInInspector] Vector3 upperRestPosition;
        [SerializeField, HideInInspector] Quaternion foreRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion yokeRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion screenRest = Quaternion.identity;
        [SerializeField, HideInInspector] bool hasRest;

        /// <summary>Pulled out to the latch.</summary>
        public event Action Latched;
        /// <summary>Pulled off the latch.</summary>
        public event Action Unlatched;
        /// <summary>Pushed home flat.</summary>
        public event Action Stowed;

        ArmPath _path;
        int _holder = -1;
        bool _pending;         // held, but the hand was lost at the grab: the first good point takes hold
        Vector3 _lastHand;     // the holding hand's last good point, in the bracket's frame
        bool _moving;
        float _posed = float.NaN;
        AudioClip _clunk;
        bool _ready;

        /// <summary>Where the arm is, 0 (stowed) to 1 (deployed). Setting it (a saved pose) moves it there
        /// at once, latched or stowed at an end, with no sound and no events.</summary>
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
                _path.Value = value;
                // Under a holding hand, the hand now holds it here (else the next drag pulls it back).
                if (_holder >= 0 && !_pending) _path.BeginGrab(_lastHand);
                _moving = false;
                Pose();
            }
        }

        public bool IsLatched => Path.IsLatched;
        public bool IsStowed => Path.IsStowed;

        /// <summary>The last frame moved it.</summary>
        public bool IsMoving => _moving;

        public bool IsHeld => _holder >= 0;

        ArmPath Path
        {
            get
            {
                Init();
                return _path;
            }
        }

        /// <summary>Sets the arm up from code (builders and tests); the joints must be at their authored rest (zero pose).</summary>
        public void Bind(Transform upperLink, Transform foreLink, Transform yokeJoint, Transform screenJoint, Vector3 grip)
        {
            // Bound again to the same joints (a builder on a placed, posed arm): the rests it has stand.
            if (!hasRest || upper != upperLink || fore != foreLink || yoke != yokeJoint || screen != screenJoint)
            {
                upperRest = upperLink.localRotation;
                upperRestPosition = upperLink.localPosition;
                foreRest = foreLink.localRotation;
                yokeRest = yokeJoint.localRotation;
                screenRest = screenJoint.localRotation;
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

            // Shoulder to elbow in the upper link's frame: Fore may hang off an elbow block (Upper/Lift/ForeMount/Fore).
            float upperLength = fore != null && upper != null ? upper.InverseTransformPoint(fore.position).magnitude : 0.22f;
            float foreLength = yoke != null ? yoke.localPosition.magnitude : 0.20f;
            _path = new ArmPath(upperLength, foreLength, new[] { 0f, 1f }, new[] { ToPose(stowedPose), ToPose(deployedPose) })
            {
                HandleOffset = handle,
            };
            _path.Value = start;
            _holder = -1;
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
            Pose();
        }

        static ArmPose ToPose(Vector4 v) => new ArmPose(v.x, v.y, v.z, v.w);

        // ---- the grab seam -----------------------------------------------------------------------

        /// <summary>A hand takes the grip at <paramref name="handWorld"/>. False (ignored) while the other hand holds it.</summary>
        public bool BeginGrab(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder >= 0 && _holder != (int)hand) return false;
            _holder = (int)hand;
            _pending = true;
            TakeHold(Local(handWorld));
            return true;
        }

        /// <summary>The holding hand is at <paramref name="handWorld"/> this frame; any other hand is ignored.</summary>
        public void Drag(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder != (int)hand) return;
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

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        /// <summary>The holding hand lets go: the arm stays where it is. Any other hand is ignored.</summary>
        public void EndGrab(Hand hand)
        {
            Init();
            if (_holder != (int)hand) return;
            _holder = -1;
            _pending = false;
            _path.EndGrab();
        }

        /// <summary>One frame: follows the hand at the arm's speed, latching or stowing at the ends. A paused frame (dt 0) moves nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            float before = _path.Value;
            bool wasLatched = _path.IsLatched, wasStowed = _path.IsStowed;
            _path.Tick(dt);
            _moving = _path.Value != before;
            Pose();

            if (_path.IsLatched && !wasLatched)
            {
                Clunk(1f);
                if (haptics != null && _holder >= 0) haptics.Pulse((Hand)_holder, 0.8f, 0.08f);
                Latched?.Invoke();
            }
            else if (!_path.IsLatched && wasLatched) Unlatched?.Invoke();

            if (_path.IsStowed && !wasStowed)
            {
                Clunk(0.5f);
                Stowed?.Invoke();
            }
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
            if (v == _posed) return;   // unchanged: don't make the grip's collider re-sync
            _posed = v;
            ArmPose p = _path.Pose();
            upper.localRotation = upperRest * Quaternion.Euler(0f, p.ShoulderYaw, 0f);
            fore.localRotation = foreRest * Quaternion.Euler(0f, p.ElbowYaw, 0f);
            yoke.localRotation = yokeRest * Quaternion.Euler(0f, p.ScreenYaw, 0f);
            screen.localRotation = screenRest * Quaternion.Euler(p.ScreenTilt, 0f, 0f);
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
