namespace IronLiturgy.Core
{
    /// <summary>The three positions of a three-way toggle; along + is toward <see cref="Up"/>.</summary>
    public enum ThreeWay
    {
        Down = -1,
        Centre = 0,
        Up = 1,
    }

    /// <summary>
    /// The flick that throws a three-position toggle (control kit K2), grown from <see cref="FlickRule"/>.
    /// Each step gets whether the fingertip is in the zone and how far along it is (+ toward up). The
    /// travel toward each position the switch can still go to counts from the far end of the finger's
    /// travel the other way (anchors that slide back with it, so a pull-back first costs nothing). At
    /// <c>threshold</c> it moves one position, never two: once per pass, the finger has to leave the
    /// zone before the next. A spring-centre switch drops back to centre when the finger leaves.
    /// </summary>
    public sealed class ThreeWayFlick
    {
        readonly float _threshold;
        readonly bool _springCentre;
        readonly bool _springDownOnly;
        bool _inside;
        bool _armed;
        float _low;    // the lowest the finger has been this pass: up travel counts from here
        float _high;   // the highest: down travel counts from here

        /// <param name="springDownOnly">Down is momentary, up stays (a lamp test: TEST springs back, DIM holds).</param>
        public ThreeWayFlick(ThreeWay start, bool springCentre = false, float threshold = 0.015f, bool springDownOnly = false)
        {
            State = start;
            _springCentre = springCentre;
            _springDownOnly = springDownOnly;
            _threshold = threshold;
        }

        public ThreeWay State { get; private set; }

        /// <summary>0..1: the travel so far toward the next position, over the threshold. 0 while not armed.</summary>
        public float Follow01 { get; private set; }

        /// <summary>Which way <see cref="Follow01"/> leads: +1 up, -1 down, 0 none.</summary>
        public int FollowSign { get; private set; }

        /// <summary>Sets the position. A finger still in the zone has to leave before it can flick again.</summary>
        public void Set(ThreeWay s)
        {
            State = s;
            _armed = false;
            Follow01 = 0f;
            FollowSign = 0;
        }

        /// <summary>A spring-centre switch away from centre goes back to centre. True when it moved.</summary>
        public bool Release()
        {
            if (State == ThreeWay.Centre || !(_springCentre || (_springDownOnly && State == ThreeWay.Down))) return false;
            State = ThreeWay.Centre;
            return true;
        }

        public FlickResult Step(bool inside, float along) => Step(inside, along, along);

        /// <param name="enteredAt">On the frame the finger comes in: where along the flick it crossed
        /// into the zone, so a fast flick that crosses the face between frames keeps that travel.
        /// Ignored otherwise.</param>
        public FlickResult Step(bool inside, float along, float enteredAt)
        {
            if (!inside)
            {
                _inside = false;
                _armed = true;
                Follow01 = 0f;
                FollowSign = 0;
                return Release() ? FlickResult.Flipped : FlickResult.None;
            }

            bool entering = !_inside;
            if (entering)
            {
                _inside = true;
                _armed = true;
                _low = _high = enteredAt;
                Follow01 = 0f;
                FollowSign = 0;
            }

            if (!_armed)
            {
                return FlickResult.None;
            }

            if (along < _low) _low = along;
            if (along > _high) _high = along;
            float up = State != ThreeWay.Up ? along - _low : 0f;
            float down = State != ThreeWay.Down ? _high - along : 0f;
            int sign = up >= down ? 1 : -1;
            float toward = sign > 0 ? up : down;

            if (toward >= _threshold)
            {
                _armed = false;
                Follow01 = 0f;
                FollowSign = 0;
                State = (ThreeWay)((int)State + sign);
                return FlickResult.Flipped;
            }

            Follow01 = toward / _threshold;
            FollowSign = toward > 0f ? sign : 0;
            return entering ? FlickResult.Touched : FlickResult.None;
        }
    }
}
