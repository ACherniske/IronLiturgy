using System;
using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The cockpit's start-up and cabin sounds (cockpit finish plan, Task 20, brought forward: owner 2026-12-11, "so if
    /// I need to record the video before we are done it sounds right"): the new clips' shapes, every start-up step
    /// heard, and every source at its part.
    /// </summary>
    public class CockpitAudioTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";

        static float[] Samples(AudioClip clip)
        {
            var s = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(s, 0), "its samples");
            return s;
        }

        static float Rms(float[] s, int from, int count)
        {
            double sum = 0;
            for (int k = from; k < from + count; k++) sum += s[k] * s[k];
            return (float)Math.Sqrt(sum / count);
        }

        static void SeamLikeAnyStep(AudioClip clip)
        {
            float[] s = Samples(clip);
            float mean = 0f;
            for (int k = 1; k < s.Length; k++) mean += Mathf.Abs(s[k] - s[k - 1]) / (s.Length - 1);
            float seam = Mathf.Abs(s[0] - s[s.Length - 1]);
            Assert.LessOrEqual(seam, mean * 3f, $"{clip.name}: the seam's step ({seam:F4}) like any other (mean {mean:F4})");
        }

        // ---- the clips ----

        [Test]
        public void Loops_HaveNoClickAtTheSeam()
        {
            foreach (AudioClip clip in new[] { MechSounds.ApuWhine(), MechSounds.StarterCrank(), MechSounds.DriveRun(),
                                               MechSounds.CrtWhine(), MechSounds.CabinBed() })
            {
                SeamLikeAnyStep(clip);
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void RelayClick_SharpOnset()
        {
            AudioClip clip = MechSounds.RelayClick();
            float[] s = Samples(clip);
            int ms = 44;
            int peak = Enumerable.Range(0, s.Length).OrderByDescending(k => Mathf.Abs(s[k])).First();
            Assert.Less(peak, 3 * ms, "its loudest sample in the first 3 ms");
            Assert.Less(Rms(s, s.Length - 20 * ms, 20 * ms), 0.1f * Rms(s, 0, 10 * ms), "gone by its end");
            Object.DestroyImmediate(clip);
        }

        [Test]
        public void StarterCrank_Chugs()
        {
            // A starter turning a drive over against its compression: the grind swells and drops several times a second.
            AudioClip clip = MechSounds.StarterCrank();
            float[] s = Samples(clip);
            int w = 44 * 20;
            var rms = Enumerable.Range(0, s.Length / w).Select(i => Rms(s, i * w, w)).ToArray();
            Assert.Greater(rms.Max(), 2f * rms.Min(), "its loudness swings with the strokes");
            Object.DestroyImmediate(clip);
        }

        [Test]
        public void CrtWhine_KeptFaint()
        {
            AudioClip clip = MechSounds.CrtWhine();
            Assert.Less(Samples(clip).Max(Mathf.Abs), 0.12f, "the line whine stays faint");
            Object.DestroyImmediate(clip);
        }

        [Test]
        public void OneShots_StartLoudAndDie()
        {
            foreach (AudioClip clip in new[] { MechSounds.DriveCough(), MechSounds.DriveCatch(), MechSounds.CrtThunk() })
            {
                float[] s = Samples(clip);
                int ms = 44;
                Assert.Greater(Rms(s, 0, 200 * ms), 0.05f, clip.name + " is heard");
                Assert.Less(Rms(s, s.Length - 30 * ms, 30 * ms), 0.25f * Rms(s, 0, 200 * ms), clip.name + " dies away");
                Object.DestroyImmediate(clip);
            }
        }

        // ---- the mix: every start-up step heard ----

        static AudioState Cold => new AudioState();

        [Test]
        public void StartupSteps_EachHaveASound()
        {
            var mix = new CockpitAudioMix();
            Assert.AreEqual(AudioCue.None, mix.Update(Cold), "the first look hears nothing (a mech loaded powered clicks nothing)");

            var s = Cold;
            s.Live = true;   // key and BATT: the bus relay, the screens come on
            AudioCue c = mix.Update(s);
            Assert.That(c.HasFlag(AudioCue.RelayOn) && c.HasFlag(AudioCue.CrtOn), "key and BATT: " + c);
            Assert.Greater(mix.Crt, 0f, "the screens whine");

            s.ApuRpm = 0.5f;   // the APU spooling
            mix.Update(s);
            Assert.Greater(mix.Apu, 0f, "the APU heard");
            float pitchHalf = mix.ApuPitch;
            s.ApuRpm = 1f;
            mix.Update(s);
            Assert.Greater(mix.ApuPitch, pitchHalf, "its whine rises with it");

            s.CrankL = true; s.RpmL = 0.4f;   // the left starter
            mix.Update(s);
            Assert.Greater(mix.CrankL, 0f, "the left starter grinds");
            Assert.AreEqual(0f, mix.CrankR, "the right one quiet");

            s.CrankL = false; s.CoughsL = 1;   // cut to IDLE too soon
            Assert.That(mix.Update(s).HasFlag(AudioCue.CoughL), "a cough");

            s.RunL = true; s.RpmL = 0.85f;   // caught
            Assert.That(mix.Update(s).HasFlag(AudioCue.CatchL), "the drive catches");
            Assert.Greater(mix.DriveL, 0f, "and runs");
            Assert.Greater(mix.Bed, 0f, "the cabin rumbles with it");

            s.RunR = true; s.RpmR = 0.85f;
            Assert.That(mix.Update(s).HasFlag(AudioCue.CatchR), "the right drive catches");

            s.Powered = true;   // LEG LOCKS home
            Assert.That(mix.Update(s).HasFlag(AudioCue.LocksFree), "the leg locks let go");
        }

        [Test]
        public void BusDead_AllQuiet_ButSpinningDown()
        {
            var mix = new CockpitAudioMix();
            var s = new AudioState { Live = true, ApuRpm = 1f, RunL = true, RunR = true, RpmL = 1f, RpmR = 1f, Powered = true };
            mix.Update(s);
            s = new AudioState { ApuRpm = 0.6f, RpmL = 0.6f, RpmR = 0.6f };   // the key out: everything winds down
            AudioCue c = mix.Update(s);
            Assert.That(c.HasFlag(AudioCue.RelayOff), "the relay drops out");
            Assert.AreEqual(0f, mix.Crt, "the screens die at once");
            Assert.Greater(mix.Apu, 0f, "the APU heard spinning down");
            Assert.Greater(mix.DriveL, 0f, "the drives heard spinning down");
            s = new AudioState();
            mix.Update(s);
            Assert.AreEqual(0f, mix.Apu + mix.DriveL + mix.DriveR + mix.CrankL + mix.CrankR + mix.Bed + mix.Crt, "all still: silence");
        }

        // ---- the sources at their parts ----

        [Test]
        public void EverySource_AtItsPart()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool listed = scene.IsValid(), opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Transform fit = scene.GetRootGameObjects().First(g => g.name == "Fitting").transform;
                var audio = fit.GetComponent<CockpitAudio>();
                Assert.IsNotNull(audio, "Fitting has a CockpitAudio");
                Vector3 At(Transform t) => fit.InverseTransformPoint(t.position);
                var eye = new Vector3(0f, 3.20f, -0.25f);
                Assert.IsNotNull(audio.ApuAt, "the APU's place");
                Assert.Less(At(audio.ApuAt).z, eye.z - 0.3f, "the APU behind the seat");
                foreach (var (leg, t) in new[] { (-1f, audio.DriveLAt), (1f, audio.DriveRAt) })
                {
                    Assert.IsNotNull(t, "a drive's place");
                    Assert.Less(At(t).y, 2.9f, "the drives below the floor");
                    Assert.AreEqual(Mathf.Sign(leg), Mathf.Sign(At(t).x), "each drive on its own side");
                }
                Assert.Less(Vector3.Distance(audio.RelayAt.position, fit.Find("Panels/Panel_Power").position), 0.15f, "the bus relay at POWER");
                Assert.AreEqual(2, audio.CrtAt.Length, "a whine at each screen");
                foreach (string crt in new[] { "Dash/CRT_Term/Screen", "Dash/CRT_Gun/Screen" })
                    Assert.That(audio.CrtAt.Any(t => t != null && Vector3.Distance(t.position, fit.Find(crt).position) < 0.05f), crt + " heard where it is");
                Assert.IsNotNull(audio.Startup, "it listens to the start-up");
                Assert.AreSame(fit.GetComponent<CockpitStartup>(), audio.Startup, "the cockpit's own start-up");
            }
            finally { if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, !listed); }
        }
    }
}
