using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The lever-lock toggle (overhead panels plan, Task 4): a toggle whose bat sits in a slotted
    /// collar, so it must be pulled out of the lock before it swings (<see cref="LeverLockRule"/>).
    /// <see cref="bat"/> swings about its rest X axis through its origin (the pivot): ON is up the panel
    /// (the rest's -Z), OFF toward the pilot. Held, the hand's pull along the bat (world metres) lifts
    /// it, and the hand's swing about the pivot (relative to the grab) swings it; the bat slides out
    /// with the pull, up to <see cref="liftShown"/>. Let go, it drops into the lock on its side. One
    /// hand at a time; the grab seam (<see cref="BeginGrab"/>, <see cref="Drag"/>, <see cref="EndGrab"/>,
    /// <see cref="Tick"/>) is what the XRI select calls, and what the tests drive.
    /// </summary>
    public class LeverLockToggle : XRBaseInteractable
    {
        [Tooltip("Swings about its rest X axis; its origin at the pivot.")]
        [SerializeField] Transform bat;
        [SerializeField] bool startOn;
        [Tooltip("How far the bat slides out of its lock at most, in the part's own metres.")]
        [SerializeField] float liftShown = 0.006f;
        [Tooltip("Dropping back into the lock when let go, degrees per second.")]
        [SerializeField] float dropSpeed = 600f;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;
        [SerializeField, HideInInspector] Quaternion batRest = Quaternion.identity;
        [SerializeField, HideInInspector] Vector3 batRestPosition;
        [SerializeField, HideInInspector] bool hasRest;

        /// <summary>Raised with the new state each time the bat passes the middle.</summary>
        public UnityEvent<bool> onChanged = new UnityEvent<bool>();

        LeverLockRule _rule;
        int _holder = -1;
        float _grabRadius;
        float _grabSwing;
        float _angleAtGrab;
        float _shownAngle;
        float _shownRise;
        float _posedAngle = float.NaN;
        float _posedRise = float.NaN;
        bool _ready;
        AudioClip _click;

        public bool IsOn { get { Init(); return _rule.IsOn; } }
        public bool IsHeld => _holder >= 0;

        /// <summary>Sets the bat from code (builders and tests); the bat must be at its authored rest (upright, seated).</summary>
        public void Bind(Transform batTransform, bool on)
        {
            if (!hasRest || bat != batTransform)
            {
                batRest = batTransform.localRotation;
                batRestPosition = batTransform.localPosition;
            }

            hasRest = true;
            bat = batTransform;
            startOn = on;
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
            _rule = new LeverLockRule(startOn);
            _holder = -1;
            _shownAngle = _rule.Angle;
            _shownRise = 0f;
            _posedAngle = _posedRise = float.NaN;
            if (bat != null && !hasRest)
            {
                batRest = bat.localRotation;
                batRestPosition = bat.localPosition;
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

        /// <summary>A hand takes the bat at <paramref name="handWorld"/>. False (refused) while the other hand holds it.</summary>
        public bool BeginGrab(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder >= 0 && _holder != (int)hand) return false;
            if (!Finite(handWorld)) return false;
            _holder = (int)hand;
            Vector3 local = Local(handWorld);
            _grabRadius = Radius(local);
            _grabSwing = Swing(local);
            _angleAtGrab = _rule.Angle;
            return true;
        }

        /// <summary>The holding hand is at <paramref name="handWorld"/> this frame; any other hand is ignored.</summary>
        public void Drag(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder != (int)hand || !Finite(handWorld)) return;
            Vector3 local = Local(handWorld);
            float pull = Radius(local) - _grabRadius;   // in the part's own metres
            bool was = _rule.IsOn;
            _rule.Step(pull * WorldPerLocal(), _angleAtGrab + Mathf.DeltaAngle(_grabSwing, Swing(local)));
            _shownAngle = _rule.Angle;
            float rise = Mathf.Clamp(pull, 0f, liftShown);
            // Off its locks the bat rides on the collar's top, out of the slots.
            if (Mathf.Abs(_shownAngle) < LeverLockRule.Throw - 0.5f) rise = Mathf.Max(rise, Mathf.Min(LeverLockRule.LiftToClear, liftShown));
            _shownRise = rise;
            if (_rule.IsOn != was) Changed(hand, true);
            Pose();
        }

        /// <summary>The holding hand lets go; any other hand is ignored.</summary>
        public void EndGrab(Hand hand)
        {
            Init();
            if (_holder != (int)hand) return;
            _holder = -1;
            _rule.Release();
        }

        /// <summary>Puts the bat ON or OFF at once, seated in its lock, without a click (a cold start, a power-up);
        /// <paramref name="notify"/> raises <see cref="onChanged"/> on a change. A hand holding it lets go of it.</summary>
        public void Set(bool on, bool notify = true)
        {
            Init();
            _holder = -1;
            bool changed = on != _rule.IsOn;
            _rule = new LeverLockRule(on);
            _shownAngle = _rule.Angle;
            _shownRise = 0f;
            Pose();
            if (changed && notify) onChanged.Invoke(on);
        }

        /// <summary>One frame: let go, the bat drops into its lock. A paused frame (dt 0) moves nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!(dt > 0f) || _holder >= 0) return;
            float target = _rule.Angle;
            if (_shownAngle == target && _shownRise == 0f) return;
            _shownAngle = Mathf.MoveTowards(_shownAngle, target, dropSpeed * dt);
            // It slides back into the slot once over it.
            _shownRise = _shownAngle == target ? Mathf.MoveTowards(_shownRise, 0f, liftShown * 20f * dt) : _shownRise;
            Pose();
        }

        // A world point in the bat's swing frame: from the pivot, in the rest's axes, +Z up the panel.
        Vector3 Local(Vector3 world)
        {
            Vector3 p = bat != null && bat.parent != null ? bat.parent.InverseTransformPoint(world) : world;
            p = Quaternion.Inverse(batRest) * (p - batRestPosition);
            p.z = -p.z;
            return p;
        }

        static float Swing(Vector3 local) => Mathf.Atan2(local.z, local.y) * Mathf.Rad2Deg;

        static float Radius(Vector3 local) => Mathf.Sqrt(local.y * local.y + local.z * local.z);

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        // World metres per unit of the bat's parent (a kit part scaled up in a scene: uniform).
        float WorldPerLocal()
        {
            float k = bat != null && bat.parent != null ? Mathf.Abs(bat.parent.lossyScale.y) : 1f;
            return k > 1e-6f ? k : 1f;
        }

        void Changed(Hand hand, bool haptic)
        {
            if (sound != null && _click != null) sound.PlayOneShot(_click, 0.9f);
            if (haptic && haptics != null) haptics.Pulse(hand, 0.4f, 0.05f);
            onChanged.Invoke(_rule.IsOn);
        }

        void Pose()
        {
            if (bat == null) return;
            if (_shownAngle == _posedAngle && _shownRise == _posedRise) return;   // unchanged: don't make the collider re-sync
            _posedAngle = _shownAngle;
            _posedRise = _shownRise;
            Quaternion r = batRest * Quaternion.Euler(-_shownAngle, 0f, 0f);
            bat.localRotation = r;
            bat.localPosition = batRestPosition + r * (Vector3.up * _shownRise);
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

        public override Transform GetAttachTransform(IXRInteractor interactor) => bat != null ? bat : transform;

        // As the other kit controls: Right is Right, anything else Left.
        static Hand HandOf(IXRInteractor interactor) =>
            interactor.handedness == InteractorHandedness.Right ? Hand.Right : Hand.Left;
    }
}
