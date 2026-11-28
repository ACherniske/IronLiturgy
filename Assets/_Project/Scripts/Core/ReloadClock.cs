namespace IronLiturgy.Core
{
    /// <summary>
    /// Times reloads: the Mech side calls <see cref="Started"/> when an empty box is kicked out and
    /// <see cref="Finished"/> on a successful prime. A prime with no start (the session's first chain)
    /// is not a reload.
    /// </summary>
    public sealed class ReloadClock
    {
        private float _elapsed;
        private float _total;

        public bool Running { get; private set; }
        public float LastSeconds { get; private set; }
        public int Count { get; private set; }
        /// <summary>Mean seconds over the reloads timed so far; 0 with none.</summary>
        public float AverageSeconds => Count > 0 ? _total / Count : 0f;

        /// <summary>Starts the clock. No effect while it is running.</summary>
        public void Started()
        {
            if (Running)
            {
                return;
            }

            Running = true;
            _elapsed = 0f;
        }

        /// <summary>Stops the clock and returns the seconds, or −1 if it was not running.</summary>
        public float Finished()
        {
            if (!Running)
            {
                return -1f;
            }

            Running = false;
            LastSeconds = _elapsed;
            _total += _elapsed;
            Count++;
            return _elapsed;
        }

        /// <summary>Stops the clock without counting a reload (a trial reset); the stats are kept.</summary>
        public void Cancel()
        {
            Running = false;
            _elapsed = 0f;
        }

        public void Tick(float dt)
        {
            if (Running && dt > 0f)
            {
                _elapsed += dt;
            }
        }

        public void Reset()
        {
            Running = false;
            _elapsed = 0f;
            _total = 0f;
            LastSeconds = 0f;
            Count = 0;
        }
    }
}
