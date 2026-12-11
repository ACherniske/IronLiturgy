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
        [Test]
        public void AnnLt_Test_SweepsEveryNeedleToFull_ThenBackToItsReading()
        {
            // Deferred clean-up (owner 2026-12-09): the layout's "TEST lights every lamp and sweeps every needle".
            _go = new GameObject("Cockpit");   // torn down with all under it
            var face = new GameObject("Gauge");
            face.transform.SetParent(_go.transform);
            var needle = new GameObject("Needle").transform;
            needle.SetParent(face.transform, false);
            var gauge = face.AddComponent<NeedleGauge>();
            gauge.Bind(needle, null, 240f, 0.8f);
            gauge.Target = 0.2f;
            for (int k = 0; k < 300; k++) gauge.Tick(1f / 72f);
            Assert.AreEqual(0.2f, gauge.Reading, 0.01f, "set-up: reading 0.2");
            var sw = new GameObject("ANN_LT").AddComponent<ThreeWaySwitch>();
            sw.transform.SetParent(_go.transform);
            var t = _go.AddComponent<LampTest>();
            t.Bind(sw, _go.transform);   // as the builders bind it: everything under the cockpit

            sw.Set(ThreeWay.Down);
            t.Tick();
            for (int k = 0; k < 300; k++) gauge.Tick(1f / 72f);
            Assert.AreEqual(1f, gauge.Reading, 0.01f, "TEST: the needle swept to full scale");
            Assert.AreEqual(0.2f, gauge.Target, 1e-6f, "its owner's reading kept");
            gauge.Target = 0.3f;   // the owner still writes it
            sw.Set(ThreeWay.Centre);
            t.Tick();
            for (int k = 0; k < 300; k++) gauge.Tick(1f / 72f);
            Assert.AreEqual(0.3f, gauge.Reading, 0.01f, "released: back to the owner's reading");
        }
    }
}
