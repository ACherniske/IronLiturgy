using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K2, the three-position toggle (plan 2026-11-29 control kit, Task 4): the flick rule steps one
    /// position per pass (down, centre, up; along + = up), never jumps over centre, and a
    /// spring-centre switch drops back to centre when the finger leaves. Then the component on a lever
    /// with fake fingertips.
    /// </summary>
    public class KitThreeWayTests
    {
        const float T = 0.015f;

        [Test]
        public void ThreeWay_FlickUpFromCentre_GoesUp()
        {
            var r = new ThreeWayFlick(ThreeWay.Centre);
            Assert.AreEqual(FlickResult.Touched, r.Step(true, 0f));
            Assert.AreEqual(FlickResult.None, r.Step(true, 0.010f));
            Assert.AreEqual(0.010f / T, r.Follow01, 1e-4f, "follows the finger");
            Assert.AreEqual(1, r.FollowSign, "toward up");
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, 0.016f));
            Assert.AreEqual(ThreeWay.Up, r.State);

            var d = new ThreeWayFlick(ThreeWay.Centre);
            d.Step(true, 0f);
            Assert.AreEqual(FlickResult.Flipped, d.Step(true, -0.016f), "and down from centre");
            Assert.AreEqual(ThreeWay.Down, d.State);
        }

        [Test]
        public void ThreeWay_FlickUpFromDown_StopsAtCentre()
        {
            var r = new ThreeWayFlick(ThreeWay.Down);
            r.Step(true, -0.02f);
            int flips = 0;
            for (float a = -0.02f; a <= 0.05f; a += 0.002f)
            {
                if (r.Step(true, a) == FlickResult.Flipped) flips++;
            }

            Assert.AreEqual(1, flips, "one step per pass");
            Assert.AreEqual(ThreeWay.Centre, r.State, "stops at centre");
        }

        [Test]
        public void ThreeWay_FastFlick_MovesOneStep()
        {
            // 3 cm in one frame, entering at the zone's face: one change, not zero, not two.
            var r = new ThreeWayFlick(ThreeWay.Down);
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, 0.015f, -0.015f));
            Assert.AreEqual(ThreeWay.Centre, r.State, "not over centre to up");
            Assert.AreEqual(FlickResult.None, r.Step(true, 0.016f));
            Assert.AreEqual(ThreeWay.Centre, r.State);
        }

        [Test]
        public void ThreeWay_SpringCentre_ReturnsOnRelease()
        {
            var r = new ThreeWayFlick(ThreeWay.Centre, springCentre: true);
            r.Step(true, 0f);
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, 0.02f));
            Assert.AreEqual(ThreeWay.Up, r.State, "held up while the finger stays");
            Assert.AreEqual(FlickResult.None, r.Step(true, 0.021f));
            Assert.AreEqual(ThreeWay.Up, r.State);
            Assert.AreEqual(FlickResult.Flipped, r.Step(false, 0f), "the finger leaves: it springs back");
            Assert.AreEqual(ThreeWay.Centre, r.State);
            Assert.AreEqual(FlickResult.None, r.Step(false, 0f), "once");

            var latch = new ThreeWayFlick(ThreeWay.Centre);
            latch.Step(true, 0f);
            latch.Step(true, 0.02f);
            latch.Step(false, 0f);
            Assert.AreEqual(ThreeWay.Up, latch.State, "a plain three-way stays where it was put");
        }

        [Test]
        public void ThreeWay_OnePerPass()
        {
            var r = new ThreeWayFlick(ThreeWay.Centre);
            r.Step(true, 0f);
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, 0.02f));
            // Still in the zone: pulling back down the whole way does nothing.
            for (float a = 0.02f; a >= -0.04f; a -= 0.002f)
            {
                Assert.AreEqual(FlickResult.None, r.Step(true, a));
            }

            Assert.AreEqual(ThreeWay.Up, r.State);
            r.Step(false, 0f);
            r.Step(true, 0f);
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, -0.02f), "a new pass flicks again");
            Assert.AreEqual(ThreeWay.Centre, r.State);
            r.Set(ThreeWay.Down);
            Assert.AreEqual(FlickResult.None, r.Step(true, 0.05f), "after Set the finger has to leave first");
            Assert.AreEqual(ThreeWay.Down, r.State);
        }

        [Test]
        public void Kit_Toggle3_IsAThreeWayOnTheToggleBat()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_Toggle3.prefab");
            Assert.IsNotNull(prefab, "Kit_Toggle3.prefab exists");
            var sw = prefab.GetComponent<ThreeWaySwitch>();
            Assert.IsNotNull(sw, "a ThreeWaySwitch on the root");
            Assert.IsNull(prefab.GetComponent<PokeSwitch>(), "not also a two-way switch");
            var so = new UnityEditor.SerializedObject(sw);
            var lever = (Transform)so.FindProperty("lever").objectReferenceValue;
            Assert.AreEqual("Bat", lever.name);
            Assert.AreEqual((int)ThreeWay.Centre, so.FindProperty("start").intValue, "starts at centre");
            Assert.That(Quaternion.Angle(lever.localRotation, Quaternion.identity), Is.LessThan(0.01f), "bat authored upright (centre)");
            Assert.AreEqual(25f, so.FindProperty("downAngle").floatValue, 1e-3f, "down toward the label, as the toggle's off");
            Assert.AreEqual(-25f, so.FindProperty("upAngle").floatValue, 1e-3f, "up away from it, as the toggle's on");
            float tipY = lever.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
            Assert.That(Vector3.Distance(so.FindProperty("zoneCentre").vector3Value, new Vector3(0f, tipY, 0f)), Is.LessThan(0.003f), "zone at the tip");
            Assert.IsNotNull(prefab.GetComponent<KitPart>(), "seeded wear");
            Assert.AreEqual("MODE", prefab.GetComponentInChildren<TMPro.TextMeshPro>(true).text);
            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), "no colliders");
        }

        // ---- the component ----------------------------------------------------------------------

        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
        public void ThreeWaySwitch_TwoFlicksUp_FromDown_ReachUp()
        {
            var root = new GameObject("ThreeWayTest");
            try
            {
                var tip = new GameObject("Tip").transform;
                var away = new GameObject("Away").transform;
                tip.SetParent(root.transform, false);
                away.SetParent(root.transform, false);
                away.localPosition = new Vector3(0f, 5f, 0f);
                tip.position = away.position;
                var tips = root.AddComponent<Fingertips>();
                tips.Bind(away, tip, _ => false);

                var sw = new GameObject("Switch");
                sw.transform.SetParent(root.transform, false);
                sw.transform.localPosition = new Vector3(0.3f, 1f, 0.2f);
                Transform lever = new GameObject("Bat").transform;
                lever.SetParent(sw.transform, false);
                const float Down = 25f, Up = -25f;
                lever.localRotation = Quaternion.Euler(Down, 0f, 0f);
                var s = sw.AddComponent<ThreeWaySwitch>();
                void Field(string name, object value) => typeof(ThreeWaySwitch).GetField(name, F).SetValue(s, value);
                Field("lever", lever);
                Field("downAngle", Down);
                Field("upAngle", Up);
                Field("start", ThreeWay.Down);
                Field("fingertips", tips);
                Field("zoneCentre", new Vector3(0f, 0.022f, 0f));
                Field("zoneSize", new Vector3(0.03f, 0.03f, 0.03f));
                int changes = 0;
                ThreeWay last = ThreeWay.Down;
                s.onChanged.AddListener(v => { changes++; last = v; });

                // Up is the way the bat's tip swings from down toward up: -Z in the lever's frame here.
                Vector3 TipAt(float angle, float along) =>
                    sw.transform.TransformPoint(Quaternion.Euler(angle, 0f, 0f) * new Vector3(0f, 0.022f, -along));

                void Flick(float angle)
                {
                    tip.position = away.position;
                    s.Tick(1f / 72f);
                    for (float a = -0.012f; a <= 0.012f; a += 0.003f)
                    {
                        tip.position = TipAt(angle, a);
                        s.Tick(1f / 72f);
                    }
                }

                Flick(Down);
                Assert.AreEqual(ThreeWay.Centre, s.State, "first flick: centre");
                Assert.AreEqual(0f, Quaternion.Angle(lever.localRotation, Quaternion.identity), 0.5f, "bat upright at centre");
                Flick(0f);
                Assert.AreEqual(ThreeWay.Up, s.State, "second flick: up");
                Assert.AreEqual(2, changes, "two changes");
                Assert.AreEqual(ThreeWay.Up, last);
                Flick(Up);
                Assert.AreEqual(ThreeWay.Up, s.State, "no further up");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
