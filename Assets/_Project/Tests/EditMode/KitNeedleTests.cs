using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K12, the needle gauge (plan 2026-11-29 control kit, Task 10): the needle's spring (critically
    /// damped, stopped at the dial's ends), then the gauge pointing its needle, then the prefab.
    /// </summary>
    public class KitNeedleTests
    {
        const float Dt = 1f / 72f;

        [Test]
        public void Needle_ReachesTarget_WithoutPassingTheStop()
        {
            var n = new NeedleSpring();
            float most = 0f;
            for (int i = 0; i < 72; i++) most = Mathf.Max(most, n.Tick(0.6f, Dt));
            Assert.AreEqual(0.6f, n.Value, 0.005f, "there within a second");
            Assert.That(most, Is.LessThan(0.605f), "no swing past it");

            n = new NeedleSpring();
            most = 0f;
            for (int i = 0; i < 144; i++) most = Mathf.Max(most, n.Tick(1f, Dt));
            Assert.That(most, Is.LessThanOrEqualTo(1f), "never past the stop");
            Assert.AreEqual(1f, n.Value, 0.005f);
        }

        [Test]
        public void Needle_ZeroDt_ChangesNothing()
        {
            var n = new NeedleSpring();
            for (int i = 0; i < 5; i++) n.Tick(0.8f, Dt);
            float v = n.Value;
            Assert.AreEqual(v, n.Tick(0.8f, 0f), "a paused frame moves nothing");
            Assert.AreEqual(v, n.Tick(0.1f, -1f));
            Assert.IsFalse(float.IsNaN(n.Tick(0.8f, Dt)));
            Assert.That(n.Value, Is.GreaterThan(v), "and it carries on after");
        }

        [Test]
        public void Needle_TargetBeyondMax_ClampsAtMax()
        {
            var n = new NeedleSpring();
            for (int i = 0; i < 144; i++)
                Assert.That(n.Tick(1.5f, Dt), Is.LessThanOrEqualTo(1f), "frame " + i);
            Assert.AreEqual(1f, n.Value, 1e-5f, "pinned on the stop");
            n.Tick(0.5f, Dt);
            Assert.That(n.Value, Is.LessThan(1f), "off the stop at once: no speed stored up against it");
            for (int i = 0; i < 144; i++) Assert.That(n.Tick(-0.5f, Dt), Is.GreaterThanOrEqualTo(0f));
            Assert.AreEqual(0f, n.Value, 1e-5f, "and the bottom stop");
        }

        [Test]
        public void Needle_BadSettings_Throw()
        {
            Assert.Throws<System.ArgumentException>(() => new NeedleSpring(stiffness: 0f));
            Assert.Throws<System.ArgumentException>(() => new NeedleSpring(damping: -1f));
            Assert.Throws<System.ArgumentException>(() => new NeedleSpring(min: 1f, max: 1f));
        }

        // ---- the gauge -------------------------------------------------------------------------

        [Test]
        public void Gauge_PointsTheNeedleAtTheTarget()
        {
            var root = new GameObject("GaugeTest");
            try
            {
                root.transform.rotation = Quaternion.Euler(-30f, 180f, 0f);
                var needle = new GameObject("Needle").transform;
                needle.SetParent(root.transform, false);
                var mark = new GameObject("Mark").transform;
                mark.SetParent(root.transform, false);
                var gauge = root.AddComponent<NeedleGauge>();
                gauge.Bind(needle, mark, 240f, 0.8f);
                Assert.AreEqual(-120f, Mathf.DeltaAngle(0f, needle.localEulerAngles.y), 1e-3f, "at 0: the left end of a 240 deg sweep");
                Assert.AreEqual(72f, Mathf.DeltaAngle(0f, mark.localEulerAngles.y), 1e-3f, "the white mark at 0.8");
                gauge.Target = 0.75f;
                for (int i = 0; i < 144; i++) gauge.Tick(Dt);
                Assert.AreEqual(60f, Mathf.DeltaAngle(0f, needle.localEulerAngles.y), 1f, "at 0.75: 60 deg clockwise of straight up");
                gauge.Target = 3f;
                for (int i = 0; i < 144; i++) gauge.Tick(Dt);
                Assert.AreEqual(120f, Mathf.DeltaAngle(0f, needle.localEulerAngles.y), 1e-3f, "on the stop");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ---- the prefab ------------------------------------------------------------------------

        [Test]
        public void Kit_Gauge_NeedleOnItsSpindle_UnderGlass()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_Gauge.prefab");
            Assert.IsNotNull(prefab, "Kit_Gauge.prefab exists");
            var gauge = prefab.GetComponent<NeedleGauge>();
            Assert.IsNotNull(gauge);
            var so = new UnityEditor.SerializedObject(gauge);
            var needle = (Transform)so.FindProperty("needle").objectReferenceValue;
            Assert.AreEqual("Needle", needle.name);
            Assert.AreEqual(240f, so.FindProperty("sweepDegrees").floatValue, 1e-3f);
            Transform glass = needle.parent.Find("Glass");
            Assert.IsNotNull(glass, "a glass cover");
            Assert.AreEqual("Kit_Glass", glass.GetComponent<Renderer>().sharedMaterial.name);
            Assert.That(glass.GetComponent<Renderer>().sharedMaterial.renderQueue, Is.GreaterThanOrEqualTo(3000), "drawn see-through");
            Assert.That(glass.position.y, Is.GreaterThan(needle.position.y), "over the needle");
            Assert.IsNull(prefab.GetComponentInChildren<Collider>(), "an output: nothing to grab");
        }
    }
}
