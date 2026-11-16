using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// The aim joystick's tilt on two axes, read from where the pilot's hand is around the
    /// stick pivot. Points are in the pivot's local space: +Y up the stick, +X right,
    /// +Z forward. The hand drags the stick relative to where it grabbed, so a grab never
    /// makes the stick jump (even one made while the stick is still springing back), and
    /// on release the stick springs back to centre at a steady rate.
    /// </summary>
    public sealed class StickTilt
    {
        // Treat a hand at or below the pivot as just above it, so each angle saturates at
        // +-90 by which side the hand is on instead of wrapping round to +-180.
        const float MinHeight = 1e-4f;

        readonly float _maxAngle;
        readonly float _springPerSecond;
        Vector2 _grabOffset;   // hand angles minus stick angles at the moment of grabbing

        /// <param name="maxAngle">Full deflection either way on each axis, in degrees.</param>
        /// <param name="springPerSecond">How fast the released stick returns to centre, in full deflections per second.</param>
        public StickTilt(float maxAngle = 25f, float springPerSecond = 5f)
        {
            _maxAngle = maxAngle;
            _springPerSecond = springPerSecond;
        }

        /// <summary>(side, forward) tilt, each -1..1: +x is right, +y is pushed forward.</summary>
        public Vector2 Value { get; private set; }

        /// <summary>(side, forward) angles of a hand point around the pivot, in degrees.</summary>
        public static Vector2 HandAngles(Vector3 localHand)
        {
            float y = Mathf.Max(localHand.y, MinHeight);
            return new Vector2(Mathf.Atan2(localHand.x, y), Mathf.Atan2(localHand.z, y)) * Mathf.Rad2Deg;
        }

        /// <summary>Start a grab: remember where the hand is relative to the stick.</summary>
        public void BeginGrab(Vector3 localHand)
        {
            _grabOffset = HandAngles(localHand) - Value * _maxAngle;
        }

        /// <summary>Follow the hand while grabbed; each axis stops at full deflection.</summary>
        public void Drag(Vector3 localHand)
        {
            Vector2 tilt = (HandAngles(localHand) - _grabOffset) / _maxAngle;
            Value = new Vector2(Mathf.Clamp(tilt.x, -1f, 1f), Mathf.Clamp(tilt.y, -1f, 1f));
        }

        /// <summary>Move the released stick toward centre, never past it.</summary>
        public void Spring(float dt)
        {
            Value = Vector2.MoveTowards(Value, Vector2.zero, _springPerSecond * dt);
        }
    }
}
