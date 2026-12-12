namespace IronLiturgy.Core
{
    /// <summary>
    /// Fires once when a value rises to a threshold, then stays quiet until the value
    /// drops back below a lower re-arm level. The gap between the two levels stops
    /// jitter (a thumbstick hovering near the threshold, a hand trembling on a pull
    /// handle) from firing the same action over and over.
    /// </summary>
    public sealed class ThresholdTrigger
    {
        private readonly float _fireAbove;
        private readonly float _rearmBelow;
        private bool _armed = true;

        /// <param name="fireAbove">Value at or above which the trigger fires.</param>
        /// <param name="rearmBelow">Value below which the trigger is ready to fire again.</param>
        public ThresholdTrigger(float fireAbove, float rearmBelow)
        {
            _fireAbove = fireAbove;
            _rearmBelow = rearmBelow;
        }

        /// <summary>Ready to fire (true), or not until the value next falls below the rearm level (false).</summary>
        public void SetArmed(bool armed)
        {
            _armed = armed;
        }

        /// <summary>Feed the current value. Returns true only on the call where it fires.</summary>
        public bool Update(float value)
        {
            if (_armed && value >= _fireAbove)
            {
                _armed = false;
                return true;
            }

            if (!_armed && value < _rearmBelow)
            {
                _armed = true;
            }

            return false;
        }
    }
}
