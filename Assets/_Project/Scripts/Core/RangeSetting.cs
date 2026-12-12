using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>Where the gun range comes from.</summary>
    public enum RangeMode
    {
        /// <summary>Follows the rangefinder every frame.</summary>
        Auto,
        /// <summary>Set by the pilot: stepped through fixed ranges, or lased once.</summary>
        Manual,
    }

    /// <summary>
    /// The range in metres at which the two guns converge. Auto follows the rangefinder
    /// (keeping the last range when nothing returns); Manual steps through fixed ranges or
    /// takes one lased value. The guns then slew toward the new range at a steady rate in
    /// 1/range, because toe-in angle is about gun offset ÷ range, so they turn at an even,
    /// visible speed whatever the distance.
    /// </summary>
    public sealed class RangeSetting
    {
        /// <summary>Nearest and farthest ranges the guns can converge at.</summary>
        public const float Min = 15f, Max = 150f;

        /// <summary>The ranges Manual steps through, nearest first.</summary>
        public static readonly float[] ManualSteps = { 25f, 50f, 75f, 100f, 150f };

        /// <summary>
        /// A step within this many metres of a lased range counts as already reached, so a
        /// click from 49.8 m goes on to 75 rather than nudging to 50.
        /// </summary>
        public const float StepMargin = 0.5f;

        /// <summary>Where the range comes from. Starts Auto.</summary>
        public RangeMode Mode { get; private set; } = RangeMode.Auto;

        /// <summary>The range the pilot has set (what the HUD shows), in metres.</summary>
        public float Target { get; private set; } = 50f;

        /// <summary>The range the guns are converged at right now, in metres.</summary>
        public float Current { get; private set; } = 50f;

        /// <summary>True while <see cref="Target"/> is a lased value rather than a step.</summary>
        public bool Lased { get; private set; }

        /// <summary>How fast <see cref="Current"/> moves toward <see cref="Target"/>, in 1/metres per second.</summary>
        public float InverseSlewPerSecond { get; set; } = 0.05f;

        /// <summary>Raised after <see cref="ToggleMode"/> with the new mode (the settings' RANGE row follows it).</summary>
        public event System.Action<RangeMode> ModeChanged;

        /// <summary>
        /// Switches mode. Into Manual, snaps the range to the nearest step (a tie goes to
        /// the nearer range); back to Auto, forgets any lased value.
        /// </summary>
        public void ToggleMode()
        {
            if (Mode == RangeMode.Auto)
            {
                Mode = RangeMode.Manual;
                Target = NearestStep(Target);
            }
            else
            {
                Mode = RangeMode.Auto;
                Lased = false;
            }

            ModeChanged?.Invoke(Mode);
        }

        /// <summary>
        /// Manual only: moves to the next step above (+1) or below (-1) the current range,
        /// so it also works from a lased value. Returns false at the ends or in Auto.
        /// </summary>
        public bool Step(int direction)
        {
            if (Mode != RangeMode.Manual || direction == 0) return false;

            if (direction > 0)
            {
                for (int i = 0; i < ManualSteps.Length; i++)
                    if (ManualSteps[i] > Target + StepMargin) return SetStep(ManualSteps[i]);
            }
            else
            {
                for (int i = ManualSteps.Length - 1; i >= 0; i--)
                    if (ManualSteps[i] < Target - StepMargin) return SetStep(ManualSteps[i]);
            }
            return false;
        }

        /// <summary>Manual only, and only with a return (<paramref name="measured"/> &gt; 0): sets the range to it.</summary>
        public bool Lase(float measured)
        {
            if (Mode != RangeMode.Manual || !(measured > 0f)) return false;
            Target = Mathf.Clamp(measured, Min, Max);
            Lased = true;
            return true;
        }

        /// <summary>
        /// Per frame. In Auto a return (<paramref name="measured"/> &gt; 0) becomes the
        /// range; no return keeps the last. In every mode the guns slew toward the range.
        /// </summary>
        public void Tick(float measured, float dt)
        {
            if (Mode == RangeMode.Auto && measured > 0f)
                Target = Mathf.Clamp(measured, Min, Max);

            float inverse = Mathf.MoveTowards(1f / Current, 1f / Target, InverseSlewPerSecond * dt);
            Current = 1f / inverse;
        }

        private bool SetStep(float step)
        {
            Target = step;
            Lased = false;
            return true;
        }

        private static float NearestStep(float range)
        {
            float best = ManualSteps[0];
            for (int i = 1; i < ManualSteps.Length; i++)
                if (Mathf.Abs(ManualSteps[i] - range) < Mathf.Abs(best - range)) best = ManualSteps[i];
            return best;
        }
    }
}
