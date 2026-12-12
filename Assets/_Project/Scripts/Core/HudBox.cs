using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Lays out a box outline on a world HUD mark scaled to one degree across (so one mark unit is
    /// 2 tan 0.5 deg of the distance to it).
    /// </summary>
    public static class HudBox
    {
        /// <summary>Where the box's edges sit, in mark units, for its half width and height in degrees.</summary>
        public static Vector2 Edge(Vector2 halfDegrees)
        {
            float unit = 2f * Mathf.Tan(0.5f * Mathf.Deg2Rad);
            return new Vector2(
                Mathf.Tan(halfDegrees.x * Mathf.Deg2Rad) / unit,
                Mathf.Tan(halfDegrees.y * Mathf.Deg2Rad) / unit);
        }
    }
}
