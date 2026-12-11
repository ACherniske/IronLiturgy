using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// An overhead pull ring. This object is the mount; <see cref="handle"/> slides down its
    /// local -Y with the hand while held and springs back up when let go. Pulling it most of
    /// the way fires <see cref="onPulled"/> once; it re-arms when the ring is nearly back up.
    /// A latching handle (the kit's T-handle) let go past <see cref="latchAt"/> stays out until pushed
    /// back. The handle slides along this object's -Y even when it isn't a child of it (a part's
    /// model keeps its own frame).
    /// </summary>
    public class PullHandle : XRBaseInteractable
    {
        [SerializeField] Transform handle;
        [Tooltip("Full pull distance, in metres.")]
        [SerializeField] float maxTravel = 0.15f;
        [Tooltip("Spring-back speed once released, in metres per second.")]
        [SerializeField] float returnSpeed = 0.6f;
        [Tooltip("Fraction of full travel that fires onPulled.")]
        [SerializeField] float fireAt = 0.85f;
        [Tooltip("Fraction of full travel the ring must return above before it can fire again.")]
        [SerializeField] float rearmBelow = 0.2f;
        [Tooltip("Let go past latchAt, it stays out until pushed back (the kit's T-handle).")]
        [SerializeField] bool latching;
        [Tooltip("Where the latch catches, a fraction of full travel.")]
        [SerializeField] float latchAt = 0.8f;

        [Tooltip("Only the hand holding it can have it: the other hand can't take it over (the kit's pulls). Off: hand to hand (the cockpit's pulls).")]
        [SerializeField] bool oneHand;

        public UnityEvent onPulled = new UnityEvent();

        PullTrigger _pull;
        Vector3 _handleRest;

        /// <summary>How far the ring is pulled, 0 (rest) to 1 (full travel).</summary>
        public float Pull01 => _pull != null ? _pull.Pull01 : 0f;

        /// <summary>How far the ring is pulled, metres.</summary>
        public float Travel => _pull != null ? _pull.Travel : 0f;

        /// <summary>Latched out (a latching handle).</summary>
        public bool IsLatched => _pull != null && _pull.IsLatched;

        /// <summary>Held by a hand, or pulled from code (<see cref="Drive"/>).</summary>
        public bool IsHeld => isSelected || _driven;

        /// <summary>A hand is on it: holding it, or reaching for it.</summary>
        public bool Touched => isSelected || isHovered;

        bool _driven;
        float _driveRef;   // the travel when the drive began
        float _driveY;

        /// <summary>Pulls the handle from code (the showcase demo) to <paramref name="pull01"/> of its
        /// travel, as a hand would (the same fire point and latch), no haptics. Ignored while a hand holds
        /// it. <see cref="EndDrive"/> lets go.</summary>
        public void Drive(float pull01)
        {
            if (isSelected || float.IsNaN(pull01)) return;
            if (_pull == null) ResetPull();
            if (!_driven)
            {
                _driven = true;
                _driveRef = _pull.Travel;
                _pull.BeginGrab(0f);
            }

            _driveY = _driveRef - Mathf.Clamp01(pull01) * maxTravel;
        }

        /// <summary>Lets go of a <see cref="Drive"/>: it springs back (or latches) as after a hand.</summary>
        public void EndDrive() => _driven = false;

        /// <summary>The hand that last pulled the ring.</summary>
        public Hand PulledBy { get; private set; } = Hand.Left;

        protected override void Awake()
        {
            base.Awake();
            _pull = new PullTrigger(maxTravel, returnSpeed, fireAt, rearmBelow) { Latching = latching, LatchAt = latchAt };
            if (handle != null)
            {
                _handleRest = handle.localPosition;
            }
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            _driven = false;   // a hand takes it from the demo where the demo had it
            _pull.BeginGrab(LocalHandY(args.interactorObject));
            PulledBy = args.interactorObject.handedness == InteractorHandedness.Right ? Hand.Right : Hand.Left;
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);

            if (updatePhase == XRInteractionUpdateOrder.UpdatePhase.Dynamic)
            {
                Step(Time.deltaTime);
            }
        }

        /// <summary>One frame: follows the holding hand or springs back, poses the handle, fires
        /// <see cref="onPulled"/>. XRI calls it each frame; the tests call it directly.</summary>
        public void Step(float dt)
        {
            if (_pull == null) ResetPull();
            bool held = isSelected || _driven;
            float handY = isSelected ? LocalHandY(interactorsSelecting[0]) : _driven ? _driveY : 0f;
            bool fired = _pull.Update(held, handY, dt);

            if (handle != null)
            {
                handle.localPosition = _handleRest + PullDirection() * _pull.Travel;
            }

            if (fired)
            {
                onPulled.Invoke();
            }
        }

        public override Transform GetAttachTransform(IXRInteractor interactor) => handle;

        /// <summary>With <c>oneHand</c>, only the hand already holding it (review finding 1).</summary>
        public override bool IsSelectableBy(IXRSelectInteractor interactor) =>
            base.IsSelectableBy(interactor) && (!oneHand || !isSelected || IsSelected(interactor));

        /// <summary>Puts the handle back at rest at once, armed (the chain tab, shown again for the next box).</summary>
        public void ResetPull()
        {
            _pull = new PullTrigger(maxTravel, returnSpeed, fireAt, rearmBelow) { Latching = latching, LatchAt = latchAt };
            if (handle != null)
            {
                handle.localPosition = _handleRest;
            }
        }

        // This object's -Y in the handle's parent's frame (just down when the handle is our child).
        Vector3 PullDirection()
        {
            Transform parent = handle.parent;
            if (parent == null || parent == transform) return Vector3.down;
            return parent.InverseTransformDirection(transform.TransformDirection(Vector3.down));
        }

        bool _reach;
        Vector3 _reachFrom;

        /// <summary>Measures the pull as the hand's distance from <paramref name="localPivot"/> (this object's
        /// frame) instead of how far down it is: a chain pulled aslant from where it leaves its guide.</summary>
        public void ReachFrom(Vector3 localPivot)
        {
            _reach = true;
            _reachFrom = localPivot;
        }

        /// <summary>How far out a hand at <paramref name="worldPoint"/> is, this object's units: down its -Y,
        /// or away from the pivot set by <see cref="ReachFrom"/>. The pull is how much this grows from the grab.</summary>
        public float DepthOf(Vector3 worldPoint)
        {
            Vector3 p = transform.InverseTransformPoint(worldPoint);
            return _reach ? Vector3.Distance(p, _reachFrom) : -p.y;
        }

        float LocalHandY(IXRInteractor interactor) => -DepthOf(interactor.GetAttachTransform(this).position);
    }
}
