namespace IronLiturgy.Core
{
    /// <summary>
    /// Blinks a HUD box to draw the eye (a dry trigger pull flashes the arm or ammo box): dark for
    /// a period, lit for a period, and so on for its time, then lit steadily. It goes dark first so
    /// the blink is seen at once.
    /// </summary>
    public sealed class HudFlash
    {
        private readonly float _seconds;
        private readonly float _period;
        private float _elapsed;

        /// <param name="seconds">How long it blinks.</param>
        /// <param name="period">How long each dark or lit phase lasts.</param>
        public HudFlash(float seconds = 0.5f, float period = 0.1f)
        {
            _seconds = seconds;
            _period = period > 0f ? period : 0.1f;
            _elapsed = float.PositiveInfinity;
        }

        /// <summary>Still blinking.</summary>
        public bool Active => _elapsed < _seconds;

        /// <summary>The box should be drawn now.</summary>
        public bool Visible => !Active || ((int)(_elapsed / _period) & 1) == 1;

        /// <summary>Starts (or restarts) the blink.</summary>
        public void Trigger()
        {
            _elapsed = 0f;
        }

        /// <summary>Advances the blink by <paramref name="dt"/> seconds.</summary>
        public void Tick(float dt)
        {
            if (Active && dt > 0f)
            {
                _elapsed += dt;
            }
        }
    }
}
