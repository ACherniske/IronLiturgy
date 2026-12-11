using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's values (Part B, Task 1): the 12 rows, their defaults, and how a
    /// key press steps, resets or sets one of them.
    /// </summary>
    public class SettingsModelTests
    {
        [Test]
        public void Defaults_MatchDesign()
        {
            var m = new SettingsModel();
            Assert.AreEqual(13, m.Rows.Count);
            Assert.AreEqual(1, m.Get(SettingId.RideJolt), "RIDE JOLT on (owner ruling, 2026-12-11)");
            CollectionAssert.AreEqual(new[] { "OFF", "ON" }, m.Row(SettingId.RideJolt).Choices);
            Assert.AreEqual("RIDE JOLT", m.Row(SettingId.RideJolt).Label);
            Assert.AreEqual(0, m.Get(SettingId.Drive));
            Assert.AreEqual(0, m.Get(SettingId.Twist));
            Assert.AreEqual(0, m.Get(SettingId.Aim));
            Assert.AreEqual(1, m.Get(SettingId.LockCone));
            Assert.AreEqual(0, m.Get(SettingId.Range));
            Assert.AreEqual(0, m.Get(SettingId.InvertPitch));
            Assert.AreEqual(10, m.Get(SettingId.Sway));
            Assert.AreEqual(5, m.Get(SettingId.Shake), "SHAKE 50 % (owner, headset 2026-12-11: with RIDE JOLT)");
            Assert.AreEqual(0, m.Get(SettingId.Vignette));
            Assert.AreEqual(10, m.Get(SettingId.Volume));
            Assert.AreEqual(0, m.Get(SettingId.Checklist));
            Assert.AreEqual("MEDIUM", m.Row(SettingId.LockCone).Choices[m.Get(SettingId.LockCone)]);
            Assert.AreEqual("CREW ASSIST", m.Row(SettingId.Checklist).Choices[1]);
            Assert.AreEqual(SettingKind.Percent, m.Row(SettingId.Sway).Kind);
            Assert.AreEqual(SettingKind.Action, m.Row(SettingId.RecenterSeat).Kind);
            foreach (var row in m.Rows)
                Assert.AreEqual(row.Id != SettingId.RecenterSeat, row.Persisted, row.Label);
        }

        [Test]
        public void Step_Up_Down_NoWrap()
        {
            var m = new SettingsModel();
            Assert.AreEqual(StepResult.Changed, m.Step(SettingId.Drive, +1));
            Assert.AreEqual(1, m.Get(SettingId.Drive));
            Assert.AreEqual(StepResult.AtEnd, m.Step(SettingId.Drive, +1));
            Assert.AreEqual(1, m.Get(SettingId.Drive));
            Assert.AreEqual(StepResult.Changed, m.Step(SettingId.Drive, -1));
            Assert.AreEqual(StepResult.AtEnd, m.Step(SettingId.Drive, -1));
            Assert.AreEqual(0, m.Get(SettingId.Drive));
            Assert.AreEqual(StepResult.AtEnd, m.Step(SettingId.Sway, +1));
            Assert.AreEqual(10, m.Get(SettingId.Sway));
            Assert.AreEqual(StepResult.Changed, m.Step(SettingId.Sway, -1));
            Assert.AreEqual(9, m.Get(SettingId.Sway));
        }

        [Test]
        public void Step_RaisesChanged_OnlyOnAChange()
        {
            var m = new SettingsModel();
            int count = 0;
            m.Changed += id => count++;
            m.Step(SettingId.Drive, +1);
            m.Step(SettingId.Drive, +1);   // at the end: no change
            Assert.AreEqual(1, count);
        }

        [Test]
        public void Step_Action_Ran_RaisesChanged()
        {
            var m = new SettingsModel();
            SettingId? seen = null;
            m.Changed += id => seen = id;
            Assert.AreEqual(StepResult.Ran, m.Step(SettingId.RecenterSeat, +1));
            Assert.AreEqual(SettingId.RecenterSeat, seen);
            seen = null;
            Assert.AreEqual(StepResult.Ran, m.Step(SettingId.RecenterSeat, -1));
            Assert.AreEqual(SettingId.RecenterSeat, seen);
        }

        [Test]
        public void Reset_OnlyThatRow()
        {
            var m = new SettingsModel();
            m.Step(SettingId.Drive, +1);
            m.Step(SettingId.Sway, -1);
            m.Reset(SettingId.Drive);
            Assert.AreEqual(0, m.Get(SettingId.Drive));
            Assert.AreEqual(9, m.Get(SettingId.Sway));
        }

        [Test]
        public void Set_Clamps()
        {
            var m = new SettingsModel();
            Assert.IsTrue(m.Set(SettingId.Sway, -4));
            Assert.AreEqual(0, m.Get(SettingId.Sway));
            Assert.IsTrue(m.Set(SettingId.Sway, 99));
            Assert.AreEqual(10, m.Get(SettingId.Sway));
            Assert.IsFalse(m.Set(SettingId.Sway, 10));
            Assert.IsTrue(m.Set(SettingId.Twist, 7));
            Assert.AreEqual(2, m.Get(SettingId.Twist));
        }
            [Test]
        public void Change_FromOutside_RaisesOnlyWhenItMoves()
        {
            // A change made outside the screen (the aim stick's range button): set and raised, so it saves and redraws.
            var m = new SettingsModel();
            int count = 0;
            m.Changed += id => count++;
            Assert.IsTrue(m.Change(SettingId.Range, 1));
            Assert.AreEqual(1, m.Get(SettingId.Range));
            Assert.AreEqual(1, count, "raised once");
            Assert.IsFalse(m.Change(SettingId.Range, 1), "same value: no change");
            Assert.AreEqual(1, count, "and nothing raised");
        }

        [Test]
        public void IsActive_LockCone_FollowsAim()
        {
            var m = new SettingsModel();
            Assert.IsTrue(m.IsActive(SettingId.LockCone), "STICK+LOCK by default: the cone counts");
            m.Set(SettingId.Aim, 1);   // STICK
            Assert.IsFalse(m.IsActive(SettingId.LockCone), "STICK alone: no lock, no cone");
            foreach (var row in m.Rows)
                if (row.Id != SettingId.LockCone) Assert.IsTrue(m.IsActive(row.Id), row.Label + " always counts");
            m.Set(SettingId.Aim, 0);
            Assert.IsTrue(m.IsActive(SettingId.LockCone), "STICK+LOCK again: it counts again");
        }

        [Test]
        public void LockCone_Inactive_KeepsItsValue()
        {
            var m = new SettingsModel();
            m.Set(SettingId.LockCone, 2);
            m.Set(SettingId.Aim, 1);
            Assert.AreEqual(2, m.Get(SettingId.LockCone), "kept while it doesn't count");
            m.Set(SettingId.Aim, 0);
            Assert.AreEqual(2, m.Get(SettingId.LockCone), "and there when it counts again");
        }
    }
}
