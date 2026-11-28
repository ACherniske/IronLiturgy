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

        public UnityEvent onPulled = new UnityEvent();

        PullTrigger _pull;
        Vector3 _handleRest;

        /// <summary>How far the ring is pulled, 0 (rest) to 1 (full travel).</summary>
        public float Pull01 => _pull.Pull01;

        /// <summary>The hand that last pulled the ring.</summary>
        public Hand PulledBy { get; private set; } = Hand.Left;

        protected override void Awake()
        {
            base.Awake();
            _pull = new PullTrigger(maxTravel, returnSpeed, fireAt, rearmBelow);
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

            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic)
            {
                return;
            }

            bool held = isSelected;
            float handY = held ? LocalHandY(interactorsSelecting[0]) : 0f;
            bool fired = _pull.Update(held, handY, Time.deltaTime);

            if (handle != null)
            {
                handle.localPosition = _handleRest + Vector3.down * _pull.Travel;
            }

            if (fired)
            {
                onPulled.Invoke();
            }
        }

        public override Transform GetAttachTransform(IXRInteractor interactor) => handle;

        /// <summary>Puts the handle back at rest at once, armed (the chain tab, shown again for the next box).</summary>
        public void ResetPull()
        {
            _pull = new PullTrigger(maxTravel, returnSpeed, fireAt, rearmBelow);
            if (handle != null)
            {
                handle.localPosition = _handleRest;
            }
        }

        float LocalHandY(IXRInteractor interactor)
        {
            return transform.InverseTransformPoint(interactor.GetAttachTransform(this).position).y;
        }
    }
}
