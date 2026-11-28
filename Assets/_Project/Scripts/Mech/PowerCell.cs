using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The mech's power cell: a heavy block with a handle that lives in a bracket on the left wall and
    /// goes into the cell slot to start the mech. It is never spent, so the tidy-up rule (its
    /// <see cref="LooseItem"/>) always brings it back to the bracket.
    /// </summary>
    [RequireComponent(typeof(LooseItem))]
    public class PowerCell : MonoBehaviour
    {
        LooseItem _item;

        public LooseItem Item => _item != null ? _item : (_item = GetComponent<LooseItem>());
    }
}
