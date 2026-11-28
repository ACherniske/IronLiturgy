using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Select filter for cockpit controls: the hand's own near-grab sphere has to touch the
    /// control to grab it, with no extra slack, so the pointer ray can't take a control even
    /// when the hand rests just beside it (the throttle sits where the left hand rests). Controls marked
    /// for one hand refuse the other. A grab already made is kept, so a hand that
    /// keeps moving past the end of a control's travel doesn't drop it.
    /// </summary>
    public class CockpitGrabFilter : MonoBehaviour, IXRSelectFilter
    {
        [Tooltip("Which hands may grab this control: the throttle is LeftOnly, the aim stick RightOnly.")]
        [FormerlySerializedAs("leftHandOnly")]
        [SerializeField] GrabHand hands;
        [Tooltip("Near-grab radius to assume when the hand has no sphere caster, in metres.")]
        [SerializeField] float fallbackRadius = 0.1f;

        public bool canProcess => isActiveAndEnabled;

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (interactable.interactorsSelecting.Contains(interactor))
            {
                return true;
            }

            bool isLeft = interactor.handedness == InteractorHandedness.Left;
            return CockpitGrab.Allows(isLeft, hands, HandDistance(interactor, interactable, out float radius), radius);
        }

        // Distance from the hand's near-grab point to the closest point on the control's colliders.
        // Anything that isn't a hand (rays, gaze, poke) counts as out of reach.
        float HandDistance(IXRSelectInteractor interactor, IXRSelectInteractable interactable, out float radius)
        {
            radius = fallbackRadius;
            Vector3 origin;

            if (interactor is NearFarInteractor nearFar && nearFar.nearInteractionCaster != null)
            {
                origin = nearFar.nearInteractionCaster.effectiveCastOrigin.position;
                if (nearFar.nearInteractionCaster is SphereInteractionCaster sphere)
                {
                    radius = sphere.castRadius;
                }
            }
            else if (interactor is XRDirectInteractor direct)
            {
                origin = direct.transform.position;
            }
            else
            {
                return float.PositiveInfinity;
            }

            float best = float.PositiveInfinity;
            foreach (var col in interactable.colliders)
            {
                if (col != null && col.enabled)
                {
                    best = Mathf.Min(best, Vector3.Distance(origin, col.ClosestPoint(origin)));
                }
            }

            return best;
        }
    }
}
