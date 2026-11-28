using System.Collections.Generic;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>Picks the target nearest the gaze (owner ruling 2026-11-28: within 2 deg counts, though the gaze ray misses it).</summary>
    public static class GazePick
    {
        /// <summary>The index of the aim (yaw, pitch) nearest <paramref name="gaze"/> by true angle, if within <paramref name="maxDegrees"/>; else -1.</summary>
        public static int Nearest(Vector2 gaze, List<Vector2> aims, float maxDegrees)
        {
            int best = -1;
            float bestSep = maxDegrees;
            for (int i = 0; i < aims.Count; i++)
            {
                float sep = AimMath.Separation(gaze, aims[i]);
                if (sep <= bestSep)
                {
                    bestSep = sep;
                    best = i;
                }
            }

            return best;
        }
    }
}
