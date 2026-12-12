using System;
using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K8, a throttle-style lever with a lift-over gate (control kit Task 8). <see cref="lever"/> swings
    /// about its own rest X axis through its origin (the pivot), <see cref="maxAngle"/> either side of
    /// upright; forward (1) is up the panel, the rest's -Z, and back (0) toward the pilot. While held it
    /// follows the hand through <see cref="LeverArc"/> (relative to the grab, in the lever's parent's
    /// frame, so the mech moving under a still hand doesn't move it) and <see cref="GatedDetents"/>:
    /// CUTOFF [0, 0.3) and IDLE [0.3, 1], a gate at 0.15 that holds it from behind unless the hand is
    /// lifted <see cref="liftToOpen"/> along the lever from where it grabbed. Lifted, the lever goes to
    /// the hand at once (the hand wins). The lever rises with the lift, up to <see cref="liftShown"/>,
    /// so its pawl clears the gate tooth. Let go, it settles to the nearest stop. One hand at a time.
    /// The grab seam (<see cref="BeginGrab"/>, <see cref="Drag"/>, <see cref="EndGrab"/>, <see cref="Tick"/>)
    /// is what the XRI select calls, and what the tests drive.
    /// </summary>
    public class KitLever : XRBaseInteractable
    {
        [Tooltip("Swings about its rest X axis; its origin at the pivot.")]
        [SerializeField] Transform lever;
        [Tooltip("Swing either side of upright, degrees.")]
        [SerializeField] float maxAngle = 30f;
        [Tooltip("Where it starts, 0 (CUTOFF, toward the pilot) to 1 (full forward).")]
        [SerializeField] float start;
        [Tooltip("Each band's lower edge along the travel: CUTOFF, IDLE.")]
        [SerializeField] float[] bandEdges = { 0f, 0.3f };
        [Tooltip("The gate, inside the first band.")]
        [SerializeField] float gateEdge = 0.15f;
        [Tooltip("The gate turned round: it stops the lever coming back from the band in front into the first band unless lifted (the throttle's Reverse); off, it stops the way out of the first band (K8).")]
        [SerializeField] bool gateBack;
        [Tooltip("How far the hand must lift along the lever to open the gate, metres.")]
        [SerializeField] float liftToOpen = 0.015f;
        [Tooltip("How far the lever itself rises with the lift, in the part's own metres (its pawl clears the gate tooth at any scale).")]
        [SerializeField] float liftShown = 0.004f;
        [Tooltip("Settling speed when let go, travel per second.")]
        [SerializeField] float settleSpeed = 2f;
        [Tooltip("Let go, it returns to its start (a sprung lever: the ammo bay's tip lever) instead of settling to a stop.")]
        [SerializeField] bool springBack;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;
        [SerializeField, HideInInspector] Quaternion leverRest = Quaternion.identity;
        [SerializeField, HideInInspector] Vector3 leverRestPosition;
        [SerializeField, HideInInspector] bool hasRest;

        /// <summary>Raised with the new band on every change (a push, a let-go to the nearest stop).</summary>
        public event Action<int> BandChanged;

        GatedDetents _rule;
        LeverArc _arc;
        float _value;
        float _settleTo = float.NaN;
        float _grabRadius;
        float _rise;
        float _posedValue = float.NaN;
        float _posedRise = float.NaN;
        int _holder = -1;
        AudioClip _click;
        bool _ready;

        /// <summary>The band: 0 CUTOFF, 1 IDLE.</summary>
        public int Band => Rule.Current;

        /// <summary>The lever's position, 0 (back) to 1 (forward).</summary>
        public float Normalized
        {
            get
            {
                Init();
                return _value;
            }
        }

        public bool IsHeld => _holder >= 0;

        /// <summary>A hand is on it: holding it, or (in play) reaching for it.</summary>
        public bool Touched => _holder >= 0 || isHovered || isSelected;

        bool _driven;

        /// <summary>The gate stays shut even to a lift (the throttle in a drive scheme with no reverse gear,
        /// <see cref="GearScheme"/>). The grip still rises with the hand; the lever just can't pass.</summary>
        public bool GateLocked { get; set; }

        /// <summary>Moves the lever from code (the showcase demo) to <paramref name="normalized"/>, as a
        /// hand would (held at the gate unless <paramref name="lifted"/>; same bands and clicks), no haptics.
        /// Ignored while a hand holds it. <see cref="EndDrive"/> lets go.</summary>
        public void Drive(float normalized, bool lifted)
        {
            Init();
            if (_holder >= 0 || float.IsNaN(normalized)) return;
            _driven = true;
            _settleTo = float.NaN;
            bool open = lifted && !GateLocked;
            _value = _rule.Clamp(normalized, open);
            _rise = lifted ? liftShown : 0f;
            if (_rule.Update(_value, open)) Changed(Hand.Left, false);
            Pose();
        }

        /// <summary>Lets go of a <see cref="Drive"/>: it settles to its stop as after a hand.</summary>
        // A sprung lever goes home: the gate rule is told it is there now (else, let go from behind the gate, it still
        // holds the lever behind it and the next grab snaps the lever back there: phase review).
        float SpringHome()
        {
            _rule.Release(start);
            return start;
        }

        public void EndDrive()
        {
            if (!_driven) return;
            _driven = false;
            if (_holder >= 0) return;
            _rise = 0f;
            int before = _rule.Current;
            _settleTo = springBack ? SpringHome() : _rule.Release(_value);
            if (_rule.Current != before) Changed(Hand.Left, false);
            Pose();
        }

        GatedDetents Rule
        {
            get
            {
                Init();
                return _rule;
            }
        }

        /// <summary>Sets the lever from code (builders and tests); the lever must be at its authored rest (upright).</summary>
        public void Bind(Transform leverTransform, float swing, float startAt)
        {
            if (!hasRest || lever != leverTransform)
            {
                leverRest = leverTransform.localRotation;
                leverRestPosition = leverTransform.localPosition;
            }

            hasRest = true;
            lever = leverTransform;
            maxAngle = swing;
            start = startAt;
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
            _rule = new GatedDetents(bandEdges, 0.03f, 0, gateEdge, gateBack);
            _arc = new LeverArc(maxAngle, 0f);
            _value = _rule.Release(start);
            _settleTo = float.NaN;
            _holder = -1;
            _rise = 0f;
            _posedValue = _posedRise = float.NaN;
            if (lever != null && !hasRest)
            {
                leverRest = lever.localRotation;
                leverRestPosition = lever.localPosition;
                hasRest = true;
            }

            if (sound == null && Application.isPlaying)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }

            if (sound != null) sound.playOnAwake = false;
            _click = MechSounds.SwitchClick();
            Pose();
        }

        // ---- the grab seam -----------------------------------------------------------------------

        /// <summary>A hand takes the lever at <paramref name="handWorld"/>. False (ignored) while the other hand holds it.</summary>
        public bool BeginGrab(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder >= 0 && _holder != (int)hand) return false;
            _holder = (int)hand;
            _driven = false;
            Vector3 local = Local(handWorld);
            _arc.Place(_value);
            _arc.BeginGrab(local);
            _grabRadius = Radius(local);
            _settleTo = float.NaN;
            return true;
        }

        /// <summary>The holding hand is at <paramref name="handWorld"/> this frame; any other hand is ignored.</summary>
        public void Drag(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder != (int)hand) return;
            if (!Finite(handWorld)) return;   // a lost hand position doesn't poison the lever (review finding 5)
            Vector3 local = Local(handWorld);
            _arc.Drag(local);
            float k = WorldPerLocal();
            float lift = (Radius(local) - _grabRadius) * k;   // metres in the world, at any part scale
            bool lifted = lift >= liftToOpen && !GateLocked;
            _value = _rule.Clamp(_arc.Normalized, lifted);
            _rise = Mathf.Clamp01(lift / liftToOpen) * liftShown;   // the model's own: its pawl clears its tooth at any size
            if (_rule.Update(_value, lifted)) Changed(hand, true);
            Pose();
        }

        /// <summary>The holding hand lets go; any other hand is ignored.</summary>
        public void EndGrab(Hand hand)
        {
            Init();
            if (_holder != (int)hand) return;
            _holder = -1;
            _rise = 0f;
            int before = _rule.Current;
            _settleTo = springBack ? SpringHome() : _rule.Release(_value);
            if (_rule.Current != before) Changed(hand, false);
            Pose();
        }

        /// <summary>One frame: settles to its stop while nobody holds it. A paused frame (dt 0) moves nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!(dt > 0f) || _holder >= 0 || float.IsNaN(_settleTo)) return;
            _value = Mathf.MoveTowards(_value, _settleTo, settleSpeed * dt);
            if (_value == _settleTo) _settleTo = float.NaN;
            Pose();
        }

        // A world point in the lever's swing frame: from the pivot, in the rest's axes, +Z forward
        // (the rest's -Z: up the panel).
        Vector3 Local(Vector3 world)
        {
            Vector3 p = lever != null && lever.parent != null ? lever.parent.InverseTransformPoint(world) : world;
            p = Quaternion.Inverse(leverRest) * (p - leverRestPosition);
            p.z = -p.z;
            return p;
        }

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        // The gate tooth fills the travel between the gate and the band above it (IDLE): there the pawl
        // must be up over it. Lifted it is; brought back unlifted (no lift needed back to CUTOFF) it rides
        // up the tooth's front and drops behind it at the gate (owner, headset: it went through the tooth).
        float OverTooth(float n)
        {
            float lo = gateEdge, hi = bandEdges.Length > 1 ? bandEdges[1] : gateEdge;
            if (!(n > lo && n < hi)) return 0f;
            const float Ramp = 0.02f;
            return liftShown * Mathf.Min(Mathf.Clamp01((n - lo) / Ramp), Mathf.Clamp01((hi - n) / Ramp));
        }

        // World metres per unit of the lever's parent (a kit part scaled up in a scene: uniform).
        float WorldPerLocal()
        {
            float k = lever != null && lever.parent != null ? Mathf.Abs(lever.parent.lossyScale.y) : 1f;
            return k > 1e-6f ? k : 1f;
        }

        static float Radius(Vector3 local) => Mathf.Sqrt(local.y * local.y + local.z * local.z);

        void Changed(Hand hand, bool haptic)
        {
            if (sound != null && _click != null) sound.PlayOneShot(_click, 0.9f);
            if (haptic && haptics != null) haptics.Pulse(hand, 0.4f, 0.05f);
            BandChanged?.Invoke(_rule.Current);
        }

        void Pose()
        {
            if (lever == null) return;
            float rise = Mathf.Max(_rise, OverTooth(_value));
            if (_value == _posedValue && rise == _posedRise) return;   // unchanged: don't make the collider re-sync
            _posedValue = _value;
            _posedRise = rise;
            float a = Mathf.Lerp(-maxAngle, maxAngle, _value);
            Quaternion r = leverRest * Quaternion.Euler(-a, 0f, 0f);
            lever.localRotation = r;
            lever.localPosition = leverRestPosition + r * (Vector3.up * rise);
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

        public override Transform GetAttachTransform(IXRInteractor interactor) => lever != null ? lever : transform;

        // As the other kit controls: Right is Right, anything else Left.
        static Hand HandOf(IXRInteractor interactor) =>
            interactor.handedness == InteractorHandedness.Right ? Hand.Right : Hand.Left;
    }
}
