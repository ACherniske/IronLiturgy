using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The inside of the cockpit shell (floor to roof, wall to wall, seat back to canopy) as a
    /// box in this object's local space. The tidy-up rule uses it to tell a loose item still in
    /// the cockpit from one dropped over the sill.
    /// </summary>
    public class CockpitVolume : MonoBehaviour
    {
        [Tooltip("The cockpit's inside, in this object's local space, in metres.")]
        [SerializeField] Bounds localBounds = new Bounds(Vector3.zero, Vector3.one);

        public Bounds LocalBounds => localBounds;

        /// <summary>True if the world point is inside the cockpit.</summary>
        public bool Contains(Vector3 worldPoint)
        {
            return localBounds.Contains(transform.InverseTransformPoint(worldPoint));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireCube(localBounds.center, localBounds.size);
        }
    }
}
