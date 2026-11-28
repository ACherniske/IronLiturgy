using System;

namespace IronLiturgy.Core
{
    /// <summary>What a trigger pull did.</summary>
    public enum FireOutcome
    {
        /// <summary>A shell left the gun (one round spent, the cycle restarts).</summary>
        Fired,
        /// <summary>Master Arm is SAFE: a dry click, no round spent.</summary>
        Safe,
        /// <summary>No rounds left: a click.</summary>
        Empty,
        /// <summary>Still inside the cycle after the last shot: nothing happens.</summary>
        Cycling,
    }

    /// <summary>
    /// One shot per trigger pull with a fixed cycle between shots and a plain ammo counter
    /// (the belt-fed reload is Plan 3). A pull is checked in order: not armed, then no ammo,
    /// then inside the cycle; otherwise it fires.
    /// </summary>
    public sealed class FireControl
    {
        private readonly float _cycleSeconds;
        private float _cycleLeft;

        public FireControl(int ammo = 24, float cycleSeconds = 0.8f)
        {
            Ammo = Math.Max(0, ammo);
            _cycleSeconds = cycleSeconds;
        }

        /// <summary>Rounds left (never negative).</summary>
        public int Ammo { get; private set; }

        /// <summary>A trigger pull with Master Arm <paramref name="armed"/>.</summary>
        public FireOutcome TryFire(bool armed)
        {
            if (!armed)
            {
                return FireOutcome.Safe;
            }

            if (Ammo <= 0)
            {
                return FireOutcome.Empty;
            }

            if (_cycleLeft > 0f)
            {
                return FireOutcome.Cycling;
            }

            Ammo--;
            _cycleLeft = _cycleSeconds;
            return FireOutcome.Fired;
        }

        /// <summary>Advances the cycle by <paramref name="dt"/> seconds.</summary>
        public void Tick(float dt)
        {
            if (dt > 0f && _cycleLeft > 0f)
            {
                _cycleLeft = Math.Max(0f, _cycleLeft - dt);
            }
        }

        /// <summary>Sets the rounds left (never negative).</summary>
        public void Refill(int rounds)
        {
            Ammo = Math.Max(0, rounds);
        }
    }
}
