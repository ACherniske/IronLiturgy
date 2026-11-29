using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>The hanging chain's damped spring: a kick swings it and it settles; a long frame stays stable.</summary>
    public class PendulumTests
    {
        const float Dt = 1f / 90f;

        [Test]
        public void Kick_Swings_ThenSettles()
        {
            var p = new Pendulum();
            p.Kick(2f);
            float peak = 0f;
            for (int i = 0; i < 45; i++) peak = Mathf.Max(peak, Mathf.Abs(p.Update(Dt)));
            Assert.Greater(peak, 0.05f, "swings within 0.5 s");

            for (int i = 45; i < 450; i++) p.Update(Dt);
            float late = 0f;
            for (int i = 0; i < 90; i++) late = Mathf.Max(late, Mathf.Abs(p.Update(Dt)));
            Assert.Less(late, 0.01f, "settled after 5 s");
        }

        [Test]
        public void LargeDt_StaysStable()
        {
            // Ten half-second frames (a hitch, a breakpoint): sub-steps keep the spring stable.
            var p = new Pendulum();
            p.Kick(2f);
            for (int i = 0; i < 10; i++)
            {
                float a = p.Update(0.5f);
                Assert.IsFalse(float.IsNaN(a), "NaN");
                Assert.Less(Mathf.Abs(a), 1f, $"frame {i}");
            }
        }
    }
}
