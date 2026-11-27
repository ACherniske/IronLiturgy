using System;

namespace IronLiturgy.Core
{
    /// <summary>Where a pop-up target is in its cycle.</summary>
    public enum TargetState
    {
        /// <summary>Flat, waiting to be popped up.</summary>
        Down,
        /// <summary>Swinging up (can be hit).</summary>
        Rising,
        /// <summary>Upright (can be hit) until its time runs out.</summary>
        Up,
        /// <summary>Hit and shattered; stays so until the next pop-up.</summary>
        Broken,
        /// <summary>Time ran out unhit; swinging back down.</summary>
        Dropping,
    }

    /// <summary>
    /// A pop-up range target's cycle: <see cref="PopUp"/> raises it over the rise time, it stays
    /// up for the up time, then drops back down. A hit while rising or up breaks it once; a
    /// broken target never expires and waits for the next pop-up. <see cref="Tick"/> runs
    /// through every phase a long frame covers and reports the expiry exactly once.
    /// </summary>
    public sealed class PopUpCycle
    {
        private readonly float _riseSeconds;
        private readonly float _upSeconds;
        private readonly float _dropSeconds;
        private float _phaseTime;   // seconds spent in the current phase

        public PopUpCycle(float riseSeconds = 0.4f, float upSeconds = 6f, float dropSeconds = 0.4f)
        {
            _riseSeconds = Math.Max(0f, riseSeconds);
            _upSeconds = Math.Max(0f, upSeconds);
            _dropSeconds = Math.Max(0f, dropSeconds);
        }

        /// <summary>Where the target is in its cycle.</summary>
        public TargetState State { get; private set; }

        /// <summary>How far up the plate is: 0 flat, 1 upright.</summary>
        public float Raise01 { get; private set; }

        /// <summary>Seconds since the last pop-up, counted while rising and up.</summary>
        public float SecondsUp { get; private set; }

        /// <summary>A shell can score on it: rising or up.</summary>
        public bool CanBeHit => State == TargetState.Rising || State == TargetState.Up;

        /// <summary>Starts a pop-up from Down or Broken; false (no change) otherwise.</summary>
        public bool PopUp()
        {
            if (State != TargetState.Down && State != TargetState.Broken)
            {
                return false;
            }

            State = TargetState.Rising;
            Raise01 = 0f;
            SecondsUp = 0f;
            _phaseTime = 0f;
            return true;
        }

        /// <summary>Puts the target down at once from any state (Plan 4's trial manager, between trials).</summary>
        public void ResetDown()
        {
            State = TargetState.Down;
            Raise01 = 0f;
            SecondsUp = 0f;
            _phaseTime = 0f;
        }

        /// <summary>Breaks the target; true once, and only while it can be hit.</summary>
        public bool Hit()
        {
            if (!CanBeHit)
            {
                return false;
            }

            State = TargetState.Broken;
            return true;
        }

        /// <summary>Advances by <paramref name="dt"/> seconds; true on the tick it expires (leaves Up unhit).</summary>
        public bool Tick(float dt)
        {
            if (!(dt > 0f))
            {
                return false;
            }

            if (CanBeHit)
            {
                // Counts up to the moment it leaves Up; Step trims the overshoot.
                SecondsUp += dt;
            }

            return Step(dt);
        }

        /// <summary>Spends <paramref name="dt"/> through as many phases as it covers.</summary>
        private bool Step(float dt)
        {
            bool expired = false;
            while (true)
            {
                switch (State)
                {
                    case TargetState.Rising:
                        _phaseTime += dt;
                        if (_phaseTime < _riseSeconds)
                        {
                            Raise01 = _phaseTime / _riseSeconds;
                            return expired;
                        }

                        dt = _phaseTime - _riseSeconds;
                        _phaseTime = 0f;
                        Raise01 = 1f;
                        State = TargetState.Up;
                        break;

                    case TargetState.Up:
                        _phaseTime += dt;
                        if (_phaseTime < _upSeconds)
                        {
                            return expired;
                        }

                        dt = _phaseTime - _upSeconds;
                        SecondsUp -= dt;   // it left Up dt ago
                        _phaseTime = 0f;
                        State = TargetState.Dropping;
                        expired = true;
                        break;

                    case TargetState.Dropping:
                        _phaseTime += dt;
                        if (_phaseTime < _dropSeconds)
                        {
                            Raise01 = 1f - _phaseTime / _dropSeconds;
                            return expired;
                        }

                        _phaseTime = 0f;
                        Raise01 = 0f;
                        State = TargetState.Down;
                        return expired;

                    default:   // Down, Broken: nothing runs
                        return expired;
                }
            }
        }
    }
}
