namespace IronLiturgy.Core
{
    /// <summary>
    /// Tidy-up rule for a loose box or cell: held, seated or at home it is never tidied; loose
    /// outside the cockpit it goes home at once; loose inside it goes home after
    /// <c>returnSeconds</c>. Each "go home" is reported once and starts the timer again.
    /// </summary>
    public sealed class TidyRule
    {
        private readonly float _returnSeconds;
        private float _elapsed;

        public TidyRule(float returnSeconds = 8f)
        {
            _returnSeconds = returnSeconds;
        }

        /// <summary>True when the item should go home now.</summary>
        public bool Tick(bool loose, bool insideCockpit, float dt)
        {
            if (!loose)
            {
                _elapsed = 0f;
                return false;
            }

            if (dt > 0f)
            {
                _elapsed += dt;
            }

            if (!insideCockpit || _elapsed >= _returnSeconds)
            {
                _elapsed = 0f;
                return true;
            }

            return false;
        }
    }
}
