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
    /// them (tests set it by hand). No allocations after Awake.
    /// </summary>
    public class CockpitElectrics : MonoBehaviour
    {
        [SerializeField] KeySwitch masterKey;
        [SerializeField] GuardedToggle battery;
        [Tooltip("BREAKERS' breakers in Circuit order (BATT, GEN L, ... FEED).")]
        [SerializeField] CircuitBreaker[] breakers = new CircuitBreaker[ElectricBus.Count];

        public ElectricBus Bus { get; } = new ElectricBus();
        public event Action<Circuit, bool> CircuitChanged;

        readonly bool[] _had = new bool[ElectricBus.Count];
        bool _known;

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

        void Update() => Tick();

        /// <summary>Reads the controls and raises a change for each circuit that went live or dead.</summary>
        public void Tick()
        {
            Poll();
            for (int i = 0; i < ElectricBus.Count; i++)
            {
                bool has = Bus.Has((Circuit)i);
                if (_known && has != _had[i]) CircuitChanged?.Invoke((Circuit)i, has);
                _had[i] = has;
            }
            _known = true;
        }

        void Poll()
        {
            if (masterKey != null || battery != null)
                Bus.Set(masterKey != null && masterKey.State == KeyState.On, battery != null && battery.IsOn);
            if (breakers == null) return;
            for (int i = 0; i < breakers.Length && i < ElectricBus.Count; i++)
                if (breakers[i] != null) Bus.SetBreaker((Circuit)i, breakers[i].IsIn);
        }
    }
}
