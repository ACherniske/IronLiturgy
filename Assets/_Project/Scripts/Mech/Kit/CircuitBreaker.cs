using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The push-pull circuit breaker (overhead panels plan, Task 5; <see cref="BreakerRule"/>). A fingertip
    /// over the cap pushes it in (as <see cref="PushButton"/>: measured along the cap's parent's Y, so the
    /// panel's tilt and the mech's motion don't count; a finger that went through the panel must come back
    /// above the cap before it pushes again); a grab pulls it out. While a hand holds it, fingertips do
    /// nothing, and a second hand can't take it: one change, never two. Nobody on it, it latches flush or
    /// springs to full out, where the white band on its stem shows. The grab seam (<see cref="BeginGrab"/>,
    /// <see cref="Drag"/>, <see cref="EndGrab"/>) and <see cref="Tick"/> are what XRI calls and the tests drive.
    /// </summary>
    public class CircuitBreaker : XRBaseInteractable
    {
        [Tooltip("The moving cap; its origin at its top face, authored in (flush).")]
        [SerializeField] Transform cap;
        [SerializeField] Fingertips fingertips;
        [SerializeField] bool startIn = true;
        [Tooltip("Radius of the touch area round the cap's axis, metres.")]
        [SerializeField] float touchRadius = 0.0065f;
        [Tooltip("How far below the cap's flush top a fingertip still counts (pushed through).")]
        [SerializeField] float reach = 0.02f;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;
        [SerializeField, HideInInspector] Vector3 capRest;
        [SerializeField, HideInInspector] bool hasRest;

        /// <summary>Raised with the new state: true when pushed in, false when pulled out.</summary>
        public UnityEvent<bool> onChanged = new UnityEvent<bool>();

        BreakerRule _rule;
        int _holder = -1;
        int _touching = -1;
        float _grabY;
        float _outAtGrab;
        float _posed = float.NaN;
        readonly bool[] _armed = { true, true };
        bool _ready;
        AudioClip _click;

        public bool IsIn { get { Init(); return _rule.IsIn; } }
        public bool IsHeld => _holder >= 0;

        /// <summary>Sets the parts from code (builders and tests); the cap must be at its authored rest (in).</summary>
        public void Bind(Transform capTransform, Fingertips tips)
        {
            if (!hasRest || cap != capTransform) capRest = capTransform.localPosition;
            hasRest = true;
            cap = capTransform;
            fingertips = tips;
            _ready = false;
            Init();
        }

        /// <summary>Sets the state from code, the cap at its end; <paramref name="notify"/> raises <see cref="onChanged"/> if it changed.</summary>
        public void Set(bool isIn, bool notify)
        {
            Init();
            bool was = _rule.IsIn;
            _rule.Set(isIn);
            Pose();
            if (notify && was != isIn) onChanged.Invoke(isIn);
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
            // Placed from its prefab, it can't name the scene's rig: take the scene's Fingertips, as PokeSwitch does
            // (look gate 2, owner 2026-12-09: breakers wouldn't push in, three-way switches and buttons did nothing).
            if (fingertips == null) fingertips = FindAnyObjectByType<Fingertips>();
            _rule = new BreakerRule();
            _rule.Set(startIn);
            _holder = _touching = -1;
            _posed = float.NaN;
            if (cap != null && !hasRest)
            {
                capRest = cap.localPosition;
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

        /// <summary>A hand takes the cap at <paramref name="handWorld"/>. False (refused) while the other hand holds it.</summary>
        public bool BeginGrab(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder >= 0 && _holder != (int)hand) return false;
            if (!Finite(handWorld)) return false;
            _holder = (int)hand;
            _touching = -1;
            _grabY = Local(handWorld).y;
            _outAtGrab = _rule.CapOut;
            return true;
        }

        /// <summary>The holding hand is at <paramref name="handWorld"/>; any other hand is ignored.</summary>
        public void Drag(Hand hand, Vector3 handWorld)
        {
            Init();
            if (_holder != (int)hand || !Finite(handWorld)) return;
            bool was = _rule.IsIn;
            _rule.Pull(_outAtGrab + Local(handWorld).y - _grabY);
            if (_rule.IsIn != was) Changed(hand);
            Pose();
        }

        /// <summary>The holding hand lets go; any other hand is ignored.</summary>
        public void EndGrab(Hand hand)
        {
            Init();
            if (_holder != (int)hand) return;
            _holder = -1;
            for (int h = 0; h < 2; h++) _armed[h] = false;   // a finger on the cap now must come back above it first
            _rule.Release();
            Pose();
        }

        /// <summary>One frame: the deepest fingertip over the cap pushes it; nobody on it, it goes to its end.
        /// A paused frame (dt 0) changes nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (cap == null || !(dt > 0f) || _holder >= 0) return;

            int hand = -1;
            float lowest = 0f;
            for (int h = 0; h < 2; h++)
            {
                if (fingertips == null || !fingertips.TryGet((Hand)h, out Vector3 world))
                {
                    _armed[h] = false;
                    continue;
                }
                Vector3 p = Local(world);
                bool over = p.x * p.x + p.z * p.z <= touchRadius * touchRadius;
                if (p.y >= _rule.CapOut) _armed[h] = true;                                   // above the cap's top
                else if (p.y < -reach || !over) _armed[h] = false;                           // through the panel, or beside the cap
                if (!_armed[h] || !over || p.y >= _rule.CapOut + 0.0005f) continue;          // not on it
                if (hand < 0 || p.y < lowest)
                {
                    lowest = p.y;
                    hand = h;
                }
            }

            if (hand >= 0 && _touching < 0 && haptics != null) haptics.Pulse((Hand)hand, 0.15f, 0.02f);
            _touching = hand;
            if (hand >= 0)
            {
                bool was = _rule.IsIn;
                _rule.Push(BreakerRule.Travel - lowest);
                if (_rule.IsIn != was) Changed((Hand)hand);
            }
            else
            {
                _rule.Release();
            }

            Pose();
        }

        // A world point in the cap's frame: from its flush top, in its parent's axes.
        Vector3 Local(Vector3 world)
        {
            Vector3 p = cap != null && cap.parent != null ? cap.parent.InverseTransformPoint(world) : world;
            return p - capRest;
        }

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        void Changed(Hand hand)
        {
            if (sound != null && _click != null) sound.PlayOneShot(_click, 0.9f);
            if (haptics != null) haptics.Pulse(hand, 0.3f, 0.03f);
            onChanged.Invoke(_rule.IsIn);
        }

        void Pose()
        {
            if (cap == null || _rule.CapOut == _posed) return;   // unchanged: don't make the collider re-sync
            _posed = _rule.CapOut;
            cap.localPosition = capRest + Vector3.up * _posed;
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

        public override Transform GetAttachTransform(IXRInteractor interactor) => cap != null ? cap : transform;

        static Hand HandOf(IXRInteractor interactor) =>
            interactor.handedness == InteractorHandedness.Right ? Hand.Right : Hand.Left;
    }
}
