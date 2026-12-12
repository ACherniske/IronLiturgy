using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A steel ammo box holding one chain of rounds. It lives in a rack slot, rides loose in the
    /// cockpit when dropped (<see cref="LooseItem"/>) and goes into the box mount to feed the gun.
    /// </summary>
    [RequireComponent(typeof(LooseItem))]
    public class AmmoBox : MonoBehaviour
    {
        [SerializeField] int rounds;
        [Tooltip("The round showing in the can's mouth. Hidden while the can feeds: the chain's tail round is it.")]
        [SerializeField] GameObject mouthRound;

        LooseItem _item;

        /// <summary>Seated in the feed (the chain carries the mouth round) or not.</summary>
        public void SetFeeding(bool feeding)
        {
            if (mouthRound != null)
            {
                mouthRound.SetActive(!feeding && rounds > 0);
            }
        }

        public int Rounds
        {
            get => rounds;
            set => rounds = Mathf.Max(0, value);
        }

        public LooseItem Item
        {
            get
            {
                if (_item == null)
                {
                    _item = GetComponent<LooseItem>();
                }

                return _item;
            }
        }
    }
}
