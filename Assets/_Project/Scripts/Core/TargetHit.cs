using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>A scored hit on a range target.</summary>
    public readonly struct TargetHit
    {
        /// <summary>Metres from the plate's centre, across its face.</summary>
        public readonly float OffsetFromCentre;

        /// <summary>The target's distance from the firing pad (m).</summary>
        public readonly float Range;

        /// <summary>Seconds since the target popped up.</summary>
        public readonly float SecondsUp;

        public TargetHit(float offsetFromCentre, float range, float secondsUp)
        {
            OffsetFromCentre = offsetFromCentre;
            Range = range;
            SecondsUp = secondsUp;
        }

        /// <summary>
        /// A hit at <paramref name="point"/> on a plate centred at <paramref name="plateCentre"/>
        /// facing <paramref name="plateNormal"/>: the miss is measured across the face, so a hit on
        /// the front surface (half the plate's thickness from its centre) at the middle reads 0.
        /// </summary>
        public static TargetHit At(Vector3 point, Vector3 plateCentre, Vector3 plateNormal, float range, float secondsUp)
        {
            float offset = Vector3.ProjectOnPlane(point - plateCentre, plateNormal).magnitude;
            return new TargetHit(offset, range, secondsUp);
        }
    }
}
