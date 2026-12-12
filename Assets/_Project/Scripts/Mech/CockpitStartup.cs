using System;
using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The new cockpit's five-step start-up (cockpit move design 5, plan Task 6): each Tick reads the panel controls into
    /// <see cref="StartupChecklist"/> (the master key ON, BATT on, the APU held at START, the starters, the cutoffs at
    /// IDLE, LEG LOCKS home) and writes what it says: the APU RPM and DRIVE needles, the DRIVE OFF legends (lit while
    /// the bus is live, the key ON and BATT on, and that leg's drive isn't running) and <see cref="Powered"/>.
    /// It also runs the window shutter from SHUTTER (COMMS) and its breaker: <c>closeThrow</c>, the throw by the printed
    /// CLOSE, shuts it at any time; AUTO (the centre) follows power; OPEN winds it up only while powered (and leaves it
    /// where it is without); with the SHUTTER breaker pulled the drive is dead and the plates stay where they are.
    /// Outputs are written on a change; no allocations a frame.
    /// </summary>
    // Starts before the default order: with startPowered, the HUD's Start then reads it powered (no boot on a restart).
    [DefaultExecutionOrder(-100)]
    public class CockpitStartup : MonoBehaviour
    {
        /// <summary>LEG LOCKS counts as home below this much of its pull.</summary>
        public const float LocksHomeBelow = 0.05f;
        /// <summary>The APU knob's ON position (OFF, ON, START).</summary>
        public const int ApuOn = 1;

        [Tooltip("Start straight at powered (restarts, trials), else cold.")]
        [SerializeField] bool startPowered;

        [Header("The five steps")]
        [SerializeField] KeySwitch masterKey;
        [SerializeField] GuardedToggle battery;
        [SerializeField] RotaryKnob apu;
        [SerializeField] PushButton starterL;
        [SerializeField] PushButton starterR;
        [SerializeField] LeverLockToggle cutoffL;
        [SerializeField] LeverLockToggle cutoffR;
        [SerializeField] PullHandle legLocks;
        [Tooltip("ARMAMENT's MASTER ARM: a Cold Start shuts its guard, dropping it to SAFE (owner ruling, Task 8).")]
        [SerializeField] GuardedToggle masterArm;

        [Header("Instruments")]
        [SerializeField] NeedleGauge apuRpm;
        [SerializeField] NeedleGauge driveL;
        [SerializeField] NeedleGauge driveR;
        [SerializeField] KitLamp driveOffL;
        [SerializeField] KitLamp driveOffR;

        [Header("Shutter")]
        [SerializeField] Shutter shutter;
        [SerializeField] ThreeWaySwitch shutterSwitch;
        [Tooltip("The throw of SHUTTER beside its printed CLOSE (MV6 reads it off the panel).")]
        [SerializeField] ThreeWay closeThrow = ThreeWay.Down;
        [SerializeField] CircuitBreaker shutterBreaker;
        [Tooltip("The electrical hub (cockpit finish Task 8): this system's power is its circuit there; none, as before.")]
        [SerializeField] CockpitElectrics electrics;

        enum Drive { None, Shut, Open, Hold }

        StartupChecklist _checklist;
        bool _powered;
        bool _litL, _litR, _crankL, _crankR, _live;
        bool _legendsKnown;
        Drive _drive;

        public event Action PoweredOn;
        public event Action PoweredOff;

        public StartupChecklist Checklist => _checklist ??= new StartupChecklist(false);
        public bool Powered => _powered;
        /// <summary>The cockpit's electrics are live (the key ON and BATT on): what the fan and lamps run on.</summary>
        public bool BusLive => _live;
        /// <summary>SHTR's breaker in: the shutter may move (through the hub when there is one; held where it is when out).</summary>
        public bool ShutterFed => electrics != null ? electrics.BreakerIn(Circuit.Shutter) : shutterBreaker == null || shutterBreaker.IsIn;

        /// <summary>Start straight at powered (the mech's MechPower sets it from its own startPowered, before Start).</summary>
        public bool StartPowered
        {
            get => startPowered;
            set => startPowered = value;
        }

        void Start()
        {
            if (startPowered) PowerUp();
            else ColdStart();
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Every control and the key cold: the key on its hook, BATT off under its guard, the APU OFF, the
        /// starters out, both cutoffs at CUTOFF, LEG LOCKS latched out; the needles at zero, the shutter shut.</summary>
        public void ColdStart()
        {
            if (masterKey != null) masterKey.ColdStart();
            if (battery != null)
            {
                battery.Init();
                if (battery.Toggle != null) battery.Toggle.Set(false);
                if (battery.Cover != null) battery.Cover.Set(false);
            }

            TurnApu(0);
            if (starterL != null) starterL.Drive(0f);
            if (starterR != null) starterR.Drive(0f);
            if (cutoffL != null) cutoffL.Set(false);
            if (cutoffR != null) cutoffR.Set(false);
            if (legLocks != null)
            {
                legLocks.ResetPull();
                legLocks.Drive(1f);
                legLocks.Step(1e-4f);
                legLocks.EndDrive();
                legLocks.Step(1e-4f);   // let go past the latch: it latches out
            }

            if (masterArm != null)
            {
                masterArm.Init();
                if (masterArm.Cover != null) masterArm.Cover.Set(false);   // the guard down drops the switch: SAFE
            }

            Checklist.ColdStart();
            if (shutter != null) shutter.Close(true);
            _drive = Drive.Shut;
            Show(false);
        }

        /// <summary>Straight to powered (restarts, trials): the controls at their powered places (the key in and ON,
        /// BATT on, the APU ON, the cutoffs at IDLE, LEG LOCKS home), then <see cref="StartupChecklist.SetPowered"/>;
        /// the shutter where SHUTTER puts it, at once.</summary>
        public void PowerUp()
        {
            if (masterKey != null)
            {
                masterKey.SeatAndTurnOn();
            }

            if (battery != null)
            {
                battery.Init();
                if (battery.Cover != null) battery.Cover.Set(true);
                if (battery.Toggle != null) battery.Toggle.Set(true);
            }

            TurnApu(ApuOn);
            if (starterL != null) starterL.Drive(0f);
            if (starterR != null) starterR.Drive(0f);
            if (cutoffL != null) cutoffL.Set(true);
            if (cutoffR != null) cutoffR.Set(true);
            if (legLocks != null)
            {
                legLocks.EndDrive();
                legLocks.ResetPull();
            }

            Checklist.SetPowered();
            Show(true);
        }

        /// <summary>One frame: the controls into the checklist, its state out to the instruments and the shutter.</summary>
        public void Tick(float dt)
        {
            var inputs = new StartupInputs
            {
                KeyOn = masterKey != null && masterKey.State == KeyState.On,
                BatteryOn = battery != null && battery.IsOn,
                ApuStartHeld = apu != null && apu.SpringFrom >= 0 && apu.Index == apu.SpringFrom,
                StarterL = starterL != null && starterL.IsDown,
                StarterR = starterR != null && starterR.IsDown,
                CutoffIdleL = cutoffL != null && cutoffL.IsOn,
                CutoffIdleR = cutoffR != null && cutoffR.IsOn,
                LegLocksHome = legLocks == null || legLocks.Pull01 < LocksHomeBelow,
                ApuOff = apu != null && apu.Index == 0,   // cockpit finish Task 9: the APU can go off
            };
            Checklist.Tick(dt, inputs);
            Show(false, inputs.KeyOn && inputs.BatteryOn);
        }

        void TurnApu(int index)
        {
            if (apu == null) return;
            apu.Drive(index * apu.StepDegrees);
            apu.EndDrive();
        }

        // The checklist out: needles, legends, Powered and its events, the shutter (at once after a power-up).
        void Show(bool instant) => Show(instant, Checklist.Powered);

        void Show(bool instant, bool live)
        {
            _live = live;
            StartupChecklist c = Checklist;
            if (apuRpm != null) apuRpm.Target = c.ApuRpm01;
            if (driveL != null) driveL.Target = c.DriveRpm01(0);
            if (driveR != null) driveR.Target = c.DriveRpm01(1);

            bool litL = live && !c.DriveRunning(0);
            bool litR = live && !c.DriveRunning(1);
            if (!_legendsKnown || litL != _litL)
            {
                _litL = litL;
                if (driveOffL != null) driveOffL.Mode = litL ? LampMode.On : LampMode.Off;
            }

            if (!_legendsKnown || litR != _litR)
            {
                _litR = litR;
                if (driveOffR != null) driveOffR.Mode = litR ? LampMode.On : LampMode.Off;
            }

            // The STARTER buttons' lamps: lit while each cranks its drive.
            bool crankL = c.Cranking(0), crankR = c.Cranking(1);
            if (!_legendsKnown || crankL != _crankL)
            {
                _crankL = crankL;
                Lamp(starterL, crankL);
            }

            if (!_legendsKnown || crankR != _crankR)
            {
                _crankR = crankR;
                Lamp(starterR, crankR);
            }

            _legendsKnown = true;

            bool was = _powered;
            _powered = c.Powered;
            DriveShutter(instant);
            if (_powered && !was) PoweredOn?.Invoke();
            else if (!_powered && was) PoweredOff?.Invoke();
        }

        static void Lamp(Component button, bool lit)
        {
            var lamp = button != null ? button.GetComponent<KitLamp>() : null;
            if (lamp != null) lamp.Mode = lit ? LampMode.On : LampMode.Off;
        }

        void DriveShutter(bool instant)
        {
            Drive want = ShutterWants();
            if (want == _drive || shutter == null) return;
            _drive = want;
            switch (want)
            {
                case Drive.Open:
                    shutter.Open(instant);
                    break;
                case Drive.Shut:
                    shutter.Close(instant);
                    break;
                default:
                    shutter.Stop();
                    break;
            }
        }

        Drive ShutterWants()
        {
            if (!ShutterFed) return Drive.Hold;
            ThreeWay at = shutterSwitch != null ? shutterSwitch.State : ThreeWay.Centre;
            if (at == closeThrow) return Drive.Shut;
            if (_powered) return Drive.Open;
            return at == ThreeWay.Centre ? Drive.Shut : Drive.Hold;
        }
    }
}
