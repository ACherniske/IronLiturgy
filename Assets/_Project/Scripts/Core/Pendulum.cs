using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// A damped angular spring for a hanging prop (the cockpit chain): a kick sets it swinging and
    /// it settles. Stepped in sub-steps of at most 0.02 s (semi-implicit Euler), so a long frame
    /// cannot blow it up.
    /// </summary>
    public sealed class Pendulum
    {
        const float MaxStep = 0.02f;

        /// <summary>Spring per radian (40 swings about once a second).</summary>
        public float Stiffness = 40f;
        /// <summary>Velocity damping per second.</summary>
        public float Damping = 1.5f;

        float _velocity;

        /// <summary>Radians from hanging straight down.</summary>
        public float Angle { get; private set; }

        /// <summary>Stops it hanging straight down (a hand took hold of it).</summary>
        public void Stop()
        {
            Angle = 0f;
            _velocity = 0f;
        }

        /// <summary>Adds angular velocity (radians per second).</summary>
        public void Kick(float angularVelocity) => _velocity += angularVelocity;

        /// <summary>Advances the swing by <paramref name="dt"/> seconds and returns the angle.</summary>
        public float Update(float dt)
        {
            if (dt <= 0f)
            {
                return Angle;
            }

            int steps = (int)Math.Ceiling(dt / MaxStep);
            float h = dt / steps;
            float angle = Angle;
            for (int i = 0; i < steps; i++)
            {
                _velocity += h * (-Stiffness * angle - Damping * _velocity);
                angle += h * _velocity;
            }

            Angle = angle;
            return Angle;
        }
    }
}
