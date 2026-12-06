using System;
using IronLiturgy.Core;
using NUnit.Framework;
using Unity.Profiling;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's text (Part B, Task 4; terminal look, owner 2026-12-05): a 26-character line
    /// per row (pick marker, label from column 2, dot leaders, the value in brackets at the right edge),
    /// the title bar "== SETTINGS ==  PG 2/3", and no garbage per write.
    /// </summary>
    public class ScreenTextTests
    {
        readonly char[] _buf = new char[64];

        string Line(ScreenMenu menu, int slot)
        {
            int n = ScreenText.Line(menu, slot, _buf);
            return new string(_buf, 0, n);
        }

        string Title(ScreenMenu menu)
        {
            int n = ScreenText.Title(menu, _buf);
            return new string(_buf, 0, n);
        }

        /// <summary>The line's rule, spelled out: leaders when the gap has room for " . ", else spaces.</summary>
        static string Expect(char marker, string label, string value)
        {
            string head = marker + " " + label;
            if (value.Length == 0) return head.PadRight(ScreenText.Width);
            string tail = "[" + value + "]";
            int gap = ScreenText.Width - head.Length - tail.Length;
            string fill = gap >= 3 ? " " + new string('.', gap - 2) + " " : new string(' ', gap);
            return head + fill + tail;
        }

        [Test]
        public void Line_Format()
        {
            var m = new SettingsModel();
            var menu = new ScreenMenu(m, ScreenMenu.SettingsPages);
            menu.Press(ScreenKey.Row0);
            Assert.AreEqual(26, ScreenText.Width);
            Assert.AreEqual("> DRIVE ......... [MODERN]", Line(menu, 0));
            Assert.AreEqual(Expect('>', "DRIVE", "MODERN"), Line(menu, 0));
            Assert.AreEqual(ScreenText.Width, Line(menu, 0).Length);
            Assert.AreEqual(Expect(' ', "AIM", "STICK+LOCK"), Line(menu, 2));
            Assert.AreEqual(Expect(' ', "LOCK CONE", "MEDIUM"), Line(menu, 3));

            menu.Press(ScreenKey.Page);   // page 2, INVERT PITCH picked
            m.Set(SettingId.Sway, 7);
            m.Set(SettingId.Shake, 0);
            Assert.AreEqual(Expect('>', "INVERT PITCH", "OFF"), Line(menu, 0));
            Assert.AreEqual(Expect(' ', "SWAY", "70 %"), Line(menu, 1));
            Assert.AreEqual(Expect(' ', "SHAKE", "0 %"), Line(menu, 2));
            Assert.AreEqual(Expect(' ', "VOLUME", "100 %"), Line(menu, 4));
            Assert.AreEqual("  VOLUME ......... [100 %]", Line(menu, 4));

            menu.Press(ScreenKey.Page);   // page 3
            m.Set(SettingId.Checklist, 1);
            Assert.AreEqual("> CHECKLIST  [CREW ASSIST]", Line(menu, 0), "the longest pair: no room for leaders, two spaces");
            Assert.AreEqual(Expect(' ', "RECENTER SEAT", ""), Line(menu, 1), "an action shows no value");
            Assert.AreEqual(0, ScreenText.Line(menu, 2, _buf), "an empty slot writes nothing");
        }

        [Test]
        public void Line_EveryRowAndValueFits()
        {
            var m = new SettingsModel();
            var menu = new ScreenMenu(m, ScreenMenu.SettingsPages);
            for (int p = 0; p < ScreenMenu.SettingsPages.Count; p++)
            {
                var rows = ScreenMenu.SettingsPages[p].Rows;
                for (int slot = 0; slot < rows.Length; slot++)
                {
                    var row = m.Row(rows[slot]);
                    for (int v = 0; v <= row.Max; v++)
                    {
                        m.Set(row.Id, v);
                        string line = Line(menu, slot);
                        Assert.AreEqual(ScreenText.Width, line.Length, row.Label);
                        StringAssert.StartsWith(" " + row.Label + " ", line.Substring(1), row.Label + " " + v);
                        if (row.Kind == SettingKind.Action) continue;
                        StringAssert.EndsWith("]", line, row.Label + " " + v);
                        int open = line.LastIndexOf('[');
                        Assert.AreEqual(' ', line[open - 1], row.Label + " " + v + ": a space before the value");
                        Assert.GreaterOrEqual(open, 2 + row.Label.Length + 1, row.Label + " " + v + ": the value never covers the label");
                    }
                    m.Set(row.Id, row.Default);
                }
                menu.Press(ScreenKey.Page);
            }
        }

        [Test]
        public void Title_Format()
        {
            var menu = new ScreenMenu(new SettingsModel(), ScreenMenu.SettingsPages);
            Assert.AreEqual("== SETTINGS ==  PG 1/3", Title(menu));
            menu.Press(ScreenKey.Page);
            Assert.AreEqual("== SETTINGS ==  PG 2/3", Title(menu));
            menu.Press(ScreenKey.Page);
            Assert.AreEqual("== SETTINGS ==  PG 3/3", Title(menu));
        }

        [Test]
        public void Title_CountsPagesOfItsTitle()
        {
            var pages = new[]
            {
                new ScreenPage("SETTINGS", SettingId.Drive),
                new ScreenPage("SETTINGS", SettingId.Sway),
                new ScreenPage("TRIALS", SettingId.Volume),
            };
            var menu = new ScreenMenu(new SettingsModel(), pages);
            Assert.AreEqual("== SETTINGS ==  PG 1/2", Title(menu));
            menu.Press(ScreenKey.Page);
            Assert.AreEqual("== SETTINGS ==  PG 2/2", Title(menu));
            menu.Press(ScreenKey.Page);
            Assert.AreEqual("== TRIALS ==  PG 1/1", Title(menu));
        }

        [Test]
        public void Title_LongTitle_CutToKeepThePage()
        {
            var menu = new ScreenMenu(new SettingsModel(), new[] { new ScreenPage("A VERY LONG PAGE TITLE", SettingId.Drive) });
            string title = Title(menu);
            Assert.LessOrEqual(title.Length, ScreenText.Width);
            Assert.AreEqual("== A VERY LON ==  PG 1/1", title, "room kept for a two-digit \"nn/mm\"");
        }

        [Test]
        public void ShortBuffer_Throws()
        {
            var menu = new ScreenMenu(new SettingsModel(), ScreenMenu.SettingsPages);
            Assert.Throws<ArgumentException>(() => ScreenText.Line(menu, 0, new char[ScreenText.Width - 1]));
            Assert.Throws<ArgumentException>(() => ScreenText.Title(menu, new char[ScreenText.Width - 1]));
        }

        [Test]
        public void Standby_Lines()
        {
            // Design 12.2 (owner, 2026-12-06): stowed, the unit's name in the title bar and PULL TO OPEN
            // on the middle row; the other rows blank. Task 12 (owner, 2026-12-06): a cursor blinks one
            // space after it, so the words and the cursor are centred together (6 either side).
            for (int i = 0; i < 5; i++)
            {
                int n = ScreenText.Standby(i, _buf);
                if (i == 2)
                    Assert.AreEqual("      PULL TO OPEN        ", new string(_buf, 0, n), "the middle row, centred in 26 with its cursor");
                else
                    Assert.AreEqual(0, n, "row " + i + " blank");
            }
            Assert.AreEqual(0, ScreenText.Standby(-1, _buf));
            Assert.AreEqual(0, ScreenText.Standby(5, _buf));

            int t = ScreenText.StandbyTitle("SETTINGS", _buf);
            Assert.AreEqual("== SETTINGS ==", new string(_buf, 0, t));
            t = ScreenText.StandbyTitle("A NAME FAR TOO LONG FOR THE BAR", _buf);
            Assert.LessOrEqual(t, ScreenText.Width, "a long name is cut to the line");
            StringAssert.EndsWith(" ==", new string(_buf, 0, t), "and keeps its closing bar");
            Assert.Throws<ArgumentException>(() => ScreenText.Standby(2, new char[ScreenText.Width - 1]));
        }

        [Test]
        public void Cursor_Cell()
        {
            // Task 12 (owner, 2026-12-06): the cursor sits on the picked row's marker cell (column 0, the
            // '>'); on standby, one space after PULL TO OPEN; with nothing picked, nowhere.
            var menu = new ScreenMenu(new SettingsModel(), ScreenMenu.SettingsPages);
            Assert.IsFalse(ScreenText.CursorCell(menu, false, out _, out _), "nothing picked: no cursor");

            menu.Press(ScreenKey.Row1);
            Assert.IsTrue(ScreenText.CursorCell(menu, false, out int row, out int col));
            Assert.AreEqual(1, row, "the picked row");
            Assert.AreEqual(0, col, "the marker's cell");
            ScreenText.Line(menu, row, _buf);
            Assert.AreEqual('>', _buf[col], "it covers the '>'");

            Assert.IsTrue(ScreenText.CursorCell(menu, true, out row, out col), "standby: always a cursor");
            Assert.AreEqual(ScreenText.StandbyRow, row);
            int n = ScreenText.Standby(row, _buf);
            string line = new string(_buf, 0, n);
            int end = line.IndexOf(ScreenText.PullToOpen, StringComparison.Ordinal) + ScreenText.PullToOpen.Length;
            Assert.AreEqual(end + 1, col, "one space after the words");
            Assert.AreEqual(' ', _buf[col], "on a blank cell");
            Assert.AreEqual(ScreenText.Width - 1 - col, line.IndexOf('P'), "the words and the cursor centred together");
        }

        [Test]
        public void Write_NoAllocation()
        {
            var m = new SettingsModel();
            var menu = new ScreenMenu(m, ScreenMenu.SettingsPages);
            menu.Press(ScreenKey.Page);   // the percent rows
            m.Set(SettingId.Sway, 7);
            for (int i = 0; i < 5; i++) ScreenText.Line(menu, i, _buf);   // warm up
            ScreenText.Title(menu, _buf);
            ScreenText.Standby(2, _buf);
            ScreenText.StandbyTitle("SETTINGS", _buf);

            // The profiler's running "GC Allocated In Frame" count, as RangeLabelsTests does
            // (GC.GetAllocatedBytesForCurrentThread reads 0 under Unity's Mono: this test passed with a
            // string-building mutant when it used that). The least of three windows of 1,000 redraws.
            using (var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                GC.KeepAlive(control);

                long least = long.MaxValue;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int n = 0; n < 1000; n++)
                    {
                        for (int i = 0; i < 5; i++) ScreenText.Line(menu, i, _buf);
                        ScreenText.Title(menu, _buf);
                        for (int i = 0; i < 5; i++) ScreenText.Standby(i, _buf);
                        ScreenText.StandbyTitle("SETTINGS", _buf);
                    }
                    least = Math.Min(least, gc.CurrentValue - before);
                }
                Assert.AreEqual(0, least, "bytes allocated by 1,000 redraws (least of 3 windows)");
            }
        }
    }
}
