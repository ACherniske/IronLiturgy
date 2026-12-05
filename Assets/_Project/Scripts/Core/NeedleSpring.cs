using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// A gauge needle's spring (control kit K12): it follows its target as a damped spring (by default
    /// just past critically damped, so it swings in without passing the reading), between stops at
    /// <c>min</c> and <c>max</c>. Pushed into a stop it rests there with no speed stored up, so it leaves
    /// at once when the reading comes back. Stepped in sub-steps of at most 0.01 s (semi-implicit Euler),
    /// so a long frame can't blow it up; a paused frame (dt 0) changes nothing.
    /// </summary>
    public sealed class NeedleSpring
    {
        const float MaxStep = 0.01f;

        readonly float _stiffness;
        readonly float _damping;
        readonly float _min;
        readonly float _max;
        float _velocity;

        public NeedleSpring(float stiffness = 60f, float damping = 15.5f, float min = 0f, float max = 1f)
        {
            if (!(stiffness > 0f)) throw new ArgumentException("positive", nameof(stiffness));
            if (!(damping >= 0f)) throw new ArgumentException("not negative", nameof(damping));
            if (!(max > min)) throw new ArgumentException("max above min", nameof(max));
            _stiffness = stiffness;
            _damping = damping;
            _min = min;
            _max = max;
            Value = min;
        }

        /// <summary>Where the needle points, min to max.</summary>
        public float Value { get; private set; }

        /// <summary>Moves the needle toward <paramref name="target"/> for <paramref name="dt"/> seconds; returns where it points.</summary>
        public float Tick(float target, float dt)
        {
            if (!(dt > 0f) || float.IsNaN(target)) return Value;
            int steps = (int)Math.Ceiling(dt / MaxStep);
            float h = dt / steps;
            float x = Value;
            for (int i = 0; i < steps; i++)
            {
                _velocity += h * (_stiffness * (target - x) - _damping * _velocity);
                x += h * _velocity;
                if (x >= _max)
                {
                    x = _max;
                    if (_velocity > 0f) _velocity = 0f;
                }
                else if (x <= _min)
                {
                    x = _min;
                    if (_velocity < 0f) _velocity = 0f;
                }
            }

            Value = x;
            return Value;
        }
    }
}
