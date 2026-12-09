using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// ANN LT (look gate 2, owner 2026-12-09: "Ann lt doesnt work"): TEST lights every lamp and springs back to
    /// BRT; DIM turns every lamp down; BRT is as the lamps are.
    /// </summary>
    public class LampTestTests
    {
        GameObject _go;

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        [Test]
        public void Flick_SpringFromDownOnly_UpStays()
        {
            var f = new ThreeWayFlick(ThreeWay.Down, springDownOnly: true);
            Assert.IsTrue(f.Release(), "down springs back");
            Assert.AreEqual(ThreeWay.Centre, f.State);
            f.Set(ThreeWay.Up);
            Assert.IsFalse(f.Release(), "up stays");
            Assert.AreEqual(ThreeWay.Up, f.State);
        }

        KitLamp Lamp(out MeshRenderer r)
        {
            _go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(_go.GetComponent<Collider>());
            r = _go.GetComponent<MeshRenderer>();
            var lamp = _go.AddComponent<KitLamp>();
            lamp.Bind(r, -1, new Color(1f, 0.5f, 0.1f), 2f);
            return lamp;
        }

        static float Red(Renderer r)
        {
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            return mpb.GetColor("_EmissionColor").r;
        }

        [Test]
        public void Lamp_Test_LightsAnOffLamp_Dim_TurnsItDown()
        {
            KitLamp lamp = Lamp(out MeshRenderer r);
            lamp.Mode = LampMode.Off;
            lamp.Test = true;
            lamp.Tick(0f);
            Assert.AreEqual(2f, Red(r), 1e-5f, "tested: full");
            lamp.Test = false;
            lamp.Mode = LampMode.On;
            lamp.Brightness = 0.4f;
            lamp.Tick(0f);
            Assert.AreEqual(0.8f, Red(r), 1e-5f, "dimmed");
        }

        [Test]
        public void AnnLt_TestDimBright_DriveEveryLamp()
        {
            KitLamp lamp = Lamp(out MeshRenderer r);
            var sw = new GameObject("ANN_LT").AddComponent<ThreeWaySwitch>();
            sw.transform.SetParent(_go.transform);
            var t = _go.AddComponent<LampTest>();
            t.Bind(sw, new[] { lamp });

            sw.Set(ThreeWay.Down);
            t.Tick();
            Assert.IsTrue(lamp.Test, "TEST");
            sw.Set(ThreeWay.Up);
            t.Tick();
            Assert.IsFalse(lamp.Test);
            Assert.AreEqual(LampTest.Dim, lamp.Brightness, 1e-6f, "DIM");
            sw.Set(ThreeWay.Centre);
            t.Tick();
            Assert.AreEqual(1f, lamp.Brightness, 1e-6f, "BRT");
        }
    }
}
