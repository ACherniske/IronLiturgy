using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The new cockpit's five-step start-up (cockpit move design 5, Phase 2): the master key ON, BATT on, the APU held
    /// at START past its white mark, each leg's drive cranked past its mark and its CUTOFF to IDLE, then the LEG LOCKS
    /// handle home. Out of order does nothing; undoing a step drops the mech back to it, and needles wind down, never jump.
    /// </summary>
    public class StartupChecklistTests
    {
        const float Dt = 1f / 72f;

        static void Run(StartupChecklist c, ref StartupInputs i, float seconds)
        {
            int frames = UnityEngine.Mathf.RoundToInt(seconds / Dt);
            for (int f = 0; f < frames; f++) c.Tick(Dt, i);
        }

        static StartupInputs Cold => new StartupInputs();

        // Key, battery, the APU run up and released, both drives started, the locks home.
        static StartupChecklist Started(out StartupInputs i)
        {
            var c = new StartupChecklist(false);
            i = Cold;
            i.KeyOn = true;
            i.BatteryOn = true;
            i.ApuStartHeld = true;
            Run(c, ref i, 8.1f);
            i.ApuStartHeld = false;
            Run(c, ref i, 0.1f);
            for (int leg = 0; leg < 2; leg++)
            {
                SetStarter(ref i, leg, true);
                Run(c, ref i, 5f);
                SetCutoff(ref i, leg, true);
                Run(c, ref i, 0.1f);
                SetStarter(ref i, leg, false);
            }
            i.LegLocksHome = true;
            Run(c, ref i, 0.1f);
            return c;
        }

        static void SetStarter(ref StartupInputs i, int leg, bool on) { if (leg == 0) i.StarterL = on; else i.StarterR = on; }
        static void SetCutoff(ref StartupInputs i, int leg, bool idle) { if (leg == 0) i.CutoffIdleL = idle; else i.CutoffIdleR = idle; }

        [Test]
        public void InOrder_FiveSteps_Powered()
        {
            var c = Started(out _);
            Assert.IsTrue(c.Powered);
            Assert.AreEqual(StartStep.Powered, c.Step);
            Assert.IsTrue(c.ApuRunning);
            Assert.IsTrue(c.DriveRunning(0) && c.DriveRunning(1));
            Assert.AreEqual(0, c.Coughs(0) + c.Coughs(1));
        }

        [Test]
        public void Steps_FollowTheInputs()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            Run(c, ref i, 0.1f);
            Assert.AreEqual(StartStep.Key, c.Step);
            i.KeyOn = true;
            Run(c, ref i, 0.1f);
            Assert.AreEqual(StartStep.Battery, c.Step);
            i.BatteryOn = true;
            Run(c, ref i, 0.1f);
            Assert.AreEqual(StartStep.Apu, c.Step);
            i.ApuStartHeld = true;
            Run(c, ref i, 8.1f);
            Assert.AreEqual(StartStep.Drives, c.Step);
        }

        [Test]
        public void Apu_ReleasedEarly_WindsDown()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.KeyOn = i.BatteryOn = i.ApuStartHeld = true;
            Run(c, ref i, 4f);
            Assert.AreEqual(0.5f, c.ApuRpm01, 0.01f);
            Assert.IsFalse(c.ApuRunning, "below the mark");
            i.ApuStartHeld = false;
            Run(c, ref i, 1f);
            Assert.AreEqual(0.25f, c.ApuRpm01, 0.01f, "winds down at 1/WindDownSeconds");
            Assert.IsFalse(c.ApuRunning);
        }

        [Test]
        public void Apu_PastTheMark_RunsAndRisesToFull()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.KeyOn = i.BatteryOn = i.ApuStartHeld = true;
            Run(c, ref i, StartupChecklist.ApuSeconds * StartupChecklist.Mark + 0.1f);
            i.ApuStartHeld = false;
            Run(c, ref i, 3f);
            Assert.IsTrue(c.ApuRunning);
            Assert.AreEqual(1f, c.ApuRpm01, 0.001f);
        }

        [Test]
        public void Cranking_OnlyWhileTheStarterTurnsAStoppedDrive()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.KeyOn = i.BatteryOn = true;
            i.StarterL = true;
            Run(c, ref i, 0.5f);
            Assert.IsFalse(c.Cranking(0), "no APU: no air to crank with");
            i.StarterL = false;
            i.ApuStartHeld = true;
            Run(c, ref i, 8.1f);
            i.ApuStartHeld = false;
            i.StarterL = true;
            Run(c, ref i, Dt);
            Assert.IsTrue(c.Cranking(0), "held with the APU running: cranking");
            Assert.IsFalse(c.Cranking(1), "only that leg");
            i.CutoffIdleL = true;
            Run(c, ref i, 4f);
            Assert.IsFalse(c.Cranking(0), "at IDLE the starter doesn't crank (it starts, or it floods)");
            i.CutoffIdleL = false;
            Run(c, ref i, Dt);
            Assert.IsTrue(c.Cranking(0), "back at CUTOFF: cranking again");
            i.StarterL = false;
            Run(c, ref i, Dt);
            Assert.IsFalse(c.Cranking(0), "let go");
            i.KeyOn = false;
            i.StarterL = true;
            Run(c, ref i, Dt);
            Assert.IsFalse(c.Cranking(0), "dead");
        }

        [Test]
        public void Cutoff_TooEarly_Coughs()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.KeyOn = i.BatteryOn = i.ApuStartHeld = true;
            Run(c, ref i, 8.1f);
            i.ApuStartHeld = false;
            i.StarterL = true;
            Run(c, ref i, 2f);
            float before = c.DriveRpm01(0);
            Assert.AreEqual(0.333f, before, 0.01f);
            i.CutoffIdleL = true;
            Run(c, ref i, Dt);
            Assert.AreEqual(1, c.Coughs(0), "coughs");
            Assert.IsFalse(c.DriveRunning(0));
            Assert.Less(c.DriveRpm01(0), before, "winding down");
            Assert.Greater(c.DriveRpm01(0), before - 0.01f, "never jumps");
            Run(c, ref i, 2f);
            Assert.AreEqual(0f, c.DriveRpm01(0), "wound down while the cutoff stays at IDLE, starter or not");
            Assert.AreEqual(0, c.Coughs(1));
        }

        [Test]
        public void Cough_ThenRetry_Starts()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.KeyOn = i.BatteryOn = i.ApuStartHeld = true;
            Run(c, ref i, 8.1f);
            i.ApuStartHeld = false;
            i.StarterL = true;
            Run(c, ref i, 1f);
            i.CutoffIdleL = true;
            Run(c, ref i, 0.5f);
            i.CutoffIdleL = false;
            Run(c, ref i, 5.5f);
            i.CutoffIdleL = true;
            Run(c, ref i, 0.1f);
            Assert.IsTrue(c.DriveRunning(0), "back to CUTOFF, cranked past the mark, then IDLE");
            Assert.AreEqual(1, c.Coughs(0));
        }

        [Test]
        public void Cutoff_AlreadyAtIdle_NeedsItsEdge()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.KeyOn = i.BatteryOn = i.ApuStartHeld = true;
            i.CutoffIdleL = true;
            Run(c, ref i, 8.1f);
            i.ApuStartHeld = false;
            i.StarterL = true;
            Run(c, ref i, 6f);
            Assert.IsFalse(c.DriveRunning(0), "a cutoff left at IDLE doesn't start the drive");
            Assert.AreEqual(0f, c.DriveRpm01(0), "and the starter won't crank it");
        }

        [Test]
        public void OutOfOrder_DoesNothing()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.BatteryOn = i.ApuStartHeld = i.StarterL = i.StarterR = true;
            Run(c, ref i, 10f);
            i.CutoffIdleL = i.CutoffIdleR = i.LegLocksHome = true;
            Run(c, ref i, 1f);
            Assert.AreEqual(0f, c.ApuRpm01);
            Assert.AreEqual(0f, c.DriveRpm01(0));
            Assert.AreEqual(0f, c.DriveRpm01(1));
            Assert.IsFalse(c.Powered);
            Assert.AreEqual(StartStep.Key, c.Step);
            Assert.AreEqual(0, c.Coughs(0) + c.Coughs(1), "nothing answers out of order");
        }

        [Test]
        public void KeyOff_MidApu_WindsDown_UndoesLater()
        {
            var c = Started(out var i);
            Run(c, ref i, 2f);                      // every needle at full
            Assert.AreEqual(1f, c.DriveRpm01(1), 0.001f);
            i.KeyOn = false;
            Run(c, ref i, Dt);
            Assert.IsFalse(c.Powered);
            Assert.AreEqual(StartStep.Key, c.Step);
            Assert.IsFalse(c.ApuRunning);
            Assert.IsFalse(c.DriveRunning(0) || c.DriveRunning(1));
            Assert.Greater(c.ApuRpm01, 0.99f, "the APU needle never jumps");
            Assert.Greater(c.DriveRpm01(0), 0.99f, "nor the drives'");
            Run(c, ref i, 1f);
            Assert.AreEqual(0.75f, c.ApuRpm01, 0.02f);
            Assert.AreEqual(0.75f, c.DriveRpm01(1), 0.02f);
            i.KeyOn = true;
            Run(c, ref i, 1f);
            Assert.IsFalse(c.Powered, "key back on: the later steps stay undone");
            Assert.IsFalse(c.ApuRunning);
        }

        [Test]
        public void BatteryOff_DropsEverything()
        {
            var c = Started(out var i);
            i.BatteryOn = false;
            Run(c, ref i, 0.1f);
            Assert.IsFalse(c.Powered);
            Assert.AreEqual(StartStep.Battery, c.Step);
            Assert.IsFalse(c.ApuRunning || c.DriveRunning(0) || c.DriveRunning(1));
        }

        [Test]
        public void LocksOut_DropsPower_KeepsDrives()
        {
            var c = Started(out var i);
            i.LegLocksHome = false;
            Run(c, ref i, 0.1f);
            Assert.IsFalse(c.Powered);
            Assert.AreEqual(StartStep.LegLocks, c.Step);
            Assert.IsTrue(c.ApuRunning && c.DriveRunning(0) && c.DriveRunning(1));
            i.LegLocksHome = true;
            Run(c, ref i, 0.1f);
            Assert.IsTrue(c.Powered, "home again: powered");
        }

        [Test]
        public void CutoffBack_StopsThatLeg()
        {
            var c = Started(out var i);
            i.CutoffIdleL = false;
            Run(c, ref i, 1f);
            Assert.IsFalse(c.DriveRunning(0));
            Assert.IsTrue(c.DriveRunning(1));
            Assert.AreEqual(0.75f, c.DriveRpm01(0), 0.02f, "winds down");
            Assert.IsFalse(c.Powered);
            Assert.AreEqual(StartStep.Drives, c.Step);
        }

        [Test]
        public void ColdStart_AllBack()
        {
            var c = Started(out _);
            c.ColdStart();
            Assert.IsFalse(c.Powered);
            Assert.AreEqual(StartStep.Key, c.Step);
            Assert.AreEqual(0f, c.ApuRpm01);
            Assert.AreEqual(0f, c.DriveRpm01(0) + c.DriveRpm01(1));
            Assert.IsFalse(c.ApuRunning || c.DriveRunning(0) || c.DriveRunning(1));
            var i = Cold;
            Run(c, ref i, 0.1f);
            Assert.AreEqual(StartStep.Key, c.Step);
        }

        [Test]
        public void StartPowered_IsPowered()
        {
            var c = new StartupChecklist(true);
            Assert.IsTrue(c.Powered);
            Assert.AreEqual(StartStep.Powered, c.Step);
            Assert.AreEqual(1f, c.ApuRpm01);
            Assert.AreEqual(1f, c.DriveRpm01(0));
            Assert.IsTrue(c.ApuRunning && c.DriveRunning(1));
            var i = new StartupInputs { KeyOn = true, BatteryOn = true, CutoffIdleL = true, CutoffIdleR = true, LegLocksHome = true };
            Run(c, ref i, 1f);
            Assert.IsTrue(c.Powered, "controls at their powered places keep it powered");
        }

        [Test]
        public void SetPowered_FromCold()
        {
            var c = new StartupChecklist(false);
            c.SetPowered();
            Assert.IsTrue(c.Powered);
            Assert.AreEqual(StartStep.Powered, c.Step);
            Assert.IsTrue(c.ApuRunning && c.DriveRunning(0) && c.DriveRunning(1));
        }
        // ---- Cockpit finish Task 9: the APU knob to OFF ----

        [Test]
        public void ApuOff_DrivesRunning_StaysPowered_ApuWindsDown()
        {
            var c = Started(out var i);
            i.ApuOff = true;
            Run(c, ref i, StartupChecklist.WindDownSeconds + 0.5f);
            Assert.IsFalse(c.ApuRunning, "the APU stopped");
            Assert.AreEqual(0f, c.ApuRpm01, 1e-4f, "wound down");
            Assert.IsTrue(c.DriveRunning(0) && c.DriveRunning(1), "the drives are the engines: still running");
            Assert.IsTrue(c.Powered, "the start-up isn't undone");
        }

        [Test]
        public void ApuOff_BeforeTheDrives_BackToTheApuStep()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.KeyOn = i.BatteryOn = i.ApuStartHeld = true;
            Run(c, ref i, StartupChecklist.ApuSeconds + 0.1f);
            i.ApuStartHeld = false;
            Run(c, ref i, 0.1f);
            Assert.AreEqual(StartStep.Drives, c.Step);
            i.ApuOff = true;
            Run(c, ref i, 0.1f);
            Assert.IsFalse(c.ApuRunning);
            Assert.AreEqual(StartStep.Apu, c.Step, "no drive yet: the APU's needed again");
            SetStarter(ref i, 0, true);
            Run(c, ref i, 2f);
            Assert.IsFalse(c.Cranking(0), "no APU, no crank");
        }

        [Test]
        public void OneDriveRunning_ApuOff_TheOtherCantStart()
        {
            var c = new StartupChecklist(false);
            var i = Cold;
            i.KeyOn = i.BatteryOn = i.ApuStartHeld = true;
            Run(c, ref i, StartupChecklist.ApuSeconds + 0.1f);
            i.ApuStartHeld = false;
            SetStarter(ref i, 0, true);
            Run(c, ref i, 5f);
            SetCutoff(ref i, 0, true);
            SetStarter(ref i, 0, false);
            Run(c, ref i, 0.1f);
            Assert.IsTrue(c.DriveRunning(0));
            i.ApuOff = true;
            Run(c, ref i, 0.1f);
            Assert.IsTrue(c.DriveRunning(0), "the left drive keeps running");
            Assert.AreEqual(StartStep.Apu, c.Step, "the right still needs the APU");
            i.ApuOff = false;
            i.ApuStartHeld = true;
            Run(c, ref i, StartupChecklist.ApuSeconds + 0.1f);
            Assert.AreEqual(StartStep.Drives, c.Step, "the APU back: on to the right drive, nothing jammed");
        }
    }
}
