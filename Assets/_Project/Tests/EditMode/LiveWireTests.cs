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
    /// thin wires, each from its port on the plate's gland tower to its port on the hinge's junction box,
    /// its length slack x the in-pose span between the bends (chair_space.WIRES, wire_length), not
    /// measured from the anchors at run time. At rest they hang over the thigh line and clear of each
    /// other, they follow the plates through the fold, and all twelve stay under the triangle budget.
    /// </summary>
    public class LiveWireTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Cockpit/PilotChair.prefab";
        const float Dt = 1f / 72f;
        const int MaxTris = 4500;

        // chair_space.WIRES: name, radius, slack, bend.
        static readonly (string name, float radius, float slack, float bend)[] Wires =
        {
            ("Hose", 0.0060f, 1.10f, 0.012f), ("Red", 0.0018f, 1.06f, 0.007f), ("Ochre", 0.0018f, 1.08f, 0.007f),
            ("Black", 0.0015f, 1.12f, 0.007f), ("Bone", 0.0015f, 1.07f, 0.007f), ("Verdigris", 0.0015f, 1.15f, 0.007f),
        };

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
            Transform t = _chair.transform.Find("Wires/Wire" + i + "_" + side);
            Assert.IsNotNull(t, "no Wires/Wire" + i + "_" + side);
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
            for (int k = 0; k < n; k++)
                foreach (var w in All()) w.Tick(Dt);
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
                    string label = "Wire" + i + "_" + s + " (" + name + ")";
                    Assert.AreSame(model.Find("Plate_" + s + "/Wire" + i + "_" + s + "_Plate"), w.PlateEnd, label + " plate end");
                    Assert.AreSame(model.Find("Hinge_" + s + "/Wire" + i + "_" + s + "_Chair"), w.ChairEnd, label + " chair end");
                    // In the in pose (the FBX's, as the prefab holds it) both ports point forward, +Z.
                    Assert.Less(Vector3.Angle(w.PlateEnd.TransformDirection(w.PlateAxis), Vector3.forward), 1f, label + " plate axis");
                    Assert.Less(Vector3.Angle(w.ChairEnd.TransformDirection(w.ChairAxis), Vector3.forward), 1f, label + " chair axis");
                    Assert.AreEqual(radius, w.Radius, 1e-5f, label + " radius");
                    Assert.AreEqual(bend, w.Bend, 1e-5f, label + " bend");
                    float span = Vector3.Distance(Lead(w.PlateEnd, w.PlateAxis, bend), Lead(w.ChairEnd, w.ChairAxis, bend));
                    Assert.AreEqual(slack * span, w.HangLength, 1e-4f, label + " length (slack x in-pose span)");
                    var mr = w.GetComponent<MeshRenderer>();
                    Assert.IsNotNull(mr, label + " renderer");
                    Assert.IsNotNull(mr.sharedMaterial, label + " material");
                    Assert.AreEqual("Wire_" + name, mr.sharedMaterial.name, label + " material");
                    Assert.AreEqual(ShadowCastingMode.Off, mr.shadowCastingMode, label + " shadows");
                }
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
        public void AtRest_InAndOut_EveryWireHangsOverTheThighLine()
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
                        float under = ThighTop(q.z) - (q.y - w.Radius);
                        Assert.LessOrEqual(under, 0f, string.Format("{0} {1:F1} mm under the thigh line ({2}, point {3} at {4})",
                            w.name, under * 1000f, pose, k, q.ToString("F4")));
                    }
                }
            }
        }

        // No wire-against-wire test: owner ruling 2026-12-07, short boots on flat faces; the wires, which
        // don't collide, may pass through each other where they cross (check_chair prints each CROSS).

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
