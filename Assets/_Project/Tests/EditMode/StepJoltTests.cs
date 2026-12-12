using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The sharp layer of the walk: each landing kicks the cabin down and tilts it toward the
    /// foot, and the kick dies away fast. Kicks stack but clamp; a dash adds a steady rumble.
    /// </summary>
    public class StepJoltTests
    {
        const float Dt = 1f / 90f;

        static CabinPose Run(StepJolt j, float seconds, bool rolling = false)
        {
            CabinPose p = default;
            for (int i = 0; i < (int)Mathf.Round(seconds / Dt); i++) p = j.Update(rolling, Dt);
            return p;
        }

        [Test]
        public void Kick_DropsAtOnce_AndTiltsTowardTheFoot()
        {
            var j = new StepJolt();
            j.Kick(Foot.Right, 1f);
            var p = j.Update(false, Dt);
            Assert.AreEqual(0.012f, p.Drop, 0.0012f);
            Assert.Greater(p.Tilt, 0f);

            var k = new StepJolt();
            k.Kick(Foot.Left, 1f);
            Assert.Less(k.Update(false, Dt).Tilt, 0f);
        }

        [Test]
        public void Jolt_Decays_Within_DecaySeconds()
        {
            var j = new StepJolt();
            j.Kick(Foot.Right, 1f);
            var p = Run(j, 0.2f);
            Assert.Less(p.Drop, 0.0006f);
            Assert.Less(Mathf.Abs(p.Tilt), 0.03f);
        }

        [Test]
        public void Kicks_Stack_ButClamp()
        {
            var j = new StepJolt();
            for (int i = 0; i < 5; i++) j.Kick(Foot.Left, 1f);
            var p = j.Update(false, Dt);
            Assert.LessOrEqual(p.Drop, 0.025f + 1e-6f);
            Assert.Greater(p.Drop, 0.012f, "two or more kicks do stack");
        }

        [Test]
        public void Rumble_OnlyWhileRolling_AndSmall()
        {
            var j = new StepJolt();
            float max = 0f;
            for (int i = 0; i < 90; i++)
            {
                float r = Mathf.Abs(j.Update(true, Dt).Rumble);
                Assert.LessOrEqual(r, 0.002f + 1e-6f);
                max = Mathf.Max(max, r);
            }
            Assert.Greater(max, 0.001f);
            Assert.AreEqual(0f, j.Update(false, Dt).Rumble);
        }

        [Test]
        public void ScaleZero_NoMotion()
        {
            var j = new StepJolt { Scale = 0f };
            j.Kick(Foot.Right, 1f);
            var p = j.Update(true, Dt);
            Assert.AreEqual(0f, p.Drop);
            Assert.AreEqual(0f, p.Tilt);
            Assert.AreEqual(0f, p.Rumble);
        }

        [Test]
        public void ZeroDt_ChangesNothing()
        {
            var j = new StepJolt();
            j.Kick(Foot.Right, 1f);
            var a = j.Update(false, Dt);
            var b = j.Update(false, 0f);
            var c = j.Update(false, 0f);
            Assert.AreEqual(b.Drop, c.Drop);
            Assert.AreEqual(b.Tilt, c.Tilt);
            Assert.Greater(b.Drop, 0.5f * a.Drop, "a paused frame does not decay the jolt");
        }
    }
}
