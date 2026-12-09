using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// When the seat places the pilot by itself: when the headset is worn and the head has held still
    /// for the settle time, at startup and again after each "not worn" stretch (over Link the headset
    /// reports "not worn" while the Meta menu is open, so each menu close reseats; owner ruling
    /// 2026-12-07), or after Rearm (a future in-game menu). Waiting for a still head keeps a glitch
    /// pose from seating the pilot 0.42 m off (headset check, 2026-12-07).
    /// </summary>
    public class RecenterGateTests
    {
        const float Dt = 1f / 90f;
        static readonly Vector3 Seated = new Vector3(0.02f, 0.05f, -0.03f);

        static RecenterGate Make() => new RecenterGate(0.5f, 0.01f, 2f);

        static int Run(RecenterGate g, bool worn, float seconds, Vector3 pos, float yaw = 0f)
        {
            int fires = 0;
            for (float t = 0f; t < seconds; t += Dt)
            {
                if (g.Update(worn, pos, yaw, Dt)) fires++;
            }
            return fires;
        }

        [Test]
        public void NotWorn_NeverFires()
        {
            Assert.AreEqual(0, Run(Make(), false, 5f, Seated));
        }

        [Test]
        public void WornAndSteady_FiresOnce_AfterSettle()
        {
            var g = Make();
            Assert.AreEqual(0, Run(g, true, 0.45f, Seated), "before the settle time");
            Assert.AreEqual(1, Run(g, true, 0.1f, Seated), "settle time reached");
            Assert.AreEqual(0, Run(g, true, 10f, Seated), "staying still never refires");
        }

        [Test]
        public void LateTracking_FiresAfterItArrives()
        {
            var g = Make();
            Assert.AreEqual(0, Run(g, false, 1f, Vector3.zero), "Link not tracking yet");
            Assert.AreEqual(1, Run(g, true, 0.6f, Seated));
        }

        [Test]
        public void Moving_DoesNotFire_UntilStill()
        {
            var g = Make();
            Vector3 p = Seated;
            for (int i = 0; i < 180; i++)
            {
                p += new Vector3(0.02f, 0f, 0f) * (i % 2 == 0 ? 1f : -1f);
                Assert.IsFalse(g.Update(true, p, 0f, Dt), "fired while the head moves 2 cm a frame (frame " + i + ")");
            }
            Assert.AreEqual(0, Run(g, true, 0.45f, p), "still, but not yet for the settle time");
            Assert.AreEqual(1, Run(g, true, 0.1f, p));
        }

        [Test]
        public void Turning_DoesNotFire_UntilStill()
        {
            var g = Make();
            float yaw = 0f;
            for (int i = 0; i < 90; i++)
            {
                yaw += 3f;
                Assert.IsFalse(g.Update(true, Seated, yaw, Dt), "fired while turning 3 deg a frame");
            }
            Assert.AreEqual(1, Run(g, true, 0.6f, Seated, yaw));
        }

        [Test]
        public void NotWornBlip_BeforeFiring_RestartsTheWindow()
        {
            var g = Make();
            Assert.AreEqual(0, Run(g, true, 0.4f, Seated));
            Assert.IsFalse(g.Update(false, Seated, 0f, Dt), "one not-worn frame");
            Assert.AreEqual(0, Run(g, true, 0.4f, Seated), "window restarted after the blip");
            Assert.AreEqual(1, Run(g, true, 0.15f, Seated));
        }

        [Test]
        public void EachReturnFromNotWorn_FiresOnce_WhenSteady()
        {
            var g = Make();
            Assert.AreEqual(1, Run(g, true, 0.6f, Seated));
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual(0, Run(g, false, 1.5f, Seated), "menu open, not worn");
                Assert.AreEqual(1, Run(g, true, 3f, Seated + new Vector3(0.03f * i, 0f, 0f), 10f * i),
                    "menu closed (return " + i + ")");
            }
        }

        [Test]
        public void ReturnOnAGlitchPose_WaitsForTheHeadToSettle()
        {
            var g = Make();
            Assert.AreEqual(1, Run(g, true, 0.6f, Seated));
            Assert.AreEqual(0, Run(g, false, 1f, Seated));
            // Back from the menu on a glitch pose for one frame, then the real one.
            Assert.IsFalse(g.Update(true, new Vector3(0.008f, 0.495f, 0.104f), 0.3f, Dt));
            Assert.AreEqual(0, Run(g, true, 0.45f, Seated), "settling from the real pose");
            Assert.AreEqual(1, Run(g, true, 0.1f, Seated));
        }

        [Test]
        public void Rearm_FiresAgain_WhenSteady()
        {
            var g = Make();
            Assert.AreEqual(1, Run(g, true, 0.6f, Seated));
            Assert.AreEqual(0, Run(g, true, 2f, Seated), "no reseat by itself while worn");
            g.Rearm();
            Assert.AreEqual(0, Run(g, true, 0.45f, Seated), "waits the settle time after the call");
            Assert.AreEqual(1, Run(g, true, 0.1f, Seated));
        }

        [Test]
        public void LongFrame_FiresOnce()
        {
            var g = Make();
            Assert.IsTrue(g.Update(true, Seated, 0f, 0.6f), "one long frame covers the settle time");
            Assert.IsFalse(g.Update(true, Seated, 0f, 0.6f));
        }

        // Spawn seated higher than after a menu recenter (owner headset check, 2026-12-09): the first seat
        // must wait for a level head, as the menu's recenter is taken looking ahead. Looking down or up
        // restarts the still window; it never re-arms a seat already made.
        static int RunLevel(RecenterGate g, bool level, float seconds, Vector3 pos)
        {
            int fires = 0;
            for (float t = 0f; t < seconds; t += Dt)
            {
                if (g.Update(true, level, pos, 0f, Dt)) fires++;
            }
            return fires;
        }

        [Test]
        public void LookingDown_DoesNotFire_UntilLevel()
        {
            var g = Make();
            Assert.AreEqual(0, RunLevel(g, false, 3f, Seated), "a still head looking down doesn't seat");
            Assert.AreEqual(1, RunLevel(g, true, 1f, Seated), "seats once level and still");
        }

        [Test]
        public void LookingDown_AfterSeating_DoesNotRearm()
        {
            var g = Make();
            Assert.AreEqual(1, RunLevel(g, true, 1f, Seated));
            Assert.AreEqual(0, RunLevel(g, false, 2f, Seated));
            Assert.AreEqual(0, RunLevel(g, true, 2f, Seated), "looking back up doesn't seat again");
        }
    }
}
