using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// A rotary switch's detents (control kit K5/K6). Position i sits at i x <c>step</c> degrees,
    /// between end stops at the first and last. While held, the knob is where the hand's twist puts
    /// it (clamped to the stops) and steps a detent once it is past the halfway point plus
    /// <c>hysteresis</c>, so it can't chatter on the line. Let go, it reports the nearest detent and
    /// turns there at <c>springSpeed</c>. A spring rotary (<c>springFrom</c> &gt;= 0, e.g. START) let go
    /// at that position goes back one step (ON) on the next frame. A paused frame (dt 0) changes nothing.
    /// </summary>
    public sealed class RotaryDetents
    {
        readonly int _positions;
        readonly float _step;
        readonly float _hysteresis;
        readonly int _springFrom;
        readonly float _springSpeed;
        bool _held;

        public RotaryDetents(int positions, float stepDegrees = 30f, float hysteresisDegrees = 5f, int start = 0, int springFrom = -1, float springSpeed = 360f)
        {
            if (positions < 2) throw new ArgumentOutOfRangeException(nameof(positions));
            if (!(stepDegrees > 0f)) throw new ArgumentOutOfRangeException(nameof(stepDegrees));
            // Half a step or more and the next detent can't be reached before the end stop.
            if (hysteresisDegrees < 0f || hysteresisDegrees >= stepDegrees / 2f) throw new ArgumentOutOfRangeException(nameof(hysteresisDegrees));
            // A spring position needs one below it to spring back to.
            if (springFrom == 0 || springFrom < -1 || springFrom >= positions) throw new ArgumentOutOfRangeException(nameof(springFrom));
            if (!(springSpeed > 0f)) throw new ArgumentOutOfRangeException(nameof(springSpeed));
            _positions = positions;
            _step = stepDegrees;
            _hysteresis = hysteresisDegrees;
            _springFrom = springFrom;
            _springSpeed = springSpeed;
            Index = start < 0 ? 0 : start >= positions ? positions - 1 : start;
            Angle = Index * _step;
        }

        /// <summary>The detent the switch reports.</summary>
        public int Index { get; private set; }

        /// <summary>The knob's angle from the first position, degrees.</summary>
        public float Angle { get; private set; }

        /// <summary>Seconds held at the spring position this time (0 elsewhere).</summary>
        public float HeldSeconds { get; private set; }

        public bool IsHeld => _held;

        float Max => (_positions - 1) * _step;

        /// <summary>The hand puts the knob at <paramref name="angle"/>. True when the detent changed.</summary>
        public bool Drag(float angle)
        {
            _held = true;
            Angle = angle < 0f ? 0f : angle > Max ? Max : angle;
            int before = Index;
            while (Index < _positions - 1 && Angle > (Index + 0.5f) * _step + _hysteresis) Index++;
            while (Index > 0 && Angle < (Index - 0.5f) * _step - _hysteresis) Index--;
            if (Index != _springFrom) HeldSeconds = 0f;
            return Index != before;
        }

        /// <summary>The hand lets go: the nearest detent is the one it reports, except the spring
        /// position: a let-go is never START (nearest from 45 degrees, but only reached past 50), so
        /// let go near it, it reports the one below (review 1).</summary>
        public void Release()
        {
            _held = false;
            int nearest = (int)Math.Round(Angle / _step, MidpointRounding.AwayFromZero);
            nearest = nearest < 0 ? 0 : nearest >= _positions ? _positions - 1 : nearest;
            if (_springFrom > 0 && nearest == _springFrom) nearest = _springFrom - 1;
            Index = nearest;
            HeldSeconds = 0f;
        }

        /// <summary>One frame: counts the hold at the spring position, or springs back and settles.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (_held)
            {
                if (Index == _springFrom) HeldSeconds += dt;
                else HeldSeconds = 0f;
                return;
            }

            if (_springFrom > 0 && Index == _springFrom) Index = _springFrom - 1;
            float target = Index * _step;
            float move = _springSpeed * dt;
            if (Math.Abs(target - Angle) <= move) Angle = target;
            else Angle += target > Angle ? move : -move;
        }
    }
}
