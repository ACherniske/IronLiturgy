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
    /// keeps moving past the end of a control's travel doesn't drop it. A socket (box mount,
    /// cell slot) is always let through; its interaction layer decides what it takes.
    /// </summary>
    public class CockpitGrabFilter : MonoBehaviour, IXRSelectFilter
    {
        [Tooltip("Which hands may grab this control: the throttle is LeftOnly, the aim stick RightOnly.")]
        [FormerlySerializedAs("leftHandOnly")]
        [SerializeField] GrabHand hands;
        [Tooltip("Near-grab radius to assume when the hand has no sphere caster, in metres.")]
        [SerializeField] float fallbackRadius = 0.1f;

        [Tooltip("The furthest a hand's grab point may be from this control's colliders, in metres; 0 takes the hand's own near-grab radius (10 cm). The throttle's is 3 cm, so a hand at its panel's switches doesn't take the lever.")]
        [SerializeField] float reach;

        public bool canProcess => isActiveAndEnabled;

        /// <summary>The reach for a hand whose own near-grab radius is <paramref name="casterRadius"/>:
        /// this control's <see cref="reach"/> if it has a shorter one.</summary>
        public float ReachFor(float casterRadius) => reach > 0f ? Mathf.Min(reach, casterRadius) : casterRadius;

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (interactable.interactorsSelecting.Contains(interactor))
            {
                return true;
            }

            bool isLeft = interactor.handedness == InteractorHandedness.Left;
            GrabberKind kind = KindOf(interactor, fallbackRadius, out Vector3 origin, out float radius);
            float distance = kind == GrabberKind.Hand ? SurfaceDistance(origin, interactable, out _) : float.PositiveInfinity;
            return CockpitGrab.Allows(kind, isLeft, hands, distance, ReachFor(radius));
        }

        /// <summary>What <paramref name="interactor"/> is: a socket takes items; a hand grabs from its near-grab point
        /// (<paramref name="origin"/>, <paramref name="radius"/>, or <paramref name="fallbackRadius"/> with no sphere
        /// caster); anything else (rays, gaze, poke) is Other. <see cref="HandGrabPick"/> measures from the same point.</summary>
        public static GrabberKind KindOf(IXRInteractor interactor, float fallbackRadius, out Vector3 origin, out float radius)
        {
            radius = fallbackRadius;
            origin = default;

            if (interactor is XRSocketInteractor)
            {
                return GrabberKind.Socket;
            }

            if (interactor is NearFarInteractor nearFar && nearFar.nearInteractionCaster != null)
            {
                origin = nearFar.nearInteractionCaster.effectiveCastOrigin.position;
                if (nearFar.nearInteractionCaster is SphereInteractionCaster sphere)
                {
                    radius = sphere.castRadius;
                }

                return GrabberKind.Hand;
            }

            if (interactor is XRDirectInteractor direct)
            {
                origin = direct.transform.position;
                return GrabberKind.Hand;
            }

            return GrabberKind.Other;
        }

        /// <summary>Distance from <paramref name="origin"/> (a hand's near-grab point) to the closest point on the
        /// control's enabled colliders, that point in <paramref name="closest"/>; infinity with none.</summary>
        public static float SurfaceDistance(Vector3 origin, IXRInteractable interactable, out Vector3 closest)
        {
            float best = float.PositiveInfinity;
            closest = origin;
            foreach (var col in interactable.colliders)
            {
                if (col != null && col.enabled)
                {
                    Vector3 p = col.ClosestPoint(origin);
                    float d = Vector3.Distance(origin, p);
                    if (d < best)
                    {
                        best = d;
                        closest = p;
                    }
                }
            }

            return best;
        }
    }
}
