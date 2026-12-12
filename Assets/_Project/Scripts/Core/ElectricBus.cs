using System;

namespace IronLiturgy.Core
{
    /// <summary>The cockpit's sixteen circuits, in the order BREAKERS prints their breakers (CockpitLayout).</summary>
    public enum Circuit { Batt, GenL, GenR, Apu, Avnx, Gyro, Hud, Radio, CabinLt, Beacon, Floods, Fan, Shutter, Coolant, Arm, Feed }

    /// <summary>
    /// The cockpit's electrics as rules (cockpit finish Tasks 8 and 9; the plan's electrics table).
    /// <list type="bullet">
    /// <item>The bus is live with the master key ON, BATT on and the battery's own breaker (BATT) in. A circuit has power
    /// while the bus is live and its breaker is in; a breaker stays where it was put through any power cycle.</item>
    /// <item>The battery circuits (<see cref="HasHot"/>: the dome) need only BATT and its breaker, not the key.</item>
    /// <item>Sources: a generator is online while its switch is ON, its breaker in and its leg's drive running; both
    /// online carry the bus (28 V). The APU, running with its breaker in, holds 26 V. Otherwise the battery alone: 24 V
    /// charged, sagging 0.05 V/s; it charges back while something else supplies, and keeps its charge while off.</item>
    /// <item>Under 22 V the bus is <see cref="Low"/>: the HUD and the CRTs (AVNX) drop out; the rest hold on.</item>
    /// <item>The generators skipped with both drives running and the APU carrying: <see cref="Flicker"/>.</item>
    /// </list>
    /// No allocations.
    /// </summary>
    public sealed class ElectricBus
    {
        public const int Count = 16;
        public const float BatteryVolts = 24f, ApuVolts = 26f, CarriedVolts = 28f, LowVolts = 22f;
        public const float SagPerSecond = 0.05f, ChargePerSecond = 0.2f, FlatVolts = 18f;

        readonly bool[] _in = new bool[Count];
        bool _key, _batt, _genL, _genR, _driveL, _driveR, _apu;
        float _charge = BatteryVolts;

        public ElectricBus()
        {
            for (int i = 0; i < Count; i++) _in[i] = true;
        }

        /// <summary>The key ON and BATT on, and the battery's breaker in.</summary>
        public bool Live => _key && Hot;

        /// <summary>BATT on and its breaker in, key or not.</summary>
        public bool Hot => _batt && _in[(int)Circuit.Batt];

        public void Set(bool keyOn, bool battOn)
        {
            _key = keyOn;
            _batt = battOn;
        }

        /// <summary>The sources' controls: GEN L/R switches, whether each leg's drive runs, the APU running.</summary>
        public void SetSources(bool genLOn, bool genROn, bool driveL, bool driveR, bool apuOn)
        {
            _genL = genLOn;
            _genR = genROn;
            _driveL = driveL;
            _driveR = driveR;
            _apu = apuOn;
        }

        public void SetBreaker(Circuit c, bool isIn) => _in[(int)c] = isIn;

        public bool BreakerIn(Circuit c) => _in[(int)c];

        /// <summary>Power on this circuit: the bus live, its breaker in, and (the HUD and AVNX) the bus not low.</summary>
        public bool Has(Circuit c) => Live && _in[(int)c] && !(Low && Sheds(c));

        /// <summary>A battery circuit's power: BATT and its breaker, and this circuit's breaker.</summary>
        public bool HasHot(Circuit c) => Hot && _in[(int)c];

        /// <summary>This leg's generator online: switch ON, breaker in, drive running (and the bus live).</summary>
        public bool GenOnline(int leg) => Live && (leg == 0 ? _genL && _in[(int)Circuit.GenL] && _driveL
                                                            : _genR && _in[(int)Circuit.GenR] && _driveR);

        /// <summary>GEN OFF L/R: the bus live, the leg's drive running, its generator not online.</summary>
        public bool GenOff(int leg) => Live && (leg == 0 ? _driveL : _driveR) && !GenOnline(leg);

        /// <summary>Both generators online.</summary>
        public bool Carried => GenOnline(0) && GenOnline(1);

        /// <summary>The APU supplying: running, its breaker in, the bus live.</summary>
        public bool ApuSupplying => Live && _apu && _in[(int)Circuit.Apu];

        /// <summary>The battery alone (BATT DISCH).</summary>
        public bool OnBattery => Live && !Carried && !ApuSupplying;

        public float Volts => !Live ? 0f : Carried ? CarriedVolts : ApuSupplying ? ApuVolts : _charge;

        public bool Low => Live && Volts < LowVolts;

        /// <summary>The generators skipped: both drives running, not carried, the APU carrying.</summary>
        public bool Flicker => ApuSupplying && !Carried && _driveL && _driveR;

        /// <summary>One step: the battery sags while it alone supplies, charges back while something else does.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f || !Live) return;
            _charge = OnBattery ? Math.Max(FlatVolts, _charge - SagPerSecond * dt)
                                : Math.Min(BatteryVolts, _charge + ChargePerSecond * dt);
        }

        /// <summary>A flickering lamp's level at this time: lit most of the time, short dips (never out).</summary>
        public static float FlickerLevel(float time)
        {
            int slot = (int)Math.Floor(time * 14f);
            uint h = (uint)slot * 2654435761u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            float r = (h & 0xFFFF) / 65535f;
            return r < 0.16f ? 0.35f + 2f * r : 1f;
        }

        /// <summary>The breaker's control Id on BREAKERS (BATT, GEN_L, ... CABIN_LT, ... FEED).</summary>
        public static string BreakerId(Circuit c) => Ids[(int)c];

        static bool Sheds(Circuit c) => c == Circuit.Hud || c == Circuit.Avnx;

        static readonly string[] Ids =
        {
            "BATT", "GEN_L", "GEN_R", "APU", "AVNX", "GYRO", "HUD", "RADIO", "CABIN_LT", "BEACON", "FLOODS", "FAN",
            "SHUTTER", "COOLANT", "ARM", "FEED",
        };
    }
}
