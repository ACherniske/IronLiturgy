namespace IronLiturgy.Core
{
    /// <summary>What one step of a <see cref="FlickRule"/> did.</summary>
    public enum FlickResult
    {
        None,
        /// <summary>A fingertip just came into the zone.</summary>
        Touched,
        /// <summary>The flick went far enough: the state changed.</summary>
        Flipped,
        /// <summary>The flick went far enough on a locked switch: nothing changed.</summary>
        Refused,
    }

    /// <summary>
    /// The flick that throws a cockpit switch. Each step gets whether the fingertip is in the switch's
    /// zone and how far along the flick direction it is (+ toward on). The finger's travel toward
    /// the state the switch can still go to counts from where it entered (an anchor that slides back
    /// with it, so pulling back first costs nothing). At <c>threshold</c> it flips (or is refused
    /// while locked), once per pass: the finger has to leave the zone before the next.
    /// </summary>
    public sealed class FlickRule
    {
        readonly float _threshold;
        bool _inside;
        bool _armed;
        float _anchor;

        public FlickRule(bool on, float threshold = 0.015f)
        {
            IsOn = on;
            _threshold = threshold;
        }

        public bool IsOn { get; private set; }

        /// <summary>0..1: the travel so far toward the next state, over the threshold. 0 while not armed.</summary>
        public float Follow01 { get; private set; }

        /// <summary>Sets the state. A finger still in the zone has to leave before it can flick again.</summary>
        public void Set(bool on)
        {
            IsOn = on;
            _armed = false;
            Follow01 = 0f;
        }

        public FlickResult Step(bool inside, float along, bool locked)
        {
            if (!inside)
            {
                _inside = false;
                _armed = true;
                Follow01 = 0f;
                return FlickResult.None;
            }

            if (!_inside)
            {
                _inside = true;
                _armed = true;
                _anchor = along;
                Follow01 = 0f;
                return FlickResult.Touched;
            }

            if (!_armed)
            {
                return FlickResult.None;
            }

            float toward = IsOn ? _anchor - along : along - _anchor;
            if (toward < 0f)
            {
                _anchor = along;
                toward = 0f;
            }

            if (toward >= _threshold)
            {
                _armed = false;
                Follow01 = 0f;
                if (locked)
                {
                    return FlickResult.Refused;
                }

                IsOn = !IsOn;
                return FlickResult.Flipped;
            }

            Follow01 = toward / _threshold;
            return FlickResult.None;
        }
    }
}
