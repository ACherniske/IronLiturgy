using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Dash heat meter, 0 (cold) to 1 (full). Each roller dash adds heat; a dash that
    /// would push heat past full is refused. Heat bleeds off only while not dashing.
    /// A coolant purge empties the meter at once, then can't be used again until its
    /// cooldown runs out. Pure rules with no Unity objects, so they are unit-tested in the Editor.
    /// </summary>
    public sealed class DashHeat
    {
        private readonly float _costPerDash;
        private readonly float _refillPerSecond;
        private readonly float _purgeCooldown;

        /// <param name="costPerDash">Heat added by one dash (fraction of the meter).</param>
        /// <param name="refillPerSecond">Heat removed per second while not dashing.</param>
        /// <param name="purgeCooldown">Seconds before a coolant purge can be used again.</param>
        public DashHeat(float costPerDash = 0.5f, float refillPerSecond = 0.15f, float purgeCooldown = 20f)
        {
            _costPerDash = costPerDash;
            _refillPerSecond = refillPerSecond;
            _purgeCooldown = purgeCooldown;
        }

        /// <summary>Current heat, 0..1.</summary>
        public float Heat { get; private set; }

        /// <summary>Seconds until a coolant purge is available again; 0 means ready.</summary>
        public float PurgeCooldownRemaining { get; private set; }

        /// <summary>Whole seconds of purge cooldown to display, rounded up, so 0 only shows once a purge will work.</summary>
        public int PurgeSecondsShown => (int)Math.Ceiling(PurgeCooldownRemaining);

        /// <summary>Ask to start a dash. Adds the dash's heat and returns true, or returns false if it won't fit.</summary>
        public bool TryStartDash()
        {
            if (Heat + _costPerDash > 1f)
            {
                return false;
            }

            Heat += _costPerDash;
            return true;
        }

        /// <summary>Advance time. Heat cools only while not dashing; the purge cooldown always counts down.</summary>
        /// <param name="dt">Seconds elapsed.</param>
        /// <param name="dashing">Whether a dash is in progress.</param>
        public void Tick(float dt, bool dashing)
        {
            if (!dashing)
            {
                Heat = Math.Max(0f, Heat - _refillPerSecond * dt);
            }

            PurgeCooldownRemaining = Math.Max(0f, PurgeCooldownRemaining - dt);
        }

        /// <summary>Vent coolant: empty the meter and start the cooldown. Returns false while the cooldown is running.</summary>
        public bool TryPurge()
        {
            if (PurgeCooldownRemaining > 0f)
            {
                return false;
            }

            Heat = 0f;
            PurgeCooldownRemaining = _purgeCooldown;
            return true;
        }
    }
}
