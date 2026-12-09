using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The round counter and the standby attitude ball (overhead panels plan, Task 6). The kit's part
    /// frame: +Y out of the face, up the face is -Z (Blender +Y), so screen right is -X.
    /// Counter: three wheels on an axle along X; counting up rolls the digits up the window, 36 degrees
    /// a digit, 10 digits a second. Ball: sky up the face at rest; pitch up tilts the sky toward the
    /// viewer, a roll right turns it counterclockwise as seen (toward +X).
    /// </summary>
    public class KitDisplayTests
    {
        const float Dt = 1f / 72f;
        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        // ---- the counter -----------------------------------------------------------------------

        RoundCounter Counter(out Transform[] wheels)
        {
            _root = new GameObject("Counter");
            wheels = new Transform[3];
            string[] names = { "Hundreds", "Tens", "Units" };
            for (int i = 0; i < 3; i++)
            {
                wheels[i] = new GameObject(names[i]).transform;
                wheels[i].SetParent(_root.transform, false);
                wheels[i].localPosition = new Vector3((1 - i) * 0.008f, 0f, 0f);
                wheels[i].localRotation = Quaternion.Euler(0f, 0f, 5f);   // a rest that isn't identity
            }

            var c = _root.AddComponent<RoundCounter>();
            c.Bind(wheels[0], wheels[1], wheels[2]);
            return c;
        }

        /// <summary>How far a wheel has rolled from its rest, degrees 0..360: + rolls the window's digit up the face (-Z).</summary>
        static float Rolled(Transform wheel)
        {
            Quaternion rest = Quaternion.Euler(0f, 0f, 5f);
            Vector3 v = wheel.localRotation * Quaternion.Inverse(rest) * Vector3.up;
            Assert.AreEqual(0f, v.x, 1e-4f, wheel.name + " turns about the axle only");
            return Mathf.Repeat(Mathf.Atan2(-v.z, v.y) * Mathf.Rad2Deg, 360f);
        }

        static void AssertRolled(float expected, Transform wheel, string what)
        {
            float got = Rolled(wheel);
            float off = Mathf.Abs(Mathf.DeltaAngle(expected, got));
            Assert.That(off, Is.LessThan(0.05f), what + ": expected " + expected + " deg, got " + got);
        }

        static void Run(RoundCounter c, float seconds)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int k = 0; k < n; k++) c.Tick(Dt);
        }

        [Test]
        public void Counter_RollsToTheValue_EachWheel36DegPerDigit()
        {
            var c = Counter(out Transform[] w);
            Assert.AreEqual(0, c.Shown);
            for (int i = 0; i < 3; i++) AssertRolled(0f, w[i], w[i].name + " at rest");

            c.Show(274);
            Assert.AreEqual(274, c.Shown);
            c.Tick(0.1f);
            AssertRolled(36f, w[2], "0.1 s: one digit (10 digits/s)");
            AssertRolled(36f, w[1], "tens on its way, as fast");
            AssertRolled(36f, w[0], "hundreds: 0 -> 1 in 0.1 s");
            Run(c, 1f);
            AssertRolled(72f, w[0], "2");
            AssertRolled(252f, w[1], "7");
            AssertRolled(144f, w[2], "4");

            c.Show(273);   // one round spent: the units roll back down one digit, nothing else moves
            c.Tick(0.05f);
            AssertRolled(126f, w[2], "half way back to 3");
            AssertRolled(252f, w[1], "tens still");
            Run(c, 0.2f);
            AssertRolled(108f, w[2], "3");

            c.Show(269);   // counting down through the tens: units 3 -> 9 the down way (4 digits), tens 7 -> 6
            c.Tick(0.2f);
            AssertRolled(36f, w[2], "two digits down: 1");
            Run(c, 0.5f);
            AssertRolled(324f, w[2], "9, reached by rolling down");
            AssertRolled(216f, w[1], "6");
            AssertRolled(72f, w[0], "2");

            c.Show(271);   // counting up: 9 -> 1 the up way (2 digits), tens 6 -> 7
            c.Tick(0.1f);
            AssertRolled(0f, w[2], "one digit up: 0");
        }

        [Test]
        public void Counter_Clamps()
        {
            var c = Counter(out Transform[] w);
            c.Show(1200);
            Assert.AreEqual(999, c.Shown);
            Run(c, 2f);
            for (int i = 0; i < 3; i++) AssertRolled(324f, w[i], w[i].name + " at 9");
            c.Show(-5);
            Assert.AreEqual(0, c.Shown);
            Run(c, 2f);
            for (int i = 0; i < 3; i++) AssertRolled(0f, w[i], w[i].name + " at 0");
        }

        [Test]
        public void Counter_PausedFrame_MovesNothing()
        {
            var c = Counter(out Transform[] w);
            c.Show(5);
            c.Tick(0f);
            AssertRolled(0f, w[2], "dt 0");
        }

        // ---- the ball --------------------------------------------------------------------------

        AttitudeBall Ball(out Transform ball)
        {
            _root = new GameObject("Attitude");
            ball = new GameObject("Ball").transform;
            ball.SetParent(_root.transform, false);
            ball.localRotation = Quaternion.Euler(0f, 30f, 0f);   // a rest that isn't identity
            var a = _root.AddComponent<AttitudeBall>();
            a.Bind(ball);
            return a;
        }

        /// <summary>The ball's sky pole (up the face, -Z, at rest) in the part's frame.</summary>
        static Vector3 Sky(Transform ball) => ball.localRotation * Quaternion.Inverse(Quaternion.Euler(0f, 30f, 0f)) * Vector3.back;

        static void AssertDir(Vector3 expected, Vector3 got, string what)
        {
            Assert.That(Vector3.Angle(expected, got), Is.LessThan(0.05f), what + ": expected " + expected.ToString("F4") + ", got " + got.ToString("F4"));
        }

        [Test]
        public void Ball_Set_TurnsTheBall_PitchClamped()
        {
            var a = Ball(out Transform ball);
            AssertDir(Vector3.back, Sky(ball), "level: the sky straight up the face");

            a.Set(20f, 0f);
            Assert.AreEqual(20f, a.Pitch, 1e-4f);
            float s = Mathf.Sin(20f * Mathf.Deg2Rad), k = Mathf.Cos(20f * Mathf.Deg2Rad);
            AssertDir(new Vector3(0f, s, -k), Sky(ball), "nose up 20: the sky tilts toward the viewer, the horizon drops");

            a.Set(0f, 30f);
            AssertDir(new Vector3(Mathf.Sin(30f * Mathf.Deg2Rad), 0f, -Mathf.Cos(30f * Mathf.Deg2Rad)), Sky(ball),
                "right bank 30: the sky turns counterclockwise as seen (+X is screen left)");

            a.Set(20f, 30f);
            Vector3 both = Quaternion.AngleAxis(-30f, Vector3.up) * new Vector3(0f, s, -k);
            AssertDir(both, Sky(ball), "pitch first, then the bank about the face's normal");

            a.Set(90f, 0f);
            Assert.AreEqual(60f, a.Pitch, 1e-4f, "pitch clamped to +60");
            AssertDir(new Vector3(0f, Mathf.Sin(60f * Mathf.Deg2Rad), -Mathf.Cos(60f * Mathf.Deg2Rad)), Sky(ball), "shown at 60");
            a.Set(-75f, 0f);
            Assert.AreEqual(-60f, a.Pitch, 1e-4f, "and -60");

            a.Set(0f, 200f);
            Assert.AreEqual(-160f, a.Roll, 1e-4f, "roll wraps to -180..180");
        }

        // ---- both ------------------------------------------------------------------------------

        [Test]
        public void Tick_NoGarbage()
        {
            var c = Counter(out _);
            GameObject counterRoot = _root;
            var a = Ball(out _);

            void Go()
            {
                for (int v = 120; v > 100; v--) { c.Show(v); c.Tick(Dt); c.Tick(Dt); }
                for (int k = 0; k < 20; k++) { a.Set(k * 2f, k * 7f - 50f); }
            }

            try
            {
                Go();
                Go();
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                Go();
                long after = System.GC.GetAllocatedBytesForCurrentThread();
                Assert.AreEqual(0, after - before, "counting down, the ball turning: no garbage");
            }
            finally
            {
                Object.DestroyImmediate(counterRoot);
            }
        }

        // ---- the prefabs -----------------------------------------------------------------------

        static void AssertKitRules(GameObject go, int tileIndex, string what)
        {
            const float Tile = 1f / 8f;
            Assert.IsNotNull(go.GetComponent<KitPart>(), what + ": a KitPart");
            Assert.IsNotNull(go.GetComponent<PanelMount>(), what + ": a PanelMount");
            Assert.AreEqual(0, go.GetComponentsInChildren<Collider>(true).Length, what + ": an output, nothing to grab");
            int tris = 0;
            float x0 = (tileIndex % 8) * Tile, y0 = (tileIndex / 8) * Tile;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf.sharedMesh;
                tris += m.triangles.Length / 3;
                foreach (Vector2 p in m.uv)
                {
                    Assert.That(p.x, Is.InRange(x0 - 1e-4f, x0 + Tile + 1e-4f), mf.name + " UV in tile " + tileIndex);
                    Assert.That(p.y, Is.InRange(y0 - 1e-4f, y0 + Tile + 1e-4f), mf.name + " UV in tile " + tileIndex);
                }
            }

            Assert.That(tris, Is.LessThan(2000), what + ": under 2,000 triangles");
        }

        [Test]
        public void Parts_KitRules()
        {
            const string CounterPath = "Assets/_Project/Prefabs/ControlKit/Kit_Counter.prefab";
            const string BallPath = "Assets/_Project/Prefabs/ControlKit/Kit_Attitude.prefab";

            var cp = AssetDatabase.LoadAssetAtPath<GameObject>(CounterPath);
            Assert.IsNotNull(cp, CounterPath + " exists");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(cp);
            try
            {
                AssertKitRules(go, 23, "counter");
                var c = go.GetComponent<RoundCounter>();
                Assert.IsNotNull(c, "a RoundCounter");
                var so = new SerializedObject(c);
                Assert.AreEqual(go.transform.Find("KitCounter/Hundreds"), so.FindProperty("hundreds").objectReferenceValue, "hundreds bound");
                Assert.AreEqual(go.transform.Find("KitCounter/Tens"), so.FindProperty("tens").objectReferenceValue, "tens bound");
                Assert.AreEqual(go.transform.Find("KitCounter/Units"), so.FindProperty("units").objectReferenceValue, "units bound");
                Assert.IsNotNull(so.FindProperty("units").objectReferenceValue, "the units wheel exists");
                Bounds plate = go.transform.Find("KitCounter/Base").GetComponent<MeshFilter>().sharedMesh.bounds;
                Assert.AreEqual(0.040f, plate.size.x, 0.0005f, "40 mm wide");
                Assert.AreEqual(0.024f, plate.size.z, 0.0005f, "24 mm tall");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }

            var bp = AssetDatabase.LoadAssetAtPath<GameObject>(BallPath);
            Assert.IsNotNull(bp, BallPath + " exists");
            go = (GameObject)PrefabUtility.InstantiatePrefab(bp);
            try
            {
                AssertKitRules(go, 24, "attitude");
                var a = go.GetComponent<AttitudeBall>();
                Assert.IsNotNull(a, "an AttitudeBall");
                Transform ball = go.transform.Find("KitAttitude/Ball");
                Assert.IsNotNull(ball, "the ball");
                Assert.AreEqual(ball, new SerializedObject(a).FindProperty("ball").objectReferenceValue, "bound to its ball");
                Bounds plate = go.transform.Find("KitAttitude/Bezel").GetComponent<MeshFilter>().sharedMesh.bounds;
                Assert.AreEqual(0.046f, plate.size.x, 0.0005f, "46 mm wide");
                Assert.AreEqual(0.052f, plate.size.z, 0.0005f, "52 mm tall");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
