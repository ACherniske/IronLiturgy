using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A target the pilot can lock onto by looking at it. Put it on (or above) a collider on
    /// the Target layer; the gaze ray finds it with GetComponentInParent.
    /// </summary>
    public class Lockable : MonoBehaviour
    {
        [Tooltip("Where the guns converge and the brackets centre. This object's own position if empty.")]
        [SerializeField] Transform aimPoint;

        /// <summary>The point the lock aims at, in world space.</summary>
        public Vector3 AimPoint => aimPoint != null ? aimPoint.position : transform.position;

        /// <summary>Off (a target that is down or broken), the lock lets go and the gaze ignores it.</summary>
        public bool CanLock { get; set; } = true;
    }
}
