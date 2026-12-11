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
        /// <summary>Chain-fed only: the chain is not ready (no box, not laid, lid open or not primed). A dry click.</summary>
        NoChain,
    }

    /// <summary>
    /// One shot per trigger pull with a fixed cycle between shots. Either a plain ammo counter (Plan 2)
    /// or the chain feed (Plan 3). A pull is checked in order: not armed, then no ammo, then (chain only)
    /// the chain not ready, then inside the cycle; otherwise it fires.
    /// </summary>
    public sealed class FireControl
    {
        private readonly float _cycleSeconds;
        private readonly ChainFeed _feed;
        private float _cycleLeft;
        private int _ammo;

        public FireControl(int ammo = 24, float cycleSeconds = 0.8f)
        {
            _ammo = Math.Max(0, ammo);
            _cycleSeconds = cycleSeconds;
        }

        /// <summary>Fires off <paramref name="feed"/>: ammo is the feed's rounds and a shot needs the feed Ready.</summary>
        public FireControl(ChainFeed feed, float cycleSeconds = 0.8f)
        {
            _feed = feed ?? throw new ArgumentNullException(nameof(feed));
            _cycleSeconds = cycleSeconds;
        }

        /// <summary>Rounds left (never negative).</summary>
        public int Ammo => _feed != null ? _feed.Rounds : _ammo;

        /// <summary>A trigger pull with Master Arm <paramref name="armed"/>.</summary>
        public FireOutcome TryFire(bool armed)
        {
            if (!armed)
            {
                return FireOutcome.Safe;
            }

            if (_feed != null)
            {
                FeedStatus status = _feed.Status;
                if (status == FeedStatus.Empty || status == FeedStatus.DumpBox)
                {
                    return FireOutcome.Empty;
                }

                if (status != FeedStatus.Ready)
                {
                    return FireOutcome.NoChain;
                }
            }
            else if (_ammo <= 0)
            {
                return FireOutcome.Empty;
            }

            if (_cycleLeft > 0f)
            {
                return FireOutcome.Cycling;
            }

            if (_feed != null)
            {
                _feed.TakeRound();
            }
            else
            {
                _ammo--;
            }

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

        /// <summary>Sets the rounds left (never negative). With a feed: a box loaded ready (<see cref="ChainFeed.LoadReady"/>).</summary>
        public void Refill(int rounds)
        {
            if (_feed != null)
            {
                _feed.LoadReady(rounds);
            }
            else
            {
                _ammo = Math.Max(0, rounds);
            }
        }
    }
}
