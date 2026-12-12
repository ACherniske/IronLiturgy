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

        /// <summary>
        /// The lock may hold it: <see cref="CanLock"/>, this component enabled, and the object shown.
        /// A target hidden or switched off while locked drops the lock on the next frame (review R2).
        /// </summary>
        public bool IsLockable => CanLock && enabled && gameObject.activeInHierarchy;

        static readonly System.Collections.Generic.List<Lockable> s_all = new System.Collections.Generic.List<Lockable>();

        /// <summary>Every enabled Lockable (the gaze picks the nearest one within a couple of degrees).</summary>
        public static System.Collections.Generic.IReadOnlyList<Lockable> All => s_all;

        void OnEnable() => s_all.Add(this);

        void OnDisable() => s_all.Remove(this);
    }
}
