using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The pilot's two fingertips for the cockpit switches: the controllers' poke points. A hand whose
    /// controller is switched off (tracking lost) has no fingertip.
    /// </summary>
    public class Fingertips : MonoBehaviour
    {
        [SerializeField] Transform left;
        [SerializeField] Transform right;

        public void Bind(Transform leftTip, Transform rightTip)
        {
            left = leftTip;
            right = rightTip;
        }

        public bool TryGet(Hand hand, out Vector3 world)
        {
            Transform tip = hand == Hand.Left ? left : right;
            if (tip == null || !tip.gameObject.activeInHierarchy)
            {
                world = default;
                return false;
            }

            world = tip.position;
            return true;
        }
    }
}
