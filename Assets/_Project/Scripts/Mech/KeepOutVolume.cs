using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A box, in this object's frame, that the settings screen's free arm keeps out of besides the part's own
    /// renderers: a control's whole travel (the move stick tilted every way, the gear lever along its arc), so a
    /// screen parked beside a control is never in the way when the pilot moves it. Set by the cockpit's builder
    /// from a sweep of the control; nothing renders or collides.
    /// </summary>
    public sealed class KeepOutVolume : MonoBehaviour
    {
        [Tooltip("The kept-out box, in this object's frame.")]
        [SerializeField] Bounds box;

        public Bounds Box => box;

        /// <summary>Sets the box from code (builders and tests).</summary>
        public void Set(Bounds local) => box = local;

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.6f);
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
