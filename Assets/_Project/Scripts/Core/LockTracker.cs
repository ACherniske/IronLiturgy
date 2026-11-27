namespace IronLiturgy.Core
{
    /// <summary>What happened to the lock this frame.</summary>
    public enum LockChange
    {
        None,
        /// <summary>A lock was taken (play the lock tone).</summary>
        Gained,
        /// <summary>The lock dropped (play the lost blip).</summary>
        Lost,
    }

    /// <summary>
    /// Stands between the gaze ray and <see cref="GazeLock"/>: picks the target the lock is
    /// handed each frame and reports when the lock is gained or lost. If the candidate
    /// changes to a different target while locked, nothing is handed over for that frame,
    /// so the lock drops (lost) before it can take the new one (gained) and never hops
    /// silently. Pure rules with no Unity objects (targets compare by reference).
    /// Call <see cref="Offer"/> then <see cref="Settle"/> once each per frame.
    /// </summary>
    public sealed class LockTracker<T> where T : class
    {
        private T _offered;

        /// <summary>The target the lock is on, or null.</summary>
        public T Locked { get; private set; }

        /// <summary>
        /// The target to hand <see cref="GazeLock.Update"/> this frame (null for none), from
        /// this frame's candidate: the locked target while it can still be locked, else the
        /// lockable target under the gaze.
        /// </summary>
        public T Offer(T candidate)
        {
            _offered = Locked != null && candidate != null && !ReferenceEquals(candidate, Locked) ? null : candidate;
            return _offered;
        }

        /// <summary>After <see cref="GazeLock.Update"/>: whether it is now locked. Returns what changed.</summary>
        public LockChange Settle(bool locked)
        {
            if (locked && _offered != null)
            {
                if (Locked != null) return LockChange.None;
                Locked = _offered;
                return LockChange.Gained;
            }

            if (Locked == null) return LockChange.None;
            Locked = null;
            return LockChange.Lost;
        }
    }
}
