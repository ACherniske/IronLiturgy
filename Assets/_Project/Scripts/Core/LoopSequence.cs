namespace IronLiturgy.Core
{
    /// <summary>
    /// Picks the next target for the test range: index 0, 1, ..., count-1, 0, ... each time the
    /// interval passes. At most one per tick, and time past the interval is dropped, so a hitch
    /// never pops a burst of targets to catch up.
    /// </summary>
    public sealed class LoopSequence
    {
        private readonly int _count;
        private readonly float _interval;
        private float _elapsed;
        private int _next;

        public LoopSequence(int count, float interval = 3f)
        {
            _count = count;
            _interval = interval;
        }

        /// <summary>The next index once the interval has passed this tick, else -1.</summary>
        public int Tick(float dt)
        {
            if (_count <= 0 || !(dt > 0f))
            {
                return -1;
            }

            _elapsed += dt;
            if (_elapsed < _interval)
            {
                return -1;
            }

            _elapsed = 0f;
            int index = _next;
            _next = (_next + 1) % _count;
            return index;
        }
    }
}
