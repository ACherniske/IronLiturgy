using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>Moves a speed toward a target by a limited amount per step, never past it.</summary>
    public static class SpeedRamp
    {
        /// <param name="current">Speed now (m/s).</param>
        /// <param name="target">Speed to approach (m/s).</param>
        /// <param name="maxDelta">Largest change allowed this step (acceleration × dt).</param>
        /// <returns>The new speed. A large frame hitch can't overshoot the target.</returns>
        public static float Step(float current, float target, float maxDelta)
        {
            return Mathf.MoveTowards(current, target, maxDelta);
        }
    }
}
