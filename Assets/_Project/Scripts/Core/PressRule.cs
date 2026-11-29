namespace IronLiturgy.Core
{
    /// <summary>What one step of a <see cref="PressRule"/> did.</summary>
    public enum PressEvent
    {
        None,
        /// <summary>The finger pushed past the click depth: one click.</summary>
        Clicked,
        /// <summary>The finger came back above the re-arm depth after a click.</summary>
        Released,
    }

    /// <summary>
    /// A push button's press (control kit K4). Each step gets how far the fingertip is below the cap's
    /// rest top (metres; 0 or less when it isn't pressing). Past <c>click</c> it clicks once; it re-arms
    /// only when the finger comes back above <c>rearm</c> (hysteresis, so it can't chatter at the click
    /// point). A momentary button is down from the click to the release; a latching one flips at each
    /// click and, latched, rests its cap <c>latchedRest</c> down.
    /// </summary>
    public sealed class PressRule
    {
        readonly bool _latching;
        readonly float _travel;
        readonly float _click;
        readonly float _rearm;
        readonly float _latchedRest;
        bool _armed = true;

        public PressRule(bool latching, float travel = 0.004f, float click = 0.003f, float rearm = 0.0015f, float latchedRest = 0.0015f)
        {
            _latching = latching;
            _travel = travel;
            _click = click;
            _rearm = rearm;
            _latchedRest = latchedRest;
        }

        /// <summary>Momentary: held past the click. Latching: latched.</summary>
        public bool IsDown { get; private set; }

        /// <summary>Where the cap shows: the finger's depth clamped to the travel, or the latched rest.</summary>
        public float CapDepth { get; private set; }

        public PressEvent Step(float depth)
        {
            PressEvent e = PressEvent.None;
            if (_armed && depth >= _click)
            {
                _armed = false;
                IsDown = _latching ? !IsDown : true;
                e = PressEvent.Clicked;
            }
            else if (!_armed && depth < _rearm)
            {
                _armed = true;
                if (!_latching) IsDown = false;
                e = PressEvent.Released;
            }

            float finger = depth < 0f ? 0f : depth > _travel ? _travel : depth;
            float rest = _latching && IsDown ? _latchedRest : 0f;
            CapDepth = finger > rest ? finger : rest;
            return e;
        }
    }
}
