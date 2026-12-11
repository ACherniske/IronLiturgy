using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The canopy HUD's text boxes (range, arm state, ammo, gear) and where an aim direction
    /// lands on the flat canopy glass (the pitch marker's scale).
    /// </summary>
    public class HudTextTests
    {
        [Test]
        public void Range_Formats()
        {
            Assert.AreEqual("RNG 074 AUTO", HudText.Range(74.4f, RangeMode.Auto, false));
            Assert.AreEqual("RNG 050 MAN", HudText.Range(50f, RangeMode.Manual, false));
            Assert.AreEqual("RNG 074 LASE", HudText.Range(73.6f, RangeMode.Manual, true));
        }

        [Test]
        public void ArmAndAmmo_Format()
        {
            Assert.AreEqual("SAFE", HudText.Arm(false));
            Assert.AreEqual("ARMED", HudText.Arm(true));
            Assert.AreEqual("AMMO 07", HudText.Ammo(7));
            Assert.AreEqual("AMMO 24", HudText.Ammo(24));
        }

        [Test]
        public void Ammo_LabelsAreBuiltOnce_AndClampToTwoDigits()
        {
            // The ammo box changes on every shot; a cached label costs no garbage (Task 11, 0 B while firing).
            Assert.AreSame(HudText.Ammo(23), HudText.Ammo(23));
            Assert.AreEqual("AMMO 00", HudText.Ammo(0));
            Assert.AreEqual("AMMO 00", HudText.Ammo(-3));
            Assert.AreEqual("AMMO 99", HudText.Ammo(150));
        }

        [Test]
        public void Gear_Formats()
        {
            Assert.AreEqual("GEAR N", HudText.Gear(ThrottleStep.Stop));
            Assert.AreEqual("GEAR N", HudText.Gear(ThrottleStep.Reverse));
            Assert.AreEqual("GEAR WALK", HudText.Gear(ThrottleStep.Walk));
            Assert.AreEqual("GEAR FAST", HudText.Gear(ThrottleStep.FastWalk));
        }

        [Test]
        public void Notch_Formats()
        {
            Assert.AreEqual("REVERSE", HudText.Notch(ThrottleStep.Reverse));
            Assert.AreEqual("STOP", HudText.Notch(ThrottleStep.Stop));
            Assert.AreEqual("WALK", HudText.Notch(ThrottleStep.Walk));
            Assert.AreEqual("FAST", HudText.Notch(ThrottleStep.FastWalk));
        }

        [Test]
        public void GearBox_Modern_ShowsTheGear()
        {
            foreach (ThrottleStep step in System.Enum.GetValues(typeof(ThrottleStep)))
            {
                Assert.AreEqual(HudText.Gear(step), HudText.GearBox(step, false), step.ToString());
            }
        }

        [Test]
        public void GearBox_Classic_ShowsTheNotch()
        {
            // Review R7: Classic has a real Reverse notch, so the box must not read GEAR N there.
            // Owner ruling 2026-11-27: no "CLASSIC" suffix (it overflowed the box).
            Assert.AreEqual("THR REVERSE", HudText.GearBox(ThrottleStep.Reverse, true));
            Assert.AreEqual("THR STOP", HudText.GearBox(ThrottleStep.Stop, true));
            Assert.AreEqual("THR WALK", HudText.GearBox(ThrottleStep.Walk, true));
            Assert.AreEqual("THR FAST", HudText.GearBox(ThrottleStep.FastWalk, true));
            foreach (ThrottleStep step in System.Enum.GetValues(typeof(ThrottleStep)))
            {
                Assert.AreEqual("THR " + HudText.Notch(step), HudText.GearBox(step, true), "reads as the readout's THR line");
            }
        }

        [Test]
        public void GearBox_FitsTheBox()
        {
            // The box is 0.180 m wide at size 0.25 (NoWrap): "THR REVERSE" measured 0.177 m, the longest
            // label that fits ("THR REVERSE  CLASSIC" was 0.298 m). A length check stands in for the width.
            foreach (ThrottleStep step in System.Enum.GetValues(typeof(ThrottleStep)))
            {
                foreach (bool classic in new[] { false, true })
                {
                    string label = HudText.GearBox(step, classic);
                    Assert.LessOrEqual(label.Length, "THR REVERSE".Length, label);
                }
            }
        }

        [Test]
        public void GearBox_IsAFixedString_NotBuiltPerCall()
        {
            foreach (ThrottleStep step in System.Enum.GetValues(typeof(ThrottleStep)))
            {
                Assert.AreSame(HudText.GearBox(step, true), HudText.GearBox(step, true), step + " classic");
                Assert.AreSame(HudText.GearBox(step, false), HudText.GearBox(step, false), step + " modern");
            }
        }

        [Test]
        public void Envelope_MapsAnglesOntoGlass()
        {
            Assert.AreEqual(Vector2.zero, EnvelopeMap.ToGlass(Vector2.zero, 0.87f));
            var p = EnvelopeMap.ToGlass(new Vector2(20f, 0f), 0.87f);
            Assert.AreEqual(0.3167f, p.x, 1e-3);
            Assert.AreEqual(0f, p.y, 1e-4);
            var q = EnvelopeMap.ToGlass(new Vector2(0f, -10f), 0.87f);
            Assert.AreEqual(-0.1534f, q.y, 1e-3);
        }

        [Test]
        public void Envelope_PitchSpreadsWithYaw()
        {
            // Off to the side the glass is farther along the ray, so the same pitch sits higher.
            var p = EnvelopeMap.ToGlass(new Vector2(20f, 10f), 0.87f);
            Assert.AreEqual(0.3167f, p.x, 1e-3);
            Assert.AreEqual(0.1633f, p.y, 1e-3);
        }

        [Test]
        public void Feed_ShowsTheNextStep()
        {
            Assert.AreEqual("NO CHAIN", HudText.Feed(FeedStatus.NoBox, 0));
            Assert.AreEqual("OPEN LID", HudText.Feed(FeedStatus.OpenLid, 12));
            Assert.AreEqual("LAY CHAIN", HudText.Feed(FeedStatus.LayChain, 12));
            Assert.AreEqual("CLOSE LID", HudText.Feed(FeedStatus.CloseLid, 12));
            Assert.AreEqual("PRIME", HudText.Feed(FeedStatus.Prime, 12));
            Assert.AreEqual("AMMO 07", HudText.Feed(FeedStatus.Ready, 7));
            Assert.AreEqual("EMPTY - OPEN LID", HudText.Feed(FeedStatus.Empty, 0));
            Assert.AreEqual("EMPTY - DUMP BOX", HudText.Feed(FeedStatus.DumpBox, 0));   // weapon arm Task 5: the tip lever
        }

        [Test]
        public void Feed_AllocatesNothing()
        {
            // As RangeLabelsTests: the profiler's "GC Allocated In Frame", a 1 KB positive control,
            // and the least of 3 windows of 20000 calls over every status and rounds 0..12.
            HudText.Feed(FeedStatus.Ready, 1);
            using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                System.GC.KeepAlive(control);

                long least = long.MaxValue;
                int seen = 0;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int i = 0; i < 20000; i++)
                    {
                        seen += HudText.Feed((FeedStatus)(i % 8), i % 13).Length;
                    }

                    least = System.Math.Min(least, gc.CurrentValue - before);
                }

                Assert.Greater(seen, 0);
                Assert.AreEqual(0, least, "bytes allocated by 20000 calls (least of 3 windows)");
            }
        }

        [Test]
        public void Checklist_TicksOffSteps()
        {
            Assert.AreEqual("[x] POWER CELL\n[x] SWITCH 1\n[ ] SWITCH 2\n[ ] SWITCH 3\n[ ] MASTER ARM", HudText.Checklist(true, 1, false));
            Assert.AreEqual("[ ] POWER CELL\n[ ] SWITCH 1\n[ ] SWITCH 2\n[ ] SWITCH 3\n[ ] MASTER ARM", HudText.Checklist(false, 0, false));
            Assert.AreEqual("[x] POWER CELL\n[x] SWITCH 1\n[x] SWITCH 2\n[x] SWITCH 3\n[x] MASTER ARM", HudText.Checklist(true, 3, true));
        }

        [Test]
        public void Checklist_AllocatesNothing()
        {
            // As Feed_AllocatesNothing: the profiler's "GC Allocated In Frame", a 1 KB positive control,
            // and the least of 3 windows of 20000 calls over every (cell, switches, armed) combination.
            HudText.Checklist(true, 1, false);
            using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                System.GC.KeepAlive(control);

                long least = long.MaxValue;
                int seen = 0;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int i = 0; i < 20000; i++)
                    {
                        seen += HudText.Checklist((i & 1) == 1, (i >> 1) % 4, (i & 8) != 0).Length;
                    }

                    least = System.Math.Min(least, gc.CurrentValue - before);
                }

                Assert.Greater(seen, 0);
                Assert.AreEqual(0, least, "bytes allocated by 20000 calls (least of 3 windows)");
            }
        }
    }
}
