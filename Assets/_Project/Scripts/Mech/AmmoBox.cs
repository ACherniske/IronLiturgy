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

        LooseItem _item;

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
