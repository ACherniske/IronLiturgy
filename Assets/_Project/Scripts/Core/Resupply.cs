namespace IronLiturgy.Core
{
    /// <summary>
    /// Resupply pad timing: while the mech is stopped on a pad and the rack is missing boxes,
    /// one box is due every <c>secondsPerBox</c>. Moving, leaving the pad or a full rack starts
    /// the timer again. At most one box per tick, however large <c>dt</c> is.
    /// </summary>
    public sealed class Resupply
    {
        private readonly float _secondsPerBox;
        private float _elapsed;

        public Resupply(float secondsPerBox = 1.5f)
        {
            _secondsPerBox = secondsPerBox;
        }

        /// <summary>True when one box should be delivered now.</summary>
        public bool Tick(bool onPad, bool stopped, int missing, float dt)
        {
            if (!onPad || !stopped || missing <= 0)
            {
                _elapsed = 0f;
                return false;
            }

            if (dt > 0f)
            {
                _elapsed += dt;
            }

            if (_elapsed >= _secondsPerBox)
            {
                _elapsed = 0f;
                return true;
            }

            return false;
        }
    }
}
