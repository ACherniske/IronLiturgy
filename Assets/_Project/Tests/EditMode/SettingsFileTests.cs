using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// settings.json (Part B, Task 1): written by hand, read tolerantly. A missing, broken, old or
    /// hand-edited file never stops the game: bad values fall back or clamp, good ones are kept.
    /// </summary>
    public class SettingsFileTests
    {
        [Test]
        public void RoundTrip_EveryRow()
        {
            var a = new SettingsModel();
            a.Set(SettingId.Drive, 1);
            a.Set(SettingId.Twist, 2);
            a.Set(SettingId.Aim, 1);
            a.Set(SettingId.LockCone, 2);
            a.Set(SettingId.Range, 1);
            a.Set(SettingId.InvertPitch, 1);
            a.Set(SettingId.Sway, 4);
            a.Set(SettingId.Shake, 0);
            a.Set(SettingId.Vignette, 2);
            a.Set(SettingId.Volume, 7);
            a.Set(SettingId.Checklist, 1);

            var b = new SettingsModel();
            Assert.AreEqual(LoadResult.Ok, SettingsFile.Read(SettingsFile.Write(a), b));
            foreach (var row in a.Rows)
                Assert.AreEqual(a.Get(row.Id), b.Get(row.Id), row.Label);
        }

        [Test]
        public void Write_StoresWordsAndPercents()
        {
            var m = new SettingsModel();
            m.Set(SettingId.Drive, 1);
            m.Set(SettingId.Sway, 4);
            string json = SettingsFile.Write(m);
            StringAssert.Contains("\"version\": 1", json);
            StringAssert.Contains("\"drive\": \"CLASSIC\"", json);
            StringAssert.Contains("\"sway\": 40", json);
        }

        [Test]
        public void Load_OldFile_KeepsChecklist()
        {
            // A file saved before CHECKLIST left the screen (design 13): the value is kept for the clipboard.
            var m = new SettingsModel();
            Assert.AreEqual(LoadResult.Partial, SettingsFile.Read("{ \"version\": 1, \"checklist\": \"CREW ASSIST\" }", m), "the other rows missing: partial, as any short file");
            Assert.AreEqual(1, m.Get(SettingId.Checklist));
        }

        [Test]
        public void Save_StillWritesChecklist()
        {
            var m = new SettingsModel();
            m.Set(SettingId.Checklist, 1);
            StringAssert.Contains("\"checklist\": \"CREW ASSIST\"", SettingsFile.Write(m));
        }

        [Test]
        public void Write_HasNoRecenter()
        {
            string json = SettingsFile.Write(new SettingsModel());
            StringAssert.DoesNotContain("recenter", json.ToLowerInvariant());
        }

        [Test]
        public void Read_Missing_GivesDefaults()
        {
            var m = new SettingsModel();
            Assert.AreEqual(LoadResult.Missing, SettingsFile.Read(null, m));
            Assert.AreEqual(LoadResult.Missing, SettingsFile.Read("", m));
            Assert.AreEqual(1, m.Get(SettingId.LockCone));
        }

        [Test]
        public void Read_Broken_GivesDefaults()
        {
            var m = new SettingsModel();
            m.Set(SettingId.Drive, 1);
            Assert.AreEqual(LoadResult.Broken, SettingsFile.Read("{not json", m));
            Assert.AreEqual(0, m.Get(SettingId.Drive));
            Assert.AreEqual(10, m.Get(SettingId.Sway));
        }

        [Test]
        public void Read_OlderVersion_KeepsReadableValues()
        {
            var m = new SettingsModel();
            string json = SettingsFile.Write(Changed()).Replace("\"version\": 1", "\"version\": 0");
            Assert.AreEqual(LoadResult.OlderVersion, SettingsFile.Read(json, m));
            Assert.AreEqual(1, m.Get(SettingId.Drive));
            Assert.AreEqual(4, m.Get(SettingId.Sway));
        }

        [Test]
        public void Load_BadValues_ClampOrDefault_KeepsGoodOnes()
        {
            var m = new SettingsModel();
            string json = SettingsFile.Write(Changed())
                .Replace("\"sway\": 40", "\"sway\": 250")
                .Replace("\"drive\": \"CLASSIC\"", "\"drive\": \"HOVER\"")
                .Replace("\"shake\": 50", "\"shake\": 30");   // SHAKE's default is 50 % (2026-12-11)
            Assert.AreEqual(LoadResult.Partial, SettingsFile.Read(json, m));
            Assert.AreEqual(10, m.Get(SettingId.Sway));
            Assert.AreEqual(0, m.Get(SettingId.Drive));
            Assert.AreEqual(3, m.Get(SettingId.Shake));
            Assert.AreEqual(2, m.Get(SettingId.Vignette));
        }

        [Test]
        public void Read_MissingRow_KeepsDefault_Partial()
        {
            var m = new SettingsModel();
            string json = "{ \"version\": 1, \"drive\": \"CLASSIC\" }";
            Assert.AreEqual(LoadResult.Partial, SettingsFile.Read(json, m));
            Assert.AreEqual(1, m.Get(SettingId.Drive));
            Assert.AreEqual(1, m.Get(SettingId.LockCone));
        }

        [Test]
        public void Read_UnknownKeys_Ignored()
        {
            var m = new SettingsModel();
            string json = SettingsFile.Write(new SettingsModel()).Replace("{", "{ \"future\": \"X\", \"n\": 3,");
            Assert.AreEqual(LoadResult.Ok, SettingsFile.Read(json, m));
        }

        [Test]
        public void Read_UnreadableValues_SkippedAlone_KeepsGoodOnes()
        {
            // Review M2: one value the reader can't parse must not throw away the whole file.
            var m = new SettingsModel();
            string json = SettingsFile.Write(Changed())
                .Replace("{", "{ \"bindings\": {\"x\": [1, {\"y\": \"}]\"}]}, \"list\": [1, 2],")
                .Replace("\"sway\": 40", "\"sway\": 70%")
                .Replace("\"volume\": 100", "\"volume\": 70 %");
            Assert.AreEqual(LoadResult.Partial, SettingsFile.Read(json, m));
            Assert.AreEqual(1, m.Get(SettingId.Drive), "good values kept");
            Assert.AreEqual(2, m.Get(SettingId.Vignette));
            Assert.AreEqual(10, m.Get(SettingId.Sway), "the unreadable row takes its default");
            Assert.AreEqual(10, m.Get(SettingId.Volume));
        }

        [Test]
        public void Read_NewerVersion_UnknownObject_KeepsValues()
        {
            var m = new SettingsModel();
            string json = "{ \"version\": 2, \"drive\": \"CLASSIC\", \"bindings\": {\"x\": 1} }";
            Assert.AreEqual(LoadResult.Partial, SettingsFile.Read(json, m));
            Assert.AreEqual(1, m.Get(SettingId.Drive));
        }

        [Test]
        public void Read_TrailingComma_Accepted()
        {
            var m = new SettingsModel();
            string json = SettingsFile.Write(Changed()).Replace("\n}\n", ",\n}\n");
            Assert.AreEqual(LoadResult.Ok, SettingsFile.Read(json, m));
            Assert.AreEqual(1, m.Get(SettingId.Drive));
        }

        [Test]
        public void Read_UnclosedValue_StillBroken()
        {
            var m = new SettingsModel();
            Assert.AreEqual(LoadResult.Broken, SettingsFile.Read("{ \"version\": 1, \"drive\": [1, 2", m));
            Assert.AreEqual(LoadResult.Broken, SettingsFile.Read("{ \"version\": 1, \"drive\": \"CLASSIC\"", m));
            Assert.AreEqual(LoadResult.Broken, SettingsFile.Read("{ \"version\": 1, \"drive\": {\"a\": 1 ]", m));
            Assert.AreEqual(0, m.Get(SettingId.Drive));
        }

        [Test]
        public void Read_Raises_NoChangedEvents()
        {
            var m = new SettingsModel();
            int count = 0;
            m.Changed += id => count++;
            SettingsFile.Read(SettingsFile.Write(Changed()), m);
            Assert.AreEqual(0, count, "loading is not a pilot's change: nothing to save back");
        }

        static SettingsModel Changed()
        {
            var m = new SettingsModel();
            m.Set(SettingId.Drive, 1);
            m.Set(SettingId.Sway, 4);
            m.Set(SettingId.Vignette, 2);
            return m;
        }
    }
}
