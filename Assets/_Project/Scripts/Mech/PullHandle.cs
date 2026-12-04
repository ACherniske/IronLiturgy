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
        public float Pull01 => _pull.Pull01;

        /// <summary>How far the ring is pulled, metres.</summary>
        public float Travel => _pull != null ? _pull.Travel : 0f;

        /// <summary>Latched out (a latching handle).</summary>
        public bool IsLatched => _pull != null && _pull.IsLatched;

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
            bool held = isSelected;
            float handY = held ? LocalHandY(interactorsSelecting[0]) : 0f;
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

        float LocalHandY(IXRInteractor interactor)
        {
            return transform.InverseTransformPoint(interactor.GetAttachTransform(this).position).y;
        }
    }
}
