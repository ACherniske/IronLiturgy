using System;
using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K5/K6, a rotary switch you grab and twist (control kit Task 6). One hand at a time: a held knob
    /// can't be taken by the other hand. While held, the hand's twist since the grab, about the knob's
    /// axis and measured in the knob's parent's frame (so the mech turning or swaying under a still
    /// hand doesn't count, and nor does the swing of the wrist off the axis), turns the knob through
    /// <see cref="RotaryDetents"/>, with a click and an event for each detent crossed and a tick on that
    /// hand. Let go, it settles to the nearest detent; a spring rotary goes back from START to ON.
    /// The grab seam (<see cref="BeginGrab"/>, <see cref="Drag"/>, <see cref="EndGrab"/>, <see cref="Tick"/>)
    /// is what the XRI select calls, and what the tests drive.
    /// </summary>
    public class RotaryKnob : XRBaseInteractable
    {
        [Tooltip("Spins about its parent's up axis; its origin on that axis.")]
        [SerializeField] Transform knob;
        [SerializeField] int positions = 5;
        [SerializeField] float stepDegrees = 30f;
        [SerializeField] float hysteresisDegrees = 5f;
        [SerializeField] int start;
        [Tooltip("The spring-return position (START), or -1 for none.")]
        [SerializeField] int springFrom = -1;
        [Tooltip("The knob's turn at the first position, degrees about its axis (centres the arc on the knob's authored pointer).")]
        [SerializeField] float zeroAngle;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;
        [Tooltip("The knob's authored local rotation (pointer straight up the panel), captured by Bind.")]
        [SerializeField, HideInInspector] Quaternion knobRest = Quaternion.identity;
        [SerializeField, HideInInspector] bool hasRest;

        /// <summary>Raised with the new detent on every change (a twist, a let-go to the nearest, a spring-back).</summary>
        public event Action<int> Changed;

        RotaryDetents _rule;
        Quaternion _grabLocal;     // the hand at the grab, in the knob's parent's frame
        float _base;               // knob angle = _base + the hand's twist since the grab
        float _posed = float.NaN;  // the angle last written to the knob
        int _holder = -1;
        AudioClip _click;
        bool _ready;

        public int Index => Rule.Index;

        /// <summary>The knob's turn from the first position, degrees (where the hand has it while held).</summary>
        public float Angle => Rule.Angle;

        public bool IsHeld => _holder >= 0;

        /// <summary>A hand is on it: holding it, or (in play) reaching for it.</summary>
        public bool Touched => _holder >= 0 || isHovered || isSelected;

        public int Positions => positions;
        public float StepDegrees => stepDegrees;
        public int SpringFrom => springFrom;

        bool _driven;

        /// <summary>Turns the knob from code (the showcase demo, the key switch's demo) to
        /// <paramref name="angle"/> degrees from the first position, as a hand would: the same detents,
        /// clicks and Changed, no haptics. Ignored while a hand holds it. <see cref="EndDrive"/> lets go.</summary>
        public void Drive(float angle)
        {
            Init();
            if (_holder >= 0 || float.IsNaN(angle)) return;
            _driven = true;
            int before = _rule.Index;
            _rule.Drag(angle);
            Detents(before, Hand.Left, false);
            Pose();
        }

        /// <summary>Lets go of a <see cref="Drive"/>: it settles (or springs back) as after a hand.</summary>
        public void EndDrive()
        {
            if (!_driven) return;
            _driven = false;
            if (_holder >= 0) return;
            int before = _rule.Index;
            _rule.Release();
            Detents(before, Hand.Left, false);
        }

        /// <summary>Seconds held at the spring position (START) this time.</summary>
        public float HeldAtSpring => Rule.HeldSeconds;

        RotaryDetents Rule
        {
            get
            {
                Init();
                return _rule;
            }
        }

        /// <summary>Sets the knob from code (builders and tests); the knob must be at its authored rest (pointer up the panel).</summary>
        public void Bind(Transform knobTransform, int count, float step, int start = 0, int springFrom = -1, float zero = 0f)
        {
            // Bound again (the key, a builder re-run) to the same knob: keep its authored rest rather
            // than take the posed knob as the rest (review 6).
            if (!hasRest || knob != knobTransform) knobRest = knobTransform.localRotation;
            hasRest = true;
            knob = knobTransform;
            positions = count;
            stepDegrees = step;
            this.start = start;
            this.springFrom = springFrom;
            zeroAngle = zero;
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
            _rule = new RotaryDetents(positions, stepDegrees, hysteresisDegrees, start, springFrom);
            _holder = -1;
            _posed = float.NaN;
            if (knob != null && !hasRest)
            {
                // Added by hand: the knob as it stands is the authored rest.
                knobRest = knob.localRotation;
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

        /// <summary>A hand takes the knob. False (ignored) while the other hand holds it.</summary>
        public bool BeginGrab(Hand hand, Quaternion handRotation)
        {
            Init();
            if (_holder >= 0 && _holder != (int)hand) return false;
            _holder = (int)hand;
            _driven = false;   // a hand takes it from the demo where the demo had it
            _grabLocal = Local(handRotation);
            _base = _rule.Angle;
            return true;
        }

        /// <summary>The holding hand's rotation this frame; any other hand is ignored.</summary>
        public void Drag(Hand hand, Quaternion handRotation)
        {
            Init();
            if (_holder != (int)hand) return;
            float twist = Twist(Local(handRotation) * Quaternion.Inverse(_grabLocal));
            float want = _base + twist;
            int before = _rule.Index;
            _rule.Drag(want);
            // At an end stop the hand's extra twist is dropped, so turning back answers at once.
            if (Mathf.Abs(_rule.Angle - want) > 1e-4f) _base = _rule.Angle - twist;
            Detents(before, hand, true);
            Pose();
        }

        /// <summary>The holding hand lets go; any other hand is ignored.</summary>
        public void EndGrab(Hand hand)
        {
            Init();
            if (_holder != (int)hand) return;
            _holder = -1;
            int before = _rule.Index;
            _rule.Release();
            Detents(before, hand, true);
        }

        /// <summary>One frame: settles or springs back while nobody holds it.</summary>
        public void Tick(float dt)
        {
            Init();
            int before = _rule.Index;
            _rule.Tick(dt);
            Detents(before, Hand.Left, false);
            Pose();
        }

        // A world rotation in the knob's parent's frame.
        Quaternion Local(Quaternion world) =>
            knob != null && knob.parent != null ? Quaternion.Inverse(knob.parent.rotation) * world : world;

        // The twist of a parent-frame rotation about the knob's spin axis, degrees (swing-twist
        // decomposition; -180..180).
        float Twist(Quaternion delta)
        {
            Vector3 axis = knobRest * Vector3.up;
            Vector3 v = new Vector3(delta.x, delta.y, delta.z);
            float along = Vector3.Dot(v, axis);
            float w = delta.w;
            if (w < 0f)
            {
                w = -w;
                along = -along;
            }

            return 2f * Mathf.Atan2(along, w) * Mathf.Rad2Deg;
        }

        // A click and a Changed for each detent crossed since `before` (a tracking pop can cross
        // several in a frame, review 8), one tick on the hand.
        void Detents(int before, Hand hand, bool haptic)
        {
            int now = _rule.Index;
            if (now == before) return;
            int step = now > before ? 1 : -1;
            for (int i = before + step; ; i += step)
            {
                if (sound != null && _click != null) sound.PlayOneShot(_click, 0.8f);
                Changed?.Invoke(i);
                if (i == now) break;
            }

            if (haptic && haptics != null) haptics.Pulse(hand, 0.25f, 0.02f);
        }

        void Pose()
        {
            float a = zeroAngle + _rule.Angle;
            if (knob == null || a == _posed) return;   // unchanged: don't make the collider re-sync
            _posed = a;
            knob.localRotation = knobRest * Quaternion.Euler(0f, a, 0f);
        }

        // ---- XRI ---------------------------------------------------------------------------------

        public override bool IsSelectableBy(IXRSelectInteractor interactor) =>
            base.IsSelectableBy(interactor) && (!isSelected || IsSelected(interactor));

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            BeginGrab(HandOf(args.interactorObject), args.interactorObject.GetAttachTransform(this).rotation);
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
            // A paused frame (dt 0) turns nothing; the twist is measured from the grab, so nothing jumps after.
            if (isSelected && Time.deltaTime > 0f)
            {
                var interactor = interactorsSelecting[0];
                Drag(HandOf(interactor), interactor.GetAttachTransform(this).rotation);
            }

            Tick(Time.deltaTime);
        }

        public override Transform GetAttachTransform(IXRInteractor interactor) => knob != null ? knob : transform;

        // As PullHandle and ThrottleLever: Right is Right, anything else (Left, a None socket) Left.
        static Hand HandOf(IXRInteractor interactor) =>
            interactor.handedness == InteractorHandedness.Right ? Hand.Right : Hand.Left;
    }
}
