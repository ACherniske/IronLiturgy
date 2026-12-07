using System.Collections.Generic;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The live wires on PilotChair.prefab (pilot chair plan 2026-12-06, Task 4b; owner ruling
    /// 2026-12-07: all twelve, the hose ribbed, plain Wire_ materials): per side a ribbed hose and five
    /// thin wires, each from its port in the plate's front edge to its port on the P-clip's inboard face
    /// (Task 4d, owner 2026-12-07: the clip looks inboard, so each wire leaves the plate forward, turns once
    /// and hangs across in its own slice), its length slack x the in-pose span between the two leads
    /// (chair_space.WIRES, CLIP's bends, wire_length), not measured from the anchors at run time. Each
    /// side's six are stepped as one LiveLoom (Task 4c: they touch, never pass through). At rest no wire's
    /// centre is under the thigh line, they follow the plates through the fold, and all twelve stay under
    /// the triangle budget.
    /// </summary>
    public class LiveWireTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Cockpit/PilotChair.prefab";
        const float Dt = 1f / 72f;
        const int MaxTris = 4500;
        // 2026-12-07 (owner: "whatever you suggest"): 14 hanging segments on a thin wire, 12 on the hose.
        static int Segments(int i) => i == 0 ? 12 : 14;

        // chair_space.WIRES: name, radius, slack, bend (out of the plate's port); CLIP["bend"]: out of the clip's.
        static readonly (string name, float radius, float slack, float bend)[] Wires =
        {
            ("Hose", 0.0060f, 1.096f, 0.010f), ("Red", 0.0018f, 1.051f, 0.0185f), ("Ochre", 0.0018f, 1.049f, 0.0232f),
            ("Black", 0.0015f, 1.041f, 0.0276f), ("Bone", 0.0015f, 1.039f, 0.0317f), ("Verdigris", 0.0015f, 1.034f, 0.0358f),
        };

        // Task 4d (owner, 2026-12-07: "red and black again but also purple, blue"): each side's colours in
        // port order (chair_space.WIRE_COLOURS); the fixed loom on its hinge wears the same ones.
        static readonly Dictionary<string, string[]> Colours = new Dictionary<string, string[]>
        {
            ["L"] = new[] { "Hose", "Red", "Ochre", "Black", "Bone", "Verdigris" },
            ["R"] = new[] { "Hose", "Black", "Purple", "Red", "Blue", "Grey" },
        };

        static float ClipBend(int i) => i == 0 ? 0.010f : 0.006f;

        // The way the clip's ports look: inboard (the right side's to -x).
        static Vector3 Inboard(string side) => side == "L" ? Vector3.right : Vector3.left;

        static readonly string[] Sides = { "L", "R" };

        // chair_space THIGH, SEAT_TOP_U, LEG_X: the large pilot's thigh top, over each leg's x range.
        const float HipZ = -0.45f, KneeZ = 0.40f, ThickAtHip = 0.175f, TopAtKnee = 2.75f, SeatTop = 2.40f;
        const float LegIn = 0.065f, LegOut = 0.24f;

        static float ThighTop(float z)
        {
            z = Mathf.Clamp(z, HipZ, KneeZ);
            float y0 = SeatTop + ThickAtHip;
            return y0 + (TopAtKnee - y0) * (z - HipZ) / (KneeZ - HipZ);
        }

        static bool OverLeg(float x) => Mathf.Abs(x) >= LegIn && Mathf.Abs(x) <= LegOut;

        GameObject _chair;
        ChairFold _fold;

        [SetUp]
        public void SetUp()
        {
            _chair = PrefabUtility.LoadPrefabContents(PrefabPath);
            _fold = _chair.GetComponent<ChairFold>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var w in _chair.GetComponentsInChildren<LiveWire>(true)) w.Release();
            PrefabUtility.UnloadPrefabContents(_chair);
        }

        LiveWire Wire(int i, string side)
        {
            Transform t = _chair.transform.Find("Wires/Loom_" + side + "/Wire" + i + "_" + side);
            Assert.IsNotNull(t, "no Wires/Loom_" + side + "/Wire" + i + "_" + side);
            var w = t.GetComponent<LiveWire>();
            Assert.IsNotNull(w, "Wire" + i + "_" + side + " has no LiveWire");
            return w;
        }

        IEnumerable<LiveWire> All()
        {
            foreach (string s in Sides)
                for (int i = 0; i < Wires.Length; i++)
                    yield return Wire(i, s);
        }

        void Run(float seconds)
        {
            int n = Mathf.RoundToInt(seconds * 72f);
            var looms = _chair.GetComponentsInChildren<LiveLoom>(true);
            for (int k = 0; k < n; k++)
                foreach (var l in looms) l.Tick(Dt);
        }

        static Vector3 Lead(Transform end, Vector3 localAxis, float bend) =>
            end.position + end.TransformDirection(localAxis).normalized * bend;

        [Test]
        public void Prefab_HasTwelveLiveWires_OnTheirAnchors()
        {
            Assert.AreEqual(12, _chair.GetComponentsInChildren<LiveWire>(true).Length, "LiveWires on the chair");
            Transform model = _chair.transform.Find("Model");
            foreach (string s in Sides)
            {
                for (int i = 0; i < Wires.Length; i++)
                {
                    var (name, radius, slack, bend) = Wires[i];
                    LiveWire w = Wire(i, s);
                    string label = "Wire" + i + "_" + s + " (" + name + ", " + Colours[s][i] + ")";
                    Assert.AreSame(model.Find("Plate_" + s + "/Wire" + i + "_" + s + "_Plate"), w.PlateEnd, label + " plate end");
                    Assert.AreSame(model.Find("Hinge_" + s + "/Wire" + i + "_" + s + "_Chair"), w.ChairEnd, label + " chair end");
                    // In the in pose (the FBX's, as the prefab holds it) the plate's port points forward, +Z,
                    // the clip's inboard.
                    Assert.Less(Vector3.Angle(w.PlateEnd.TransformDirection(w.PlateAxis), Vector3.forward), 1f, label + " plate axis");
                    Assert.Less(Vector3.Angle(w.ChairEnd.TransformDirection(w.ChairAxis), Inboard(s)), 1f, label + " chair axis");
                    Assert.AreEqual(radius, w.Radius, 1e-5f, label + " radius");
                    Assert.AreEqual(bend, w.Bend, 1e-5f, label + " bend");
                    Assert.AreEqual(ClipBend(i), w.ChairBend, 1e-5f, label + " chair bend");
                    float span = Vector3.Distance(Lead(w.PlateEnd, w.PlateAxis, bend), Lead(w.ChairEnd, w.ChairAxis, ClipBend(i)));
                    Assert.AreEqual(slack * span, w.HangLength, 1e-4f, label + " length (slack x in-pose span)");
                    var mr = w.GetComponent<MeshRenderer>();
                    Assert.IsNotNull(mr, label + " renderer");
                    Assert.IsNotNull(mr.sharedMaterial, label + " material");
                    Assert.AreEqual("Wire_" + Colours[s][i], mr.sharedMaterial.name, label + " material");
                    Assert.AreEqual(ShadowCastingMode.Off, mr.shadowCastingMode, label + " shadows");
                    // 16 segments shook where the hang runs near straight, at a 60 Hz frame's sub-step.
                    Assert.AreEqual(Segments(i), w.Segments, label + " segments");
                    w.Init();
                    Assert.AreEqual(Segments(i) + 3, w.Rope.Count, label + " rope points (ports, leads, free)");
                }

                // The side's six under Wires/Loom_<side>, stepped as one LiveLoom, in port order.
                Transform loomT = _chair.transform.Find("Wires/Loom_" + s);
                Assert.IsNotNull(loomT, "no Wires/Loom_" + s);
                var loom = loomT.GetComponent<LiveLoom>();
                Assert.IsNotNull(loom, "Loom_" + s + " has no LiveLoom");
                Assert.AreSame(_chair.transform, loom.Chair, "Loom_" + s + " chair");
                Assert.AreEqual(Wires.Length, loom.Wires.Length, "Loom_" + s + " wires");
                for (int i = 0; i < Wires.Length; i++)
                {
                    Assert.AreSame(Wire(i, s), loom.Wires[i], "Loom_" + s + " wire " + i);
                    Assert.AreSame(loomT, loom.Wires[i].transform.parent, "Wire" + i + "_" + s + " under its loom");
                    Assert.IsTrue(loom.Wires[i].Owned, "Wire" + i + "_" + s + " owned by its loom");
                }

                // The fixed loom past the clip: the hinge wears its side's live wires' own material assets (the
                // FBX's Wire_ slots remapped, not embedded copies of the same name) and no other wire's.
                var onHinge = new HashSet<Material>();
                foreach (Material m in model.Find("Hinge_" + s).GetComponent<MeshRenderer>().sharedMaterials)
                    if (m != null && m.name.StartsWith("Wire_")) onHinge.Add(m);
                var want = new HashSet<Material>();
                for (int i = 0; i < Wires.Length; i++) want.Add(Wire(i, s).GetComponent<MeshRenderer>().sharedMaterial);
                Assert.IsTrue(want.SetEquals(onHinge), "Hinge_" + s + " wires: " + string.Join(", ", onHinge) + " (" + string.Join(", ", System.Linq.Enumerable.Select(onHinge, AssetDatabase.GetAssetPath)) + "), want " + string.Join(", ", want));
            }
        }

        [Test]
        public void Length_IsTheBuildersNotMeasured_WhenThePlatesAreOut()
        {
            // ChairFold poses the plates out in its Awake: a wire must not take its length from that.
            var before = new Dictionary<LiveWire, float>();
            foreach (var w in All()) before[w] = w.HangLength;
            _fold.Init();
            foreach (var w in All())
            {
                w.Init();
                Assert.AreEqual(before[w], w.HangLength, 1e-6f, w.name);
                Assert.AreEqual(before[w], w.Rope.HangLength, 1e-6f, w.name + " rope");
            }
        }

        [Test]
        public void AtRest_InAndOut_NoWireCentreUnderTheThighLine()
        {
            foreach (string pose in new[] { "in", "out" })
            {
                if (pose == "out") _fold.Init();   // no battery: posed out
                Run(4f);
                foreach (var w in All())
                {
                    WireRopeAssert.Finite(w);
                    for (int k = 0; k < w.Rope.Count; k++)
                    {
                        Vector3 q = _chair.transform.InverseTransformPoint(w.Rope[k]);
                        if (!OverLeg(q.x) || q.z < HipZ || q.z > KneeZ) continue;
                        float under = ThighTop(q.z) - q.y;   // the centre: a wire may sink by its radius (owner)
                        Assert.LessOrEqual(under, 0f, string.Format("{0} {1:F1} mm under the thigh line ({2}, point {3} at {4})",
                            w.name, under * 1000f, pose, k, q.ToString("F4")));
                    }
                }
            }
        }

        // A guarded toggle as the kit builds one (PilotChairTests, KitGuardedTests): the battery master.
        static readonly System.Reflection.BindingFlags F =
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        PokeSwitch Battery()
        {
            PokeSwitch Switch(string name, Transform parent)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var lever = new GameObject(name + "Lever").transform;
                lever.SetParent(go.transform, false);
                var s = go.AddComponent<PokeSwitch>();
                typeof(PokeSwitch).GetField("lever", F).SetValue(s, lever);
                s.Set(false, false);
                return s;
            }

            var part = new GameObject("Battery");
            part.transform.SetParent(_chair.transform, false);   // unloaded with the prefab's contents
            var cover = Switch("Cover", part.transform);
            var toggle = Switch("Toggle", part.transform);
            var g = part.AddComponent<GuardedToggle>();
            typeof(GuardedToggle).GetField("cover", F).SetValue(g, cover);
            typeof(GuardedToggle).GetField("toggle", F).SetValue(g, toggle);
            g.Init();
            typeof(ChairFold).GetField("battery", F).SetValue(_fold, g);
            return toggle;
        }

        // The fold and the looms, a tick each, as in Play (ChairFold's Update before the looms' LateUpdate).
        void Step(LiveLoom[] looms, float dt = Dt)
        {
            _fold.Tick(dt);
            foreach (var l in looms) l.Tick(dt);
        }

        [Test]
        public void Wires_OfASide_NeverPassThroughEachOther()
        {
            // Task 4b's harness: the chair bobbed (2 cm at 2 Hz, 1 cm at 1 Hz) and the battery flipped every
            // second, the plates three times as fast as the prefab's, so they turn back mid-swing.
            var fso = new SerializedObject(_fold);
            fso.FindProperty("seconds").floatValue = 0.5f;
            fso.ApplyModifiedPropertiesWithoutUndo();
            PokeSwitch toggle = Battery();
            _fold.Init();
            var looms = _chair.GetComponentsInChildren<LiveLoom>(true);
            Assert.AreEqual(2, looms.Length, "looms");
            for (int k = 0; k < 72; k++) Step(looms);
            foreach (var l in looms) l.Loom.ResetLeastGap();

            Vector3 home = _chair.transform.position;
            int n = Mathf.RoundToInt(8f * 72f);
            for (int k = 0; k < n; k++)
            {
                float t = k * Dt;
                if (k % 72 == 0) toggle.Set(k / 72 % 2 == 0, false);
                _chair.transform.position = home + new Vector3(0.01f * Mathf.Sin(2f * Mathf.PI * t),
                    0.02f * Mathf.Sin(4f * Mathf.PI * t), 0f);
                Step(looms);
            }

            foreach (var l in looms)
            {
                TestContext.WriteLine(l.name + " least gap " + (l.Loom.LeastGap * 1000f).ToString("F2") + " mm");
                Assert.GreaterOrEqual(l.Loom.LeastGap, -0.0003f, l.name + ": two wires through each other (m)");
            }
        }

        // Settled 4 s, then 1 s more: still. Each point's drift over the second under 0.1 mm/s (the plan's
        // speed), and no point moving more than 10 um from one frame to the next (a buzz; float32 alone jitters
        // ~1 um a frame 2.7 m from the origin). At 72 Hz (the headset's two sub-steps) and 60 Hz (a slow frame:
        // the longest sub-step, 1/120 s, where 16-segment ropes shook visibly; 2026-12-07).
        [TestCase(72f)]
        [TestCase(60f)]
        public void AtRest_InAndOut_TheLoomsAreStill(float hz)
        {
            float dt = 1f / hz;
            int second = Mathf.RoundToInt(hz);
            PokeSwitch toggle = Battery();
            _fold.Init();   // no battery: posed out
            var looms = _chair.GetComponentsInChildren<LiveLoom>(true);
            foreach (string pose in new[] { "out", "in" })
            {
                if (pose == "in") toggle.Set(true, false);
                for (int k = 0; k < 4 * second; k++) Step(looms, dt);
                var start = new Dictionary<LiveWire, Vector3[]>();
                var last = new Dictionary<LiveWire, Vector3[]>();
                foreach (var w in All())
                {
                    var p = new Vector3[w.Rope.Count];
                    for (int j = 0; j < p.Length; j++) p[j] = w.Rope[j];
                    start[w] = p;
                    last[w] = (Vector3[])p.Clone();
                }

                float jump = 0f;
                string jumpAt = "";
                for (int k = 0; k < second; k++)
                {
                    Step(looms, dt);
                    foreach (var w in All())
                    {
                        Vector3[] p = last[w];
                        for (int j = 0; j < p.Length; j++)
                        {
                            float d = Vector3.Distance(w.Rope[j], p[j]);
                            if (d > jump)
                            {
                                jump = d;
                                jumpAt = w.name + " point " + j;
                            }

                            p[j] = w.Rope[j];
                        }
                    }
                }

                float drift = 0f;
                string driftAt = "";
                foreach (var w in All())
                    for (int j = 0; j < w.Rope.Count; j++)
                    {
                        float d = Vector3.Distance(w.Rope[j], start[w][j]);
                        if (d > drift)
                        {
                            drift = d;
                            driftAt = w.name + " point " + j;
                        }
                    }

                TestContext.WriteLine(string.Format("{0} Hz {1}: drift {2:F4} mm/s at {3}; largest frame step {4:F2} um at {5}",
                    hz, pose, drift * 1000f, driftAt, jump * 1e6f, jumpAt));
                Assert.Less(drift, 0.0001f, hz + " Hz " + pose + ": " + driftAt + " drifting (m in the second)");
                Assert.Less(jump, 0.00001f, hz + " Hz " + pose + ": " + jumpAt + " buzzing (m in a frame)");
            }
        }

        // Wire against wire beyond these: the looms' contacts (WireLoomTests).

        [Test]
        public void Wires_FollowThePlates_ThroughTheFold()
        {
            Run(1f);
            _fold.Init();   // no battery: the plates flip out
            Run(0.5f);
            foreach (var w in All())
            {
                Assert.Less(Vector3.Distance(w.Rope[0], w.PlateEnd.position), 1e-4f, w.name + " plate end");
                Assert.Less(Vector3.Distance(w.Rope[w.Rope.Count - 1], w.ChairEnd.position), 1e-4f, w.name + " chair end");
                Bounds b = w.Mesh.bounds;
                b.Expand(w.Radius * 4f);
                Assert.IsTrue(b.Contains(w.transform.InverseTransformPoint(w.PlateEnd.position)), w.name + ": the mesh doesn't reach the plate");
                Assert.IsTrue(b.Contains(w.transform.InverseTransformPoint(w.ChairEnd.position)), w.name + ": the mesh doesn't reach the chair");
            }
        }

        [Test]
        public void Tube_LeavesEachPortAlongItsAxis_AndTurnsGently()
        {
            // Owner ruling 2026-12-07: no wire meets its boot sideways; it leaves along the port's axis and
            // bends into its hang. The tube's centre line (each ring's middle) shows it, in and out.
            foreach (string pose in new[] { "in", "out" })
            {
                if (pose == "out") _fold.Init();
                Run(3f);
                foreach (var w in All())
                {
                    Vector3[] v = w.Mesh.vertices;
                    var c = new Vector3[w.Rings];
                    for (int r = 0; r < w.Rings; r++)
                    {
                        for (int s = 0; s < w.Sides; s++) c[r] += v[r * w.Sides + s];
                        c[r] = w.transform.TransformPoint(c[r] / w.Sides);
                    }

                    Vector3 axisA = w.PlateEnd.TransformDirection(w.PlateAxis);
                    Vector3 axisB = w.ChairEnd.TransformDirection(w.ChairAxis);
                    Assert.Less(Vector3.Angle(c[1] - c[0], axisA), 15f, w.name + " leaves the plate port sideways (" + pose + ")");
                    Assert.Less(Vector3.Angle(c[w.Rings - 2] - c[w.Rings - 1], axisB), 15f, w.name + " leaves the chair port sideways (" + pose + ")");
                    for (int r = 1; r + 1 < w.Rings; r++)
                    {
                        // At most 35 deg a ring (24 rings on a thin wire reach ~30 at worst, folded out; smooth
                        // normals hide that), and never bent much tighter than its own radius (the inside of
                        // the bend would fold through itself). 0.9: the approved port curve (chair_space.wire_path's
                        // Bezier, legs 0.9 x the bend) takes the 6 mm hose to 5.5 mm out of its ports.
                        float turn = Vector3.Angle(c[r] - c[r - 1], c[r + 1] - c[r]);
                        Assert.LessOrEqual(turn, 35f, string.Format("{0} turns {1:F0} deg at ring {2} ({3})", w.name, turn, r, pose));
                        float spacing = (Vector3.Distance(c[r], c[r - 1]) + Vector3.Distance(c[r + 1], c[r])) / 2f;
                        if (turn > 0.5f)
                        {
                            float bendRadius = spacing / (turn * Mathf.Deg2Rad);
                            Assert.GreaterOrEqual(bendRadius, 0.9f * w.Radius, string.Format("{0} pinched at ring {1}: bent to {2:F1} mm, radius {3:F1} ({4})",
                                w.name, r, bendRadius * 1000f, w.Radius * 1000f, pose));
                        }
                    }
                }
            }
        }

        [Test]
        public void Meshes_UnderTheBudget_HoseRibbed_ThinWiresSmooth()
        {
            Run(0.1f);
            int tris = 0;
            foreach (var w in All())
            {
                Mesh m = w.Mesh;
                Assert.IsNotNull(m, w.name + " mesh");
                Assert.AreSame(m, w.GetComponent<MeshFilter>().sharedMesh, w.name + " mesh on its filter");
                tris += m.triangles.Length / 3;
                // Each ring's radius (its vertices from its middle): the hose's ribs alternate it by a
                // millimetre or more; a thin wire's stays its radius.
                Vector3[] v = m.vertices;
                float lo = float.MaxValue, hi = 0f;
                for (int r = 0; r < w.Rings; r++)
                {
                    Vector3 c = Vector3.zero;
                    for (int s = 0; s < w.Sides; s++) c += v[r * w.Sides + s];
                    c /= w.Sides;
                    for (int s = 0; s < w.Sides; s++)
                    {
                        float d = Vector3.Distance(v[r * w.Sides + s], c);
                        lo = Mathf.Min(lo, d);
                        hi = Mathf.Max(hi, d);
                    }
                }

                if (w.name.StartsWith("Wire0_"))
                    Assert.GreaterOrEqual(hi - lo, 0.001f, w.name + ": hose not ribbed");
                else
                    Assert.Less(hi - lo, w.Radius * 0.02f, w.name + ": thin wire not smooth");
                Assert.AreEqual(w.Radius, hi, w.Radius * 0.02f, w.name + ": widest ring not its radius");
            }

            Assert.LessOrEqual(tris, MaxTris, "live wire triangles");
            TestContext.WriteLine("live wire triangles: " + tris);
        }
    }

    static class WireRopeAssert
    {
        public static void Finite(LiveWire w)
        {
            for (int k = 0; k < w.Rope.Count; k++)
            {
                Vector3 p = w.Rope[k];
                Assert.IsFalse(float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z), w.name + " point " + k);
            }
        }

        public static float DistanceToPolyline(Vector3 q, Vector3[] line)
        {
            float best = float.MaxValue;
            for (int j = 0; j + 1 < line.Length; j++)
            {
                Vector3 d = line[j + 1] - line[j];
                float u = d.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(q - line[j], d) / d.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector3.Distance(q, line[j] + d * u));
            }

            return best;
        }
    }
}
