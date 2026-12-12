namespace IronLiturgy.Core
{
    /// <summary>
    /// The mech's forward speed, driven by the throttle notch and roller dashes.
    /// Pure rules with no Unity objects, so they are unit-tested in the Editor; the
    /// MechMover component reads <see cref="Speed"/> each frame and moves the mech.
    /// </summary>
    public sealed class MechMotion
    {
        private readonly float _accel;
        private readonly float _dashSpeed;
        private readonly float _dashDuration;
        private readonly float _dashExitDecel;

        private float _dashTimeLeft;
        private float _dashDirection;
        private bool _exitingDash;

        /// <param name="heat">Dash heat meter that may refuse a dash.</param>
        /// <param name="accel">Normal acceleration toward the throttle's speed (m/s²).</param>
        /// <param name="dashSpeed">Roller-dash speed (m/s).</param>
        /// <param name="dashDuration">How long a dash lasts (s).</param>
        /// <param name="dashExitDecel">Braking after a dash until the throttle's speed is reached (m/s²).</param>
        public MechMotion(DashHeat heat, float accel = 3f, float dashSpeed = 10f,
                          float dashDuration = 1.5f, float dashExitDecel = 8f)
        {
            Heat = heat;
            _accel = accel;
            _dashSpeed = dashSpeed;
            _dashDuration = dashDuration;
            _dashExitDecel = dashExitDecel;
        }

        /// <summary>Signed speed along the mech's forward axis (m/s); negative is backward.</summary>
        public float Speed { get; private set; }

        /// <summary>True while a roller dash is in progress.</summary>
        public bool IsDashing => _dashTimeLeft > 0f;

        /// <summary>
        /// True while the mech rolls on its wheels: during a dash and while it brakes after one,
        /// until it reaches the target speed (the feet stay locked until then).
        /// </summary>
        public bool IsRolling => IsDashing || _exitingDash;

        /// <summary>The dash heat meter this motion uses.</summary>
        public DashHeat Heat { get; }

        /// <summary>
        /// Start a roller dash: backward if the throttle is in Reverse, forward otherwise.
        /// Returns false if a dash is already running or the heat meter refuses.
        /// </summary>
        public bool RequestDash(ThrottleStep step)
        {
            return RequestDash(step == ThrottleStep.Reverse ? -1f : 1f);
        }

        /// <summary>
        /// Start a roller dash backward for a negative <paramref name="direction"/>, forward otherwise.
        /// Returns false if a dash is already running or the heat meter refuses.
        /// </summary>
        public bool RequestDash(float direction)
        {
            if (IsDashing || !Heat.TryStartDash())
            {
                return false;
            }

            _dashDirection = direction < 0f ? -1f : 1f;
            _dashTimeLeft = _dashDuration;
            _exitingDash = false;
            return true;
        }

        /// <summary>
        /// Advance by <paramref name="dt"/> seconds. A dash runs to completion whatever the
        /// throttle does; time left over after it ends is spent braking toward the throttle's speed.
        /// </summary>
        public void Tick(ThrottleStep step, float dt)
        {
            Tick(ThrottleDetents.TargetSpeed(step), dt);
        }

        /// <summary>
        /// Advance by <paramref name="dt"/> seconds toward <paramref name="targetSpeed"/> (m/s,
        /// negative is backward) at the normal acceleration. A dash runs to completion; time
        /// left over after it ends is spent braking toward the target.
        /// </summary>
        public void Tick(float targetSpeed, float dt)
        {
            Heat.Tick(dt, IsDashing);

            float remaining = dt;
            if (IsDashing)
            {
                Speed = _dashDirection * _dashSpeed;
                _dashTimeLeft -= dt;
                if (_dashTimeLeft > 0f)
                {
                    return;
                }

                remaining = -_dashTimeLeft;   // time past the end of the dash
                _dashTimeLeft = 0f;
                _exitingDash = true;
            }

            float target = targetSpeed;
            float rate = _exitingDash ? _dashExitDecel : _accel;
            Speed = SpeedRamp.Step(Speed, target, rate * remaining);

            if (_exitingDash && Speed == target)
            {
                _exitingDash = false;
            }
        }
    }
}
