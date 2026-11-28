using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Timing for the HUD's boot text: nothing before <see cref="Start"/>, the first line at once,
    /// then one more line every <c>secondsPerLine</c>. A large step reveals every line it covers.
    /// </summary>
    public sealed class BootLines
    {
        readonly int _count;
        readonly float _secondsPerLine;
        float _elapsed;
        bool _started;

        public BootLines(int count, float secondsPerLine = 0.35f)
        {
            _count = Math.Max(0, count);
            _secondsPerLine = secondsPerLine > 0f ? secondsPerLine : 0.0001f;
        }

        /// <summary>Lines shown so far.</summary>
        public int Visible { get; private set; }
        public bool Done => _started && Visible >= _count;

        /// <summary>Starts the boot: the first line shows at once.</summary>
        public void Start()
        {
            _started = true;
            _elapsed = 0f;
            Visible = Math.Min(1, _count);
        }

        /// <summary>Advances by <paramref name="dt"/>; true if at least one more line was revealed.</summary>
        public bool Tick(float dt)
        {
            if (!_started || Done || !(dt > 0f))
            {
                return false;
            }

            _elapsed += dt;
            int shown = Math.Min(_count, 1 + (int)(_elapsed / _secondsPerLine));
            if (shown <= Visible)
            {
                return false;
            }

            Visible = shown;
            return true;
        }
    }
}
