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
                .Replace("\"shake\": 100", "\"shake\": 30");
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
