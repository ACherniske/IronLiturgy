using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The pilot's two fingertips for the cockpit switches: the controllers' poke points. A hand whose
    /// controller is switched off (tracking lost) has no fingertip, and neither has a hand holding
    /// something (its near-far interactor has a selection: a cell, a box, a lever), as with the old
    /// poke, which sat in the hand's interaction group (final review 4).
    /// </summary>
    public class Fingertips : MonoBehaviour
    {
        [SerializeField] Transform left;
        [SerializeField] Transform right;
        [Tooltip("The left hand's grab interactor: while it holds something the left fingertip is off.")]
        [SerializeField] XRBaseInteractor leftHand;
        [SerializeField] XRBaseInteractor rightHand;

        System.Func<Hand, bool> _holding;

        /// <param name="holding">Overrides the hands' grab interactors (tests): true while that hand holds something.</param>
        public void Bind(Transform leftTip, Transform rightTip, System.Func<Hand, bool> holding = null)
        {
            left = leftTip;
            right = rightTip;
            _holding = holding;
        }

        public bool TryGet(Hand hand, out Vector3 world)
        {
            Transform tip = hand == Hand.Left ? left : right;
            if (tip == null || !tip.gameObject.activeInHierarchy || Holding(hand))
            {
                world = default;
                return false;
            }

            world = tip.position;
            return true;
        }

        bool Holding(Hand hand)
        {
            if (_holding != null) return _holding(hand);
            XRBaseInteractor grab = hand == Hand.Left ? leftHand : rightHand;
            return grab != null && grab.hasSelection;
        }
    }
}
