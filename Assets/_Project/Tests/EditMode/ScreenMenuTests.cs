using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's keys (Part B, Task 4): five row keys pick a row; on the right ▲ ▼ step it,
    /// the spare does nothing, PAGE wraps to the next page and picks its first row, RESET puts the
    /// picked row (only) back to its default.
    /// </summary>
    public class ScreenMenuTests
    {
        static ScreenMenu NewMenu(out SettingsModel m)
        {
            m = new SettingsModel();
            return new ScreenMenu(m, ScreenMenu.SettingsPages);
        }

        [Test]
        public void SettingsPages_MatchDesign()
        {
            var p = ScreenMenu.SettingsPages;
            Assert.AreEqual(3, p.Count);
            CollectionAssert.AreEqual(new[] { SettingId.Drive, SettingId.Twist, SettingId.Aim, SettingId.LockCone, SettingId.Range }, p[0].Rows);
            CollectionAssert.AreEqual(new[] { SettingId.InvertPitch, SettingId.Sway, SettingId.Shake, SettingId.Vignette, SettingId.Volume }, p[1].Rows);
            CollectionAssert.AreEqual(new[] { SettingId.RecenterSeat, SettingId.RideJolt }, p[2].Rows);
            foreach (var page in p)
                CollectionAssert.DoesNotContain(page.Rows, SettingId.Checklist, "CHECKLIST is off the screen (design 13): the clipboard's later");
            foreach (var page in p) Assert.AreEqual("SETTINGS", page.Title);
        }

        [Test]
        public void SettingsPages_OneReadOnlyList()
        {
            // Review N1: a property that built a new array on every read would make garbage if read in play.
            Assert.AreSame(ScreenMenu.SettingsPages, ScreenMenu.SettingsPages);
            var list = ScreenMenu.SettingsPages as System.Collections.IList;
            Assert.IsTrue(list == null || list.IsReadOnly, "shared, so nobody can swap a page out");
        }

        [Test]
        public void Reset_NothingToDo_ReportsAtEnd()
        {
            // Review N2: RESET on a row already at its default (or the RECENTER action) did nothing.
            var menu = NewMenu(out var m);
            int changes = 0;
            m.Changed += id => changes++;
            menu.Press(ScreenKey.Row1);   // TWIST, at its default
            Assert.AreEqual(MenuResult.AtEnd, menu.Press(ScreenKey.Reset));
            menu.Press(ScreenKey.Page);
            menu.Press(ScreenKey.Page);
            menu.Press(ScreenKey.Row0);   // RECENTER SEAT
            Assert.AreEqual(SettingId.RecenterSeat, menu.PickedId);
            Assert.AreEqual(MenuResult.AtEnd, menu.Press(ScreenKey.Reset));
            Assert.AreEqual(0, changes);
        }

        [Test]
        public void StartsOnPageOne_NothingPicked()
        {
            var menu = NewMenu(out _);
            Assert.AreEqual(0, menu.Page);
            Assert.AreEqual(-1, menu.Picked);
            Assert.IsNull(menu.PickedId);
        }

        [Test]
        public void PickRow_ThenUp_ChangesThatRow()
        {
            var menu = NewMenu(out var m);
            Assert.AreEqual(MenuResult.Picked, menu.Press(ScreenKey.Row1));
            Assert.AreEqual(1, menu.Picked);
            Assert.AreEqual(SettingId.Twist, menu.PickedId);
            Assert.AreEqual(MenuResult.Changed, menu.Press(ScreenKey.Up));
            Assert.AreEqual(1, m.Get(SettingId.Twist));
            Assert.AreEqual(0, m.Get(SettingId.Drive), "only the picked row moves");
            Assert.AreEqual(MenuResult.Changed, menu.Press(ScreenKey.Down));
            Assert.AreEqual(0, m.Get(SettingId.Twist));
        }

        [Test]
        public void Up_NothingPicked_None()
        {
            var menu = NewMenu(out var m);
            Assert.AreEqual(MenuResult.None, menu.Press(ScreenKey.Up));
            Assert.AreEqual(MenuResult.None, menu.Press(ScreenKey.Down));
            Assert.AreEqual(MenuResult.None, menu.Press(ScreenKey.Reset));
            foreach (var row in m.Rows) Assert.AreEqual(row.Default, m.Get(row.Id), row.Label);
        }

        [Test]
        public void EmptySlot_None()
        {
            var menu = NewMenu(out _);
            menu.Press(ScreenKey.Page);
            menu.Press(ScreenKey.Page);   // page 3: RECENTER SEAT, RIDE JOLT
            Assert.AreEqual(MenuResult.None, menu.Press(ScreenKey.Row2));
            Assert.AreEqual(MenuResult.None, menu.Press(ScreenKey.Row4));
            Assert.AreEqual(0, menu.Picked, "an empty slot keeps the pick");
        }

        [Test]
        public void Page_Wraps_PicksFirst()
        {
            var menu = NewMenu(out _);
            menu.Press(ScreenKey.Row3);
            Assert.AreEqual(MenuResult.Paged, menu.Press(ScreenKey.Page));
            Assert.AreEqual(1, menu.Page);
            Assert.AreEqual(0, menu.Picked);
            Assert.AreEqual(SettingId.InvertPitch, menu.PickedId);
            menu.Press(ScreenKey.Row4);
            menu.Press(ScreenKey.Page);
            Assert.AreEqual(2, menu.Page);
            Assert.AreEqual(SettingId.RecenterSeat, menu.PickedId);
            Assert.AreEqual(MenuResult.Paged, menu.Press(ScreenKey.Page));
            Assert.AreEqual(0, menu.Page, "wraps");
            Assert.AreEqual(0, menu.Picked);
            Assert.AreEqual(SettingId.Drive, menu.PickedId);
        }

        [Test]
        public void Reset_PickedRowOnly()
        {
            var menu = NewMenu(out var m);
            m.Set(SettingId.Drive, 1);
            m.Set(SettingId.Twist, 2);
            menu.Press(ScreenKey.Row1);
            Assert.AreEqual(MenuResult.ResetDone, menu.Press(ScreenKey.Reset));
            Assert.AreEqual(0, m.Get(SettingId.Twist));
            Assert.AreEqual(1, m.Get(SettingId.Drive), "never all");
        }

        [Test]
        public void AtEnd_Reported()
        {
            var menu = NewMenu(out var m);
            menu.Press(ScreenKey.Row0);
            Assert.AreEqual(MenuResult.AtEnd, menu.Press(ScreenKey.Down));   // MODERN is the first word
            Assert.AreEqual(MenuResult.Changed, menu.Press(ScreenKey.Up));
            Assert.AreEqual(MenuResult.AtEnd, menu.Press(ScreenKey.Up));     // CLASSIC is the last
            Assert.AreEqual(1, m.Get(SettingId.Drive));
            menu.Press(ScreenKey.Page);
            menu.Press(ScreenKey.Row1);   // SWAY at 100 %
            Assert.AreEqual(MenuResult.AtEnd, menu.Press(ScreenKey.Up));
            Assert.AreEqual(MenuResult.Changed, menu.Press(ScreenKey.Down));
            Assert.AreEqual(9, m.Get(SettingId.Sway));
        }

        [Test]
        public void Action_Ran()
        {
            var menu = NewMenu(out var m);
            int runs = 0;
            m.Changed += id => { if (id == SettingId.RecenterSeat) runs++; };
            menu.Press(ScreenKey.Page);
            menu.Press(ScreenKey.Page);
            menu.Press(ScreenKey.Row0);
            Assert.AreEqual(SettingId.RecenterSeat, menu.PickedId);
            Assert.AreEqual(MenuResult.Ran, menu.Press(ScreenKey.Up));
            Assert.AreEqual(MenuResult.Ran, menu.Press(ScreenKey.Down));
            Assert.AreEqual(2, runs);
        }

        [Test]
        public void Spare_None()
        {
            var menu = NewMenu(out var m);
            menu.Press(ScreenKey.Row2);
            Assert.AreEqual(MenuResult.None, menu.Press(ScreenKey.Spare));
            Assert.AreEqual(2, menu.Picked);
            Assert.AreEqual(0, menu.Page);
            Assert.AreEqual(0, m.Get(SettingId.Aim));
        }

        [Test]
        public void Page_MoreThanFiveRows_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => new ScreenPage("X",
                SettingId.Drive, SettingId.Twist, SettingId.Aim, SettingId.LockCone, SettingId.Range, SettingId.Sway));
        }

        [Test]
        public void RowKey_InactiveRow_Unavailable_NothingPicked()
        {
            var menu = NewMenu(out var m);
            m.Set(SettingId.Aim, 1);   // STICK: LOCK CONE (row 3) doesn't count
            Assert.AreEqual(MenuResult.Unavailable, menu.Press(ScreenKey.Row3));
            Assert.AreEqual(-1, menu.Picked, "nothing picked");
            Assert.AreEqual(MenuResult.Picked, menu.Press(ScreenKey.Row2));
            Assert.AreEqual(MenuResult.Unavailable, menu.Press(ScreenKey.Row3));
            Assert.AreEqual(2, menu.Picked, "the pick stays on AIM");
            Assert.AreEqual(MenuResult.Changed, menu.Press(ScreenKey.Down), "AIM back to STICK+LOCK");
            Assert.AreEqual(MenuResult.Picked, menu.Press(ScreenKey.Row3), "and LOCK CONE picks again");
        }

        [Test]
        public void Step_InactivePicked_Unavailable()
        {
            var menu = NewMenu(out var m);
            menu.Press(ScreenKey.Row3);
            Assert.AreEqual(MenuResult.Changed, menu.Press(ScreenKey.Up));   // MEDIUM -> LARGE
            m.Set(SettingId.Aim, 1);   // AIM changed under it (a load)
            Assert.AreEqual(MenuResult.Unavailable, menu.Press(ScreenKey.Down));
            Assert.AreEqual(MenuResult.Unavailable, menu.Press(ScreenKey.Up));
            Assert.AreEqual(MenuResult.Unavailable, menu.Press(ScreenKey.Reset));
            Assert.AreEqual(2, m.Get(SettingId.LockCone), "nothing changed it");
        }
    }
}
