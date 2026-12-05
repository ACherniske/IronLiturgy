using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// The throttle lever's swing: a handle pivoting about the pivot's local X axis between
    /// -MaxAngle (full back, 0) and +MaxAngle (full forward, 1). The pilot's hand drags it
    /// relative to where they grabbed, so a grab never makes the lever jump, and letting go
    /// leaves it where it is. Points are in the pivot's local space: +Y up the handle, +Z forward.
    /// </summary>
    public sealed class LeverArc
    {
        // Treat a hand at or below the pivot as just above it, so the angle saturates at
        // +-90 by which side the hand is on instead of wrapping round to +-180.
        const float MinHeight = 1e-4f;

        float _grabOffset;   // hand angle minus lever angle at the moment of grabbing

        /// <param name="maxAngle">Swing either side of upright, in degrees.</param>
        /// <param name="startNormalized">Starting position, 0 (full back) to 1 (full forward).</param>
        public LeverArc(float maxAngle = 35f, float startNormalized = 0.325f)
        {
            MaxAngle = maxAngle;
            Normalized = Mathf.Clamp01(startNormalized);
        }

        /// <summary>Swing either side of upright, in degrees.</summary>
        public float MaxAngle { get; }

        /// <summary>Lever position, 0 (full back) to 1 (full forward).</summary>
        public float Normalized { get; private set; }

        /// <summary>Handle angle about local X in degrees; positive tilts the top forward.</summary>
        public float Angle => Mathf.Lerp(-MaxAngle, MaxAngle, Normalized);

        /// <summary>Angle of a hand point around the pivot, in degrees, ignoring sideways (X) offset.</summary>
        public static float HandAngle(Vector3 localHand)
        {
            return Mathf.Atan2(localHand.z, Mathf.Max(localHand.y, MinHeight)) * Mathf.Rad2Deg;
        }

        /// <summary>Put the lever at a position (0 to 1) without a hand: a let-go settling, a gate holding it.</summary>
        public void Place(float normalized)
        {
            Normalized = Mathf.Clamp01(normalized);
        }

        /// <summary>Start a grab: remember where the hand is relative to the handle.</summary>
        public void BeginGrab(Vector3 localHand)
        {
            _grabOffset = HandAngle(localHand) - Angle;
        }

        /// <summary>Follow the hand while grabbed; the lever stops at both ends.</summary>
        public void Drag(Vector3 localHand)
        {
            float angle = HandAngle(localHand) - _grabOffset;
            Normalized = Mathf.Clamp01((angle + MaxAngle) / (2f * MaxAngle));
        }
    }
}
