using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Gun convergence in torso space: both guns aim at one point on the pilot's aim line,
    /// so their shells cross there. Nearer than that point a shell stays on its own gun's
    /// side; beyond it, the shell has crossed over.
    /// </summary>
    public static class Convergence
    {
        /// <summary>The point <paramref name="range"/> metres along the aim from the eye.</summary>
        public static Vector3 AimPoint(Vector3 eye, Vector2 aim, float range)
        {
            return eye + AimMath.Direction(aim) * range;
        }

        /// <summary>Unit direction from a gun's pivot to the aim point.</summary>
        public static Vector3 ArmDirection(Vector3 armPivot, Vector3 aimPoint)
        {
            return (aimPoint - armPivot).normalized;
        }

        /// <summary>
        /// Metres a shell passes to the side of the aim line at <paramref name="trueDistance"/>
        /// when the guns converge at <paramref name="setRange"/>. Positive is the gun's own
        /// side; negative means it has crossed over.
        /// </summary>
        public static float MissOffset(float lateralOffset, float setRange, float trueDistance)
        {
            return lateralOffset * (1f - trueDistance / setRange);
        }
    }
}
