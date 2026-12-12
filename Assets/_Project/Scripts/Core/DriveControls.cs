namespace IronLiturgy.Core
{
    /// <summary>What happened to a dash press this frame.</summary>
    public enum DashOutcome
    {
        /// <summary>No press, throttle not held, or a dash is already running.</summary>
        None,

        /// <summary>A roller dash started.</summary>
        Started,

        /// <summary>The heat meter refused the dash (overheat).</summary>
        Refused,
    }

    /// <summary>This frame's result of the pilot's turn stick and dash button.</summary>
    public readonly struct DriveFrame
    {
        public DriveFrame(float yaw, bool snapped, DashOutcome dash, Foot step)
        {
            Yaw = yaw;
            Snapped = snapped;
            Dash = dash;
            Step = step;
        }

        /// <summary>Yaw change in degrees this frame; positive turns right.</summary>
        public float Yaw { get; }

        /// <summary>True on the frame a snap turn fires (for the spike-slam feedback).</summary>
        public bool Snapped { get; }

        /// <summary>Whether a dash started, was refused, or nothing happened.</summary>
        public DashOutcome Dash { get; }

        /// <summary>Foot planted this frame by a smooth turn in place, or None.</summary>
        public Foot Step { get; }
    }

    /// <summary>
    /// The pivot-turn stick and dash button work only while the pilot holds the throttle.
    /// Pure rules with no Unity objects, so they are unit-tested in the Editor.
    /// </summary>
    public sealed class DriveControls
    {
        private readonly PivotTurn _turn;
        private readonly MechMotion _motion;
        private readonly TurnSteps _steps = new TurnSteps();

        public DriveControls(PivotTurn turn, MechMotion motion)
        {
            _turn = turn;
            _motion = motion;
        }

        /// <summary>
        /// Feed this frame's input. While the throttle isn't held the stick reads as centred
        /// (so a snap re-arms) and the dash button is ignored; a dash already running carries on.
        /// </summary>
        /// <param name="throttleHeld">Whether a hand is on the throttle.</param>
        /// <param name="stickX">Turn stick, -1 left .. +1 right.</param>
        /// <param name="dashPressed">True only on the frame the dash button goes down.</param>
        /// <param name="step">Throttle notch (Reverse dashes backward).</param>
        /// <param name="dt">Seconds elapsed.</param>
        public DriveFrame Update(bool throttleHeld, float stickX, bool dashPressed, ThrottleStep step, float dt)
        {
            float yaw = _turn.Update(throttleHeld ? stickX : 0f, dt);
            bool snapped = _turn.Mode == TurnMode.Snap && yaw != 0f;

            // A snap is one spike slam; only a smooth turn walks its feet around.
            var foot = _steps.Update(_turn.Mode == TurnMode.Smooth ? yaw : 0f);

            var dash = DashOutcome.None;
            if (throttleHeld && dashPressed && !_motion.IsDashing)
            {
                dash = _motion.RequestDash(step) ? DashOutcome.Started : DashOutcome.Refused;
            }

            return new DriveFrame(yaw, snapped, dash, foot);
        }
    }
}
