using System;

namespace IronLiturgy.Core
{
    /// <summary>Where the start-up stands: the first step not yet done, or Powered.</summary>
    public enum StartStep { Key, Battery, Apu, Drives, LegLocks, Powered }

    /// <summary>The start-up controls as the cockpit reads them each frame. Leg 0 is left, 1 right.</summary>
    public struct StartupInputs
    {
        public bool KeyOn, BatteryOn, ApuStartHeld, StarterL, StarterR, CutoffIdleL, CutoffIdleR, LegLocksHome;
        /// <summary>The APU knob at OFF (cockpit finish Task 9): the APU stops; running drives keep running.</summary>
        public bool ApuOff;
    }

    /// <summary>
    /// The new cockpit's five-step start-up (cockpit move design 5, Phase 2), with no Unity in it:
    /// 1. the master key ON; 2. BATT on; 3. the APU held at START: its rpm climbs (full in <see cref="ApuSeconds"/>),
    /// and once past the white <see cref="Mark"/> it runs on by itself and rises to full; let go before the mark and
    /// it winds down; 4. per leg, the starter held cranks the drive (full in <see cref="DriveSeconds"/>); the leg's
    /// CUTOFF moved to IDLE past the mark starts it, before the mark the drive coughs; 5. the LEG LOCKS handle home:
    /// Powered.
    /// A step's inputs count only once the steps before it hold, so out of order nothing answers. A CUTOFF counts on
    /// its move to IDLE: one left at IDLE neither starts nor cranks its drive (it floods: move it back to retry).
    /// Undoing a step drops the mech back to it: the key OFF or BATT off stops the APU and both drives, a CUTOFF back
    /// stops its leg, the locks out drop power but keep the drives. Stopped, an rpm winds down at
    /// 1/<see cref="WindDownSeconds"/> a second, never jumps. No allocations per Tick.
    /// </summary>
    public sealed class StartupChecklist
    {
        public const float ApuSeconds = 8f;
        public const float DriveSeconds = 6f;
        public const float Mark = 0.8f;
        public const float WindDownSeconds = 4f;

        float _apuRpm;
        bool _apuRunning;
        float _rpmL, _rpmR;
        bool _runL, _runR;
        bool _cutoffWasL, _cutoffWasR;
        int _coughsL, _coughsR;
        bool _crankL, _crankR;

        public StartupChecklist(bool startPowered)
        {
            if (startPowered) SetPowered();
            else ColdStart();
        }

        public StartStep Step { get; private set; }
        public bool Powered => Step == StartStep.Powered;
        public float ApuRpm01 => _apuRpm;
        public bool ApuRunning => _apuRunning;
        public float DriveRpm01(int leg) => leg == 0 ? _rpmL : _rpmR;
        public bool DriveRunning(int leg) => leg == 0 ? _runL : _runR;
        /// <summary>The leg's starter is turning its stopped drive this tick (held, the APU running, the CUTOFF at
        /// CUTOFF): what its STARTER lamp shows.</summary>
        public bool Cranking(int leg) => leg == 0 ? _crankL : _crankR;
        public int Coughs(int leg) => leg == 0 ? _coughsL : _coughsR;

        /// <summary>Everything cold: needles at zero, nothing running, the coughs forgotten.</summary>
        public void ColdStart()
        {
            _apuRpm = _rpmL = _rpmR = 0f;
            _apuRunning = _runL = _runR = false;
            _cutoffWasL = _cutoffWasR = false;
            _coughsL = _coughsR = 0;
            _crankL = _crankR = false;
            Step = StartStep.Key;
        }

        /// <summary>Straight to powered (restarts, trial changes): everything running at full, the cutoffs counted
        /// as already at IDLE, so controls left at their powered places keep it powered.</summary>
        public void SetPowered()
        {
            _apuRpm = _rpmL = _rpmR = 1f;
            _apuRunning = _runL = _runR = true;
            _cutoffWasL = _cutoffWasR = true;
            Step = StartStep.Powered;
        }

        public void Tick(float dt, in StartupInputs i)
        {
            if (dt <= 0f) return;
            bool live = i.KeyOn && i.BatteryOn;

            // The APU.
            if (!live || i.ApuOff) _apuRunning = false;
            if (_apuRunning) _apuRpm = Up(_apuRpm, dt / ApuSeconds);
            else if (live && i.ApuStartHeld && !i.ApuOff)
            {
                _apuRpm = Up(_apuRpm, dt / ApuSeconds);
                if (_apuRpm >= Mark) _apuRunning = true;
            }
            else _apuRpm = Down(_apuRpm, dt);

            // The drives.
            // A drive needs the APU to start; once running it's an engine of its own (cockpit finish Task 9).
            _crankL = Leg(dt, live, live && _apuRunning, i.StarterL, i.CutoffIdleL, ref _rpmL, ref _runL, ref _cutoffWasL, ref _coughsL);
            _crankR = Leg(dt, live, live && _apuRunning, i.StarterR, i.CutoffIdleR, ref _rpmR, ref _runR, ref _cutoffWasR, ref _coughsR);

            Step = !i.KeyOn ? StartStep.Key
                : !i.BatteryOn ? StartStep.Battery
                : !(_runL && _runR) ? (_apuRunning ? StartStep.Drives : StartStep.Apu)
                : !i.LegLocksHome ? StartStep.LegLocks
                : StartStep.Powered;
        }

        // One leg's tick; true while its starter cranks it.
        static bool Leg(float dt, bool live, bool ready, bool starter, bool cutoffIdle, ref float rpm, ref bool running, ref bool cutoffWas, ref int coughs)
        {
            bool toIdle = cutoffIdle && !cutoffWas;
            cutoffWas = cutoffIdle;
            if (!live || !cutoffIdle) running = false;
            if (running)
            {
                rpm = Up(rpm, dt / DriveSeconds);
                return false;
            }
            if (ready && toIdle)
            {
                if (rpm >= Mark)
                {
                    running = true;
                    rpm = Up(rpm, dt / DriveSeconds);
                    return false;
                }
                coughs++;
            }
            if (ready && starter && !cutoffIdle)
            {
                rpm = Up(rpm, dt / DriveSeconds);
                return true;
            }

            rpm = Down(rpm, dt);
            return false;
        }

        static float Up(float rpm, float step) => Math.Min(1f, rpm + step);
        static float Down(float rpm, float dt) => Math.Max(0f, rpm - dt / WindDownSeconds);
    }
}
