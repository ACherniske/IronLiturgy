using System;

namespace IronLiturgy.Core
{
    /// <summary>How the thumbstick turns the mech: fixed steps or continuous rotation.</summary>
    public enum TurnMode
    {
        /// <summary>One fixed step per flick of the stick (gentler on motion sickness).</summary>
        Snap,

        /// <summary>Continuous turning at a rate set by how far the stick is pushed.</summary>
        Smooth,
    }

    /// <summary>
    /// Turns the thumbstick's left/right value into a yaw change for the mech each frame.
    /// Pure rules with no Unity objects, so they are unit-tested in the Editor.
    /// </summary>
    public sealed class PivotTurn
    {
        private const float SmoothDeadzone = 0.15f;

        // Fire past 75% push; re-arm once the stick is back under 25%.
        private readonly ThresholdTrigger _snapTrigger = new ThresholdTrigger(0.75f, 0.25f);

        private TurnMode _mode = TurnMode.Smooth;

        /// <summary>Snap or smooth turning. Changing it drops any smooth turn still winding down.</summary>
        public TurnMode Mode
        {
            get => _mode;
            set
            {
                if (value != _mode)
                {
                    _smoothRate = 0f;
                }

                _mode = value;
            }
        }

        /// <summary>Degrees turned by one snap.</summary>
        public float SnapDegrees { get; set; } = 45f;

        /// <summary>Smooth turning speed at full stick (degrees per second). Kept slow: a heavy machine, and gentler on comfort.</summary>
        public float SmoothDegreesPerSecond { get; set; } = 35f;

        /// <summary>Seconds for a smooth turn to spin up from rest to full rate (and to wind down); 0 is instant.</summary>
        public float SmoothEaseSeconds { get; set; } = 0.25f;

        private float _smoothRate;   // current smooth turn rate, degrees per second

        /// <summary>
        /// Feed this frame's stick value (-1 left .. +1 right). Returns the yaw change in
        /// degrees for this frame; positive turns right.
        /// </summary>
        public float Update(float stickX, float dt)
        {
            if (Mode == TurnMode.Snap)
            {
                return _snapTrigger.Update(Math.Abs(stickX)) ? Math.Sign(stickX) * SnapDegrees : 0f;
            }

            float target = Math.Abs(stickX) < SmoothDeadzone ? 0f : stickX * SmoothDegreesPerSecond;
            float maxChange = SmoothEaseSeconds > 0f
                ? SmoothDegreesPerSecond / SmoothEaseSeconds * dt
                : float.PositiveInfinity;
            _smoothRate = SpeedRamp.Step(_smoothRate, target, maxChange);
            return _smoothRate * dt;
        }
    }
}
