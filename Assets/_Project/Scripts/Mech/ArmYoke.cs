using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Weapon arm plan Task 2 (design 2): the gun's yoke turns on the pedestal's ring with the arm's yaw only; the gun
    /// pitches between the yoke's trunnions. Run after <see cref="AimController"/> (order 10, in Update) each frame.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class ArmYoke : MonoBehaviour
    {
        [Tooltip("The arm pivot the aim turns (ArmPivot_R).")]
        [SerializeField] Transform pivot;
        [Tooltip("The yoke: turns about its parent's up only.")]
        [SerializeField] Transform yoke;

        void LateUpdate() => Follow();

        /// <summary>Sets the yoke's heading to the pivot's, about the yoke parent's up, with no pitch or roll.</summary>
        public void Follow()
        {
            if (pivot == null || yoke == null)
            {
                return;
            }

            Vector3 up = yoke.parent != null ? yoke.parent.up : Vector3.up;
            Vector3 heading = Vector3.ProjectOnPlane(pivot.forward, up);
            if (heading.sqrMagnitude < 1e-8f)
            {
                return;   // straight up or down: keep the last heading
            }

            yoke.rotation = Quaternion.LookRotation(heading, up);
        }
    }
}
