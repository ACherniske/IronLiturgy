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

        /// <summary>Snap or smooth turning.</summary>
        public TurnMode Mode { get; set; } = TurnMode.Snap;

        /// <summary>Degrees turned by one snap.</summary>
        public float SnapDegrees { get; set; } = 45f;

        /// <summary>Smooth turning speed at full stick (degrees per second).</summary>
        public float SmoothDegreesPerSecond { get; set; } = 90f;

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

            if (Math.Abs(stickX) < SmoothDeadzone)
            {
                return 0f;
            }

            return stickX * SmoothDegreesPerSecond * dt;
        }
    }
}
