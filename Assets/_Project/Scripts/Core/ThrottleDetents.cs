using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>The throttle lever's notches, from full back to full forward.</summary>
    public enum ThrottleStep
    {
        Reverse,
        Stop,
        Walk,
        FastWalk,
    }

    /// <summary>
    /// Turns the throttle lever's position (0 = full back, 1 = full forward) into a notch.
    /// Bands: Reverse [0, 0.20), Stop [0.20, 0.45), Walk [0.45, 0.75), FastWalk [0.75, 1].
    /// To leave the current notch the lever must pass a band edge by the hysteresis
    /// margin, so a lever resting on an edge doesn't flicker between notches (which would
    /// spam detent clicks and haptic pulses).
    /// </summary>
    public sealed class ThrottleDetents
    {
        // Lower edge of each band, indexed by (int)ThrottleStep.
        private static readonly float[] LowerEdge = { 0f, 0.20f, 0.45f, 0.75f };

        private readonly float _hysteresis;

        /// <param name="hysteresis">How far past a band edge the lever must go to change notch.</param>
        public ThrottleDetents(float hysteresis = 0.03f)
        {
            _hysteresis = hysteresis;
            Current = ThrottleStep.Stop;
        }

        /// <summary>The notch the throttle is currently in.</summary>
        public ThrottleStep Current { get; private set; }

        /// <summary>
        /// Feed the lever's normalized position. Returns true when the notch changes.
        /// The lever may cross several notches in one call (a fast shove).
        /// </summary>
        public bool Update(float normalized)
        {
            float v = Mathf.Clamp01(normalized);
            int current = (int)Current;
            int next = current;

            // Moving forward: the furthest band whose lower edge we've cleared by the margin.
            for (int b = LowerEdge.Length - 1; b > current; b--)
            {
                if (v >= LowerEdge[b] + _hysteresis)
                {
                    next = b;
                    break;
                }
            }

            // Moving back: the lowest band whose upper edge we've dropped under by the margin.
            if (next == current)
            {
                for (int b = 0; b < current; b++)
                {
                    float upperEdge = LowerEdge[b + 1];
                    if (v < upperEdge - _hysteresis)
                    {
                        next = b;
                        break;
                    }
                }
            }

            if (next == current)
            {
                return false;
            }

            Current = (ThrottleStep)next;
            return true;
        }

        /// <summary>Forward speed in m/s the mech settles at for a notch (negative = backward).</summary>
        public static float TargetSpeed(ThrottleStep step)
        {
            switch (step)
            {
                case ThrottleStep.Reverse: return -1.5f;
                case ThrottleStep.Walk: return 2.5f;
                case ThrottleStep.FastWalk: return 4.0f;
                default: return 0f;
            }
        }
    }
}
