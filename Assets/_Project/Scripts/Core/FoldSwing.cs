using System;

namespace IronLiturgy.Core
{
    /// <summary>What a <see cref="FoldSwing.Tick"/> call did; at most one per call.</summary>
    public enum FoldEvent
    {
        None,
        /// <summary>Began moving in (from rest, or turning back mid-swing).</summary>
        StartedIn,
        /// <summary>Began moving out (from rest, or turning back mid-swing).</summary>
        StartedOut,
        /// <summary>Arrived in.</summary>
        LockedIn,
        /// <summary>Arrived out.</summary>
        LockedOut,
    }

    /// <summary>
    /// The pilot chair's fold (plan 2026-12-06, Task 4): <see cref="Position"/> 0 out, 1 in, moving
    /// toward what is wanted at 1/seconds per second and turning back from wherever it is. A held
    /// stick only keeps a locked-in fold from leaving (it waits until both sticks are let go); a fold
    /// already moving ignores it. A long frame stops at the end and reports the lock once; when one
    /// call both starts and arrives, the arrival is reported.
    /// </summary>
    public sealed class FoldSwing
    {
        private readonly float _rate;   // position per second
        private int _dir;               // -1 out, 0 at rest, +1 in

        public FoldSwing(float seconds = 1.5f)
        {
            _rate = 1f / Math.Max(1e-3f, seconds);
        }

        /// <summary>0 out, 1 in.</summary>
        public float Position { get; private set; }

        /// <summary><see cref="Position"/> smoothstepped: slow at both ends.</summary>
        public float Eased => Position * Position * (3f - 2f * Position);

        public bool LockedIn => Position >= 1f;

        public bool LockedOut => Position <= 0f;

        /// <summary>
        /// Advances by <paramref name="dt"/>; <paramref name="held"/> is true while either stick is
        /// held. A dt of zero, below zero or NaN changes nothing.
        /// </summary>
        public FoldEvent Tick(bool wantIn, bool held, float dt)
        {
            if (!(dt > 0f))
            {
                return FoldEvent.None;
            }

            float target = wantIn ? 1f : 0f;
            if (Position == target || (LockedIn && held))
            {
                _dir = 0;
                return FoldEvent.None;
            }

            int dir = target > Position ? 1 : -1;
            FoldEvent started = dir == _dir ? FoldEvent.None : dir > 0 ? FoldEvent.StartedIn : FoldEvent.StartedOut;
            _dir = dir;
            Position += dir * _rate * dt;

            if (Position >= 1f)
            {
                Position = 1f;
                _dir = 0;
                return FoldEvent.LockedIn;
            }

            if (Position <= 0f)
            {
                Position = 0f;
                _dir = 0;
                return FoldEvent.LockedOut;
            }

            return started;
        }
    }
}
