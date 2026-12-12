namespace IronLiturgy.Core
{
    /// <summary>The cockpit's sixteen circuits, in the order BREAKERS prints their breakers (CockpitLayout).</summary>
    public enum Circuit { Batt, GenL, GenR, Apu, Avnx, Gyro, Hud, Radio, CabinLt, Beacon, Floods, Fan, Shutter, Coolant, Arm, Feed }

    /// <summary>
    /// The cockpit's electrics as rules (cockpit finish Task 8; the plan's electrics table). The bus is live with the
    /// master key ON, BATT on and the battery's own breaker (BATT) in. A circuit has power while the bus is live and
    /// its breaker is in. A breaker stays where it was put through any power cycle. Sources and volts are Task 9's.
    /// No allocations.
    /// </summary>
    public sealed class ElectricBus
    {
        public const int Count = 16;

        readonly bool[] _in = new bool[Count];
        bool _key, _batt;

        public ElectricBus()
        {
            for (int i = 0; i < Count; i++) _in[i] = true;
        }

        /// <summary>The key ON and BATT on, and the battery's breaker in.</summary>
        public bool Live => _key && _batt && _in[(int)Circuit.Batt];

        public void Set(bool keyOn, bool battOn)
        {
            _key = keyOn;
            _batt = battOn;
        }

        public void SetBreaker(Circuit c, bool isIn) => _in[(int)c] = isIn;

        public bool BreakerIn(Circuit c) => _in[(int)c];

        /// <summary>Power on this circuit: the bus live and its breaker in.</summary>
        public bool Has(Circuit c) => Live && _in[(int)c];

        /// <summary>The breaker's control Id on BREAKERS (BATT, GEN_L, ... CABIN_LT, ... FEED).</summary>
        public static string BreakerId(Circuit c) => Ids[(int)c];

        static readonly string[] Ids =
        {
            "BATT", "GEN_L", "GEN_R", "APU", "AVNX", "GYRO", "HUD", "RADIO", "CABIN_LT", "BEACON", "FLOODS", "FAN",
            "SHUTTER", "COOLANT", "ARM", "FEED",
        };
    }
}
