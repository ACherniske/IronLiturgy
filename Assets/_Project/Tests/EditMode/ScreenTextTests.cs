using System;
using IronLiturgy.Core;
using NUnit.Framework;
using Unity.Profiling;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's text (Part B, Task 4): a 24-character line per row (pick marker, label from
    /// column 2, value right-aligned to the edge), the footer "SETTINGS 2/3", and no garbage per write.
    /// </summary>
    public class ScreenTextTests
    {
        readonly char[] _buf = new char[64];

        string Line(ScreenMenu menu, int slot)
        {
            int n = ScreenText.Line(menu, slot, _buf);
            return new string(_buf, 0, n);
        }

        string Footer(ScreenMenu menu)
        {
            int n = ScreenText.Footer(menu, _buf);
            return new string(_buf, 0, n);
        }

        static string Expect(char marker, string label, string value) =>
            (marker + " " + label).PadRight(ScreenText.Width - value.Length) + value;

        [Test]
        public void Line_Format()
        {
            var m = new SettingsModel();
            var menu = new ScreenMenu(m, ScreenMenu.SettingsPages);
            menu.Press(ScreenKey.Row0);
            Assert.AreEqual("> DRIVE           MODERN", Line(menu, 0));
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

            menu.Press(ScreenKey.Page);   // page 3
            Assert.AreEqual(Expect(' ', "RECENTER SEAT", ""), Line(menu, 1), "an action shows no value");
            Assert.AreEqual(0, ScreenText.Line(menu, 2, _buf), "an empty slot writes nothing");
        }

        [Test]
        public void Line_EveryRowAndValueFits()
        {
            var m = new SettingsModel();
            var menu = new ScreenMenu(m, ScreenMenu.SettingsPages);
            for (int p = 0; p < ScreenMenu.SettingsPages.Length; p++)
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
                    }
                    m.Set(row.Id, row.Default);
                }
                menu.Press(ScreenKey.Page);
            }
        }

        [Test]
        public void Footer_Format()
        {
            var menu = new ScreenMenu(new SettingsModel(), ScreenMenu.SettingsPages);
            Assert.AreEqual("SETTINGS 1/3", Footer(menu));
            menu.Press(ScreenKey.Page);
            Assert.AreEqual("SETTINGS 2/3", Footer(menu));
            menu.Press(ScreenKey.Page);
            Assert.AreEqual("SETTINGS 3/3", Footer(menu));
        }

        [Test]
        public void Footer_CountsPagesOfItsTitle()
        {
            var pages = new[]
            {
                new ScreenPage("SETTINGS", SettingId.Drive),
                new ScreenPage("SETTINGS", SettingId.Sway),
                new ScreenPage("TRIALS", SettingId.Volume),
            };
            var menu = new ScreenMenu(new SettingsModel(), pages);
            Assert.AreEqual("SETTINGS 1/2", Footer(menu));
            menu.Press(ScreenKey.Page);
            Assert.AreEqual("SETTINGS 2/2", Footer(menu));
            menu.Press(ScreenKey.Page);
            Assert.AreEqual("TRIALS 1/1", Footer(menu));
        }

        [Test]
        public void ShortBuffer_Throws()
        {
            var menu = new ScreenMenu(new SettingsModel(), ScreenMenu.SettingsPages);
            Assert.Throws<ArgumentException>(() => ScreenText.Line(menu, 0, new char[ScreenText.Width - 1]));
            Assert.Throws<ArgumentException>(() => ScreenText.Footer(menu, new char[ScreenText.Width - 1]));
        }

        [Test]
        public void Write_NoAllocation()
        {
            var m = new SettingsModel();
            var menu = new ScreenMenu(m, ScreenMenu.SettingsPages);
            menu.Press(ScreenKey.Page);   // the percent rows
            m.Set(SettingId.Sway, 7);
            for (int i = 0; i < 5; i++) ScreenText.Line(menu, i, _buf);   // warm up
            ScreenText.Footer(menu, _buf);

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
                        ScreenText.Footer(menu, _buf);
                    }
                    least = Math.Min(least, gc.CurrentValue - before);
                }
                Assert.AreEqual(0, least, "bytes allocated by 1,000 redraws (least of 3 windows)");
            }
        }
    }
}
