using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>Where aim directions land on the flat canopy glass, for HUD marks drawn at true scale.</summary>
    public static class EnvelopeMap
    {
        /// <summary>
        /// Where a direction (yaw, pitch in degrees, from the eye point) crosses a flat glass
        /// <paramref name="glassDistance"/> metres straight ahead: x = d·tan(yaw),
        /// y = d·tan(pitch) / cos(yaw). Metres on the glass; x right, y up.
        /// </summary>
        public static Vector2 ToGlass(Vector2 yawPitch, float glassDistance)
        {
            float yaw = yawPitch.x * Mathf.Deg2Rad;
            float pitch = yawPitch.y * Mathf.Deg2Rad;
            return new Vector2(
                glassDistance * Mathf.Tan(yaw),
                glassDistance * Mathf.Tan(pitch) / Mathf.Cos(yaw));
        }
    }
}
