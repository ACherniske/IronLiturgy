using System;

namespace IronLiturgy.Core
{
    /// <summary>The next step the feed needs, in the order <see cref="ChainFeed.Status"/> checks them.</summary>
    public enum FeedStatus
    {
        /// <summary>No box in the mount.</summary>
        NoBox,
        /// <summary>A box is mounted and the lid is open; the chain is not laid in the cradle yet.</summary>
        LayChain,
        /// <summary>The chain is laid; the breech lid is still open.</summary>
        CloseLid,
        /// <summary>Lid shut on a laid chain; the prime lever has not been pulled.</summary>
        Prime,
        /// <summary>Primed: the gun can fire.</summary>
        Ready,
        /// <summary>The mounted box is out of rounds, the lid shut: open the lid to dump it.</summary>
        Empty,
        /// <summary>A box is mounted but the lid is shut, so the chain cannot be laid yet.</summary>
        OpenLid,
        /// <summary>The mounted box is out of rounds and the lid is open: the tip lever dumps it.</summary>
        DumpBox,
    }

    /// <summary>
    /// The chain-fed reload steps: open the breech lid, mount a box, lay the chain in the cradle, close
    /// the lid, pull the prime lever. A step taken out of order is refused (returns false). Opening the lid
    /// always loses the prime. With the lid open the tip lever dumps the mounted box, full or empty (weapon arm
    /// plan Task 5: opening the lid no longer throws an empty box out by itself).
    /// </summary>
    public sealed class ChainFeed
    {
        public bool BoxMounted { get; private set; }
        public bool ChainLaid { get; private set; }
        /// <summary>The breech lid. Starts closed.</summary>
        public bool LidOpen { get; private set; }
        public bool Primed { get; private set; }
        /// <summary>Rounds left in the mounted box (0 with no box).</summary>
        public int Rounds { get; private set; }

        /// <summary>The next step needed; first match wins.</summary>
        public FeedStatus Status
        {
            get
            {
                if (!BoxMounted) return FeedStatus.NoBox;
                if (Rounds == 0) return LidOpen ? FeedStatus.DumpBox : FeedStatus.Empty;
                if (!ChainLaid) return LidOpen ? FeedStatus.LayChain : FeedStatus.OpenLid;
                if (LidOpen) return FeedStatus.CloseLid;
                if (!Primed) return FeedStatus.Prime;
                return FeedStatus.Ready;
            }
        }

        /// <summary>Mounts a box of <paramref name="rounds"/>. Refused if a box is already mounted or the box is empty.</summary>
        public bool MountBox(int rounds)
        {
            if (BoxMounted || rounds <= 0)
            {
                return false;
            }

            BoxMounted = true;
            ChainLaid = false;
            Primed = false;
            Rounds = rounds;
            return true;
        }

        /// <summary>Lays the chain in the cradle. Needs a box, the lid open and no chain laid yet.</summary>
        public bool LayChain()
        {
            if (!BoxMounted || !LidOpen || ChainLaid)
            {
                return false;
            }

            ChainLaid = true;
            return true;
        }

        /// <summary>Opens the breech lid and loses the prime. True if it was shut. The box stays mounted, empty or not.</summary>
        public bool OpenLid()
        {
            Primed = false;
            if (LidOpen)
            {
                return false;
            }

            LidOpen = true;
            return true;
        }

        /// <summary>The tip lever can dump the box: one is mounted and the lid is open, so the belt is free.</summary>
        public bool CanDump => LidOpen && BoxMounted;

        /// <summary>Dumps the mounted box, full or empty (its rounds are lost). Only when <see cref="CanDump"/>.</summary>
        public bool Dump()
        {
            if (!CanDump)
            {
                return false;
            }

            BoxMounted = false;
            ChainLaid = false;
            Primed = false;
            Rounds = 0;
            return true;
        }

        /// <summary>Closes the breech lid. True if it was open.</summary>
        public bool CloseLid()
        {
            if (!LidOpen)
            {
                return false;
            }

            LidOpen = false;
            return true;
        }

        /// <summary>Pulls the prime lever. Needs the chain laid, the lid shut and not already primed.</summary>
        public bool Prime()
        {
            if (!BoxMounted || !ChainLaid || LidOpen || Primed)
            {
                return false;
            }

            Primed = true;
            return true;
        }

        /// <summary>Takes one round for a shot. Only when <see cref="Status"/> is Ready.</summary>
        public bool TakeRound()
        {
            if (Status != FeedStatus.Ready)
            {
                return false;
            }

            Rounds--;
            return true;
        }

        /// <summary>Skips the steps: a box of <paramref name="rounds"/> mounted, chain laid, lid shut, primed (start powered, trial resets).</summary>
        public void LoadReady(int rounds)
        {
            Rounds = Math.Max(0, rounds);
            BoxMounted = Rounds > 0;
            ChainLaid = BoxMounted;
            LidOpen = false;
            Primed = BoxMounted;
        }

        /// <summary>No box, lid shut.</summary>
        public void Clear()
        {
            BoxMounted = false;
            ChainLaid = false;
            LidOpen = false;
            Primed = false;
            Rounds = 0;
        }
    }
}
