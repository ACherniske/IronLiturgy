using System;
using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The cockpit's electrical hub (cockpit finish Task 8): the master key, BATT and BREAKERS' sixteen breakers into an
    /// <see cref="ElectricBus"/>, which the systems ask for their power (<see cref="Has"/>). It reads its controls each
    /// time it is asked, so no system sees last frame's bus, whatever order they update in; Update raises
    /// <see cref="CircuitChanged"/> for each circuit that went live or dead. Unbound inputs are left as the bus has
    /// them (tests set it by hand). Task 9: the generators and the APU as sources (DC VOLTS, GEN OFF L/R, BATT DISCH,
    /// BUS LOW, the lamps' flicker). No allocations after the first flicker.
    /// </summary>
    public class CockpitElectrics : MonoBehaviour
    {
        [SerializeField] KeySwitch masterKey;
        [SerializeField] GuardedToggle battery;
        [Tooltip("BREAKERS' breakers in Circuit order (BATT, GEN L, ... FEED).")]
        [SerializeField] CircuitBreaker[] breakers = new CircuitBreaker[ElectricBus.Count];

        [Header("Sources and instruments (Task 9)")]
        [Tooltip("The start-up: whether the APU and each leg's drive run.")]
        [SerializeField] CockpitStartup startup;
        [SerializeField] PokeSwitch genL;
        [SerializeField] PokeSwitch genR;
        [Tooltip("DC VOLTS: 0 to 30 V over the sweep, so the mark (0.8) is the battery's 24.")]
        [SerializeField] NeedleGauge dcVolts;
        [SerializeField] KitLamp genOffL;
        [SerializeField] KitLamp genOffR;
        [SerializeField] KitLamp battDisch;
        [SerializeField] KitLamp busLow;

        public const float GaugeVolts = 30f;

        public ElectricBus Bus { get; } = new ElectricBus();
        public event Action<Circuit, bool> CircuitChanged;

        readonly bool[] _had = new bool[ElectricBus.Count];
        bool _known, _lampsKnown, _offL, _offR, _disch, _low;
        KitLamp[] _lamps;
        float _supply = 1f;

        /// <summary>Every lamp's supply now: 1, or dipping while the generators are skipped (<see cref="ElectricBus.Flicker"/>).</summary>
        public float LampFlicker { get; private set; } = 1f;

        /// <summary>The sources and the instruments, from the builder.</summary>
        public void BindSources(CockpitStartup start, PokeSwitch left, PokeSwitch right, NeedleGauge volts,
                                KitLamp offL, KitLamp offR, KitLamp disch, KitLamp low)
        {
            startup = start;
            genL = left;
            genR = right;
            dcVolts = volts;
            genOffL = offL;
            genOffR = offR;
            battDisch = disch;
            busLow = low;
            _lampsKnown = false;
        }

        /// <summary>A battery circuit's power now (the dome): BATT and the breakers, key or not.</summary>
        public bool HasHot(Circuit c)
        {
            Poll();
            return Bus.HasHot(c);
        }

        /// <summary>The controls, from the builder (or none, from a test).</summary>
        public void Bind(KeySwitch key, GuardedToggle batt, CircuitBreaker[] all)
        {
            masterKey = key;
            battery = batt;
            breakers = all ?? new CircuitBreaker[ElectricBus.Count];
            _known = false;
        }

        /// <summary>Power on this circuit now: the bus live and its breaker in.</summary>
        public bool Has(Circuit c)
        {
            Poll();
            return Bus.Has(c);
        }

        /// <summary>This circuit's breaker in now (live or not).</summary>
        public bool BreakerIn(Circuit c)
        {
            Poll();
            return Bus.BreakerIn(c);
        }

        void Update() => Tick(Time.deltaTime, Time.time);

        /// <summary>Reads the controls and raises a change for each circuit that went live or dead.</summary>
        public void Tick() => Tick(0f, 0f);

        /// <summary>One frame: the controls read, the battery charged or sagged, the instruments and lamps set, the changes raised.</summary>
        public void Tick(float dt, float time)
        {
            Poll();
            Bus.Tick(dt);
            Show(time);
            for (int i = 0; i < ElectricBus.Count; i++)
            {
                bool has = Bus.Has((Circuit)i);
                if (_known && has != _had[i]) CircuitChanged?.Invoke((Circuit)i, has);
                _had[i] = has;
            }
            _known = true;
        }

        void Show(float time)
        {
            if (dcVolts != null) dcVolts.Target = Bus.Volts / GaugeVolts;
            bool offL = Bus.GenOff(0), offR = Bus.GenOff(1), disch = Bus.OnBattery, low = Bus.Low;
            if (!_lampsKnown || offL != _offL) Lamp(genOffL, _offL = offL);
            if (!_lampsKnown || offR != _offR) Lamp(genOffR, _offR = offR);
            if (!_lampsKnown || disch != _disch) Lamp(battDisch, _disch = disch);
            if (!_lampsKnown || low != _low) Lamp(busLow, _low = low);
            _lampsKnown = true;

            LampFlicker = Bus.Flicker ? ElectricBus.FlickerLevel(time) : 1f;
            if (LampFlicker == _supply) return;
            _lamps ??= GetComponentsInChildren<KitLamp>(true);   // once
            _supply = LampFlicker;
            foreach (KitLamp l in _lamps)
                if (l != null) l.Supply = _supply;
        }

        static void Lamp(KitLamp lamp, bool lit)
        {
            if (lamp != null) lamp.Mode = lit ? LampMode.On : LampMode.Off;
        }

        void Poll()
        {
            if (startup != null)
            {
                StartupChecklist c = startup.Checklist;
                Bus.SetSources(genL != null && genL.IsOn, genR != null && genR.IsOn, c.DriveRunning(0), c.DriveRunning(1), c.ApuRunning);
            }
            if (masterKey != null || battery != null)
                Bus.Set(masterKey != null && masterKey.State == KeyState.On, battery != null && battery.IsOn);
            if (breakers == null) return;
            for (int i = 0; i < breakers.Length && i < ElectricBus.Count; i++)
                if (breakers[i] != null) Bus.SetBreaker((Circuit)i, breakers[i].IsIn);
        }
    }
}
