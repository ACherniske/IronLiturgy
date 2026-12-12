using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K11, the lamp (plan 2026-11-29 control kit, Task 5): On 1, Off 0, Dim 0.3, Blink a quarter second
    /// on and a quarter off; KitLamp writes that level into its lens's emission through one cached
    /// MaterialPropertyBlock, without garbage after the first frame.
    /// </summary>
    public class KitLampTests
    {
        [Test]
        public void Lamp_Blink_IsHalfSecondPeriod()
        {
            var l = new LampRule { Mode = LampMode.Blink };
            Assert.AreEqual(1f, l.Level(0.1f), "on for the first quarter second");
            Assert.AreEqual(0f, l.Level(0.3f), "off for the second");
            Assert.AreEqual(1f, l.Level(0.6f), "half-second period");
            Assert.AreEqual(0f, l.Level(0.8f));
            Assert.AreEqual(1f, l.Level(10.05f));
        }

        [Test]
        public void Lamp_Dim_IsThirty()
        {
            var l = new LampRule { Mode = LampMode.Dim };
            Assert.AreEqual(0.3f, l.Level(0f), 1e-6f);
            l.Mode = LampMode.On;
            Assert.AreEqual(1f, l.Level(3.3f));
            l.Mode = LampMode.Off;
            Assert.AreEqual(0f, l.Level(3.3f));
        }

        static KitLamp MakeLamp(out MeshRenderer r)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            r = go.GetComponent<MeshRenderer>();
            var lamp = go.AddComponent<KitLamp>();
            lamp.Bind(r, -1, new Color(1f, 0.5f, 0.1f), 2f);
            return lamp;
        }

        [Test]
        public void KitLamp_WritesEmission_ByMode()
        {
            KitLamp lamp = MakeLamp(out MeshRenderer r);
            try
            {
                var mpb = new MaterialPropertyBlock();
                lamp.Mode = LampMode.On;
                lamp.Tick(0f);
                r.GetPropertyBlock(mpb);
                Color on = mpb.GetColor("_EmissionColor");
                Assert.AreEqual(2f, on.r, 1e-5f, "colour x intensity");
                Assert.AreEqual(1f, on.g, 1e-5f);
                Assert.AreEqual(0.2f, on.b, 1e-5f);
                lamp.Mode = LampMode.Dim;
                lamp.Tick(0f);
                r.GetPropertyBlock(mpb);
                Assert.AreEqual(0.6f, mpb.GetColor("_EmissionColor").r, 1e-5f, "dim: 30 %");
                lamp.Mode = LampMode.Off;
                lamp.Tick(0f);
                r.GetPropertyBlock(mpb);
                Color off = mpb.GetColor("_EmissionColor");
                Assert.AreEqual(0f, off.r + off.g + off.b, 1e-6f, "off: dark");
            }
            finally
            {
                Object.DestroyImmediate(lamp.gameObject);
            }
        }

        [Test]
        public void KitLamp_NoGC_AfterFirstFrame()
        {
            KitLamp lamp = MakeLamp(out _);
            try
            {
                lamp.Mode = LampMode.Blink;
                lamp.Tick(0f);
                // GC.GetAllocatedBytesForCurrentThread reads 0 under Unity's Mono (seen: its positive
                // control failed), so as FlickRuleTests: the profiler's "GC Allocated In Frame", a
                // 1 KB positive control, the least of three windows.
                using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
                {
                    long start = gc.CurrentValue;
                    var control = new byte[1024];
                    Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                    System.GC.KeepAlive(control);
                    long least = long.MaxValue;
                    for (int window = 0; window < 3; window++)
                    {
                        long before = gc.CurrentValue;
                        for (int i = 0; i < 100; i++) lamp.Tick(i * 0.05f);
                        least = System.Math.Min(least, gc.CurrentValue - before);
                    }

                    Assert.AreEqual(0, least, "bytes allocated by 100 ticks (least of 3 windows)");
                }
            }
            finally
            {
                Object.DestroyImmediate(lamp.gameObject);
            }
        }
    }
}
