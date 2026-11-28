using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Converts between an aim as (yaw, pitch) in degrees and a unit direction.
    /// Yaw turns right about +Y; pitch tilts up; (0, 0) looks down +Z.
    /// </summary>
    public static class AimMath
    {
        /// <summary>The unit direction for (yaw, pitch) in degrees.</summary>
        public static Vector3 Direction(Vector2 yawPitch)
        {
            float yaw = yawPitch.x * Mathf.Deg2Rad;
            float pitch = yawPitch.y * Mathf.Deg2Rad;
            float flat = Mathf.Cos(pitch);
            return new Vector3(Mathf.Sin(yaw) * flat, Mathf.Sin(pitch), Mathf.Cos(yaw) * flat);
        }

        /// <summary>(yaw, pitch) in degrees for a direction (need not be unit length).</summary>
        public static Vector2 YawPitch(Vector3 direction)
        {
            float flat = Mathf.Sqrt(direction.x * direction.x + direction.z * direction.z);
            return new Vector2(
                Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg,
                Mathf.Atan2(direction.y, flat) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// The true angle in degrees between two aims. Not the flat yaw/pitch distance:
        /// near the top of the sky a yaw step covers less angle.
        /// </summary>
        public static float Separation(Vector2 a, Vector2 b)
        {
            Vector3 da = Direction(a);
            Vector3 db = Direction(b);
            // atan2(|a x b|, a . b) stays accurate for small angles, unlike acos.
            return Mathf.Atan2(Vector3.Cross(da, db).magnitude, Vector3.Dot(da, db)) * Mathf.Rad2Deg;
        }
    }
}
