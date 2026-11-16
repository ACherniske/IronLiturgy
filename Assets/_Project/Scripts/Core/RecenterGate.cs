namespace IronLiturgy.Core
{
    /// <summary>
    /// Decides when the seat recenters by itself: once the headset has reported a tracked
    /// pose continuously for <c>settleSeconds</c>, and again each time tracking is regained
    /// after being lost (headset taken off and put back on, Link hiccup).
    /// </summary>
    public sealed class RecenterGate
    {
        readonly float _settleSeconds;
        float _trackedFor;
        bool _fired;

        public RecenterGate(float settleSeconds = 0.2f)
        {
            _settleSeconds = settleSeconds;
        }

        /// <summary>Advance one frame. Returns true only on the frame the seat should recenter.</summary>
        public bool Update(bool headTracked, float dt)
        {
            if (!headTracked)
            {
                _trackedFor = 0f;
                _fired = false;
                return false;
            }

            _trackedFor += dt;
            if (_fired || _trackedFor < _settleSeconds)
            {
                return false;
            }

            _fired = true;
            return true;
        }
    }
}
