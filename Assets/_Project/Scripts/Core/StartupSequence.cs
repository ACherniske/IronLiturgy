namespace IronLiturgy.Core
{
    /// <summary>What a poke on a start-up switch did.</summary>
    public enum SwitchResult
    {
        /// <summary>No power cell: the switch springs back, nothing lights.</summary>
        Dead,
        /// <summary>The next switch in order: it stays on.</summary>
        Accepted,
        /// <summary>Already on: nothing changes.</summary>
        AlreadyOn,
        /// <summary>Out of order: refused (red blink, buzz), progress kept.</summary>
        Wrong,
    }

    /// <summary>
    /// The cold start: seat the power cell, then flip switches 0, 1, 2 in order. Power comes on at
    /// the third switch. A wrong switch is refused and keeps the progress made; with no cell the
    /// switches are dead. <see cref="ColdStart"/> puts it all back.
    /// </summary>
    public sealed class StartupSequence
    {
        /// <summary>Switches in the bank.</summary>
        public const int SwitchCount = 3;

        public StartupSequence(bool startPowered = false)
        {
            if (startPowered)
            {
                CellSeated = true;
                SwitchesOn = SwitchCount;
            }
        }

        public bool CellSeated { get; private set; }
        /// <summary>Switches accepted so far, in order (0 to 3).</summary>
        public int SwitchesOn { get; private set; }
        public bool Powered => SwitchesOn == SwitchCount;

        /// <summary>Seats the cell. True the first time, false if it is already seated.</summary>
        public bool SeatCell()
        {
            if (CellSeated)
            {
                return false;
            }

            CellSeated = true;
            return true;
        }

        /// <summary>A poke on switch <paramref name="index"/> (0, 1, 2).</summary>
        public SwitchResult Flip(int index)
        {
            if (!CellSeated)
            {
                return SwitchResult.Dead;
            }

            if (index == SwitchesOn && index < SwitchCount)
            {
                SwitchesOn++;
                return SwitchResult.Accepted;
            }

            return index < SwitchesOn && index >= 0 ? SwitchResult.AlreadyOn : SwitchResult.Wrong;
        }

        /// <summary>No cell, every switch off.</summary>
        public void ColdStart()
        {
            CellSeated = false;
            SwitchesOn = 0;
        }
    }
}
