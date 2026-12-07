using System;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The wires of a side touch without passing through each other (pilot chair plan 2026-12-06, Task 4c;
    /// owner, 2026-12-07: "The wires can touch just not phase through each other or glitch out on each
    /// other"). A WireLoom steps a side's ropes together and pushes apart any two segments closer than
    /// their radii: resting contact is fine, a pass-through never (not in a shake, a fold or a fold inside
    /// one long frame), and contacts sit still, with no buzz while the chair walks. LiveLoom drives a
    /// side's LiveWires with it, counting how far the ports move against the chair, not the world.
    /// Thresholds set before measuring.
    /// </summary>
    public class WireLoomTests
    {
        const float Dt = 1f / 72f;
        const float Bend = 0.007f;
        const float Thin = 0.0015f, Red = 0.0018f, Hose = 0.006f;
        const float Tolerance = 0.0003f;     // a wire may sink into another by at most this
        const float Still = 0.0001f;         // WireRopeTests' settle threshold, m/s
        const float MaxTravel = Thin / 2f;   // the loom's sub-step cap: half the thinnest radius
        static readonly Vector3 Down = Vector3.down;

        // One rope of a test loom: its ports (moved by the test), its radius.
        sealed class Strand
        {
            public Vector3 A, B;
            public float Radius;
            public WireRope Rope;
        }

        // A rope hung from two ports facing down, its hanging length slack x the span between the leads.
        static Strand Strung(Vector3 a, Vector3 b, float slack, float radius)
        {
            float hang = slack * Vector3.Distance(a + Down * Bend, b + Down * Bend);
            var r = new WireRope(hang, Bend);
            r.Place(a, Down, b, Down);
            return new Strand { A = a, B = b, Radius = radius, Rope = r };
        }

        static WireLoom Loom(params Strand[] s)
        {
            var ropes = new WireRope[s.Length];
            var radii = new float[s.Length];
            for (int k = 0; k < s.Length; k++)
            {
                ropes[k] = s[k].Rope;
                radii[k] = s[k].Radius;
            }

            return new WireLoom(ropes, radii);
        }

        // One frame: each strand's ports moved to where move(k) puts them, travel = the most a port moved
        // (the test's chair is the world), unless given.
        static void Frame(WireLoom loom, Strand[] s, float dt, Func<int, (Vector3 a, Vector3 b)> move = null, float? travel = null)
        {
            float most = 0f;
            for (int k = 0; k < s.Length; k++)
            {
                if (move != null)
                {
                    (Vector3 a, Vector3 b) = move(k);
                    most = Mathf.Max(most, Mathf.Max(Vector3.Distance(a, s[k].A), Vector3.Distance(b, s[k].B)));
                    s[k].A = a;
                    s[k].B = b;
                }

                loom.SetEnds(k, s[k].A, Down, s[k].B, Down);
            }

            loom.Tick(dt, travel ?? most);
        }

        static void Run(WireLoom loom, Strand[] s, float seconds, Func<float, int, (Vector3 a, Vector3 b)> move = null,
                        Action<float> each = null, float? travel = null)
        {
            int n = Mathf.RoundToInt(seconds * 72f);
            for (int i = 0; i < n; i++)
            {
                float t = (i + 1) * Dt;
                Frame(loom, s, Dt, move == null ? null : k => move(t, k), travel);
                each?.Invoke(t);
            }
        }

        static Vector3 Mid(Strand s) => s.Rope[s.Rope.Count / 2];

        static Vector3[] Points(Strand[] s)
        {
            int n = 0;
            foreach (var x in s) n += x.Rope.Count;
            var p = new Vector3[n];
            int j = 0;
            foreach (var x in s)
                for (int i = 0; i < x.Rope.Count; i++) p[j++] = x.Rope[i];
            return p;
        }

        static float MaxMove(Vector3[] before, Strand[] s)
        {
            float m = 0f;
            int j = 0;
            foreach (var x in s)
                for (int i = 0; i < x.Rope.Count; i++) m = Mathf.Max(m, Vector3.Distance(before[j++], x.Rope[i]));
            return m;
        }

        // The least surface gap between any two strands, measured here (not the loom's read-out): closest
        // points between every pair of segments, less both radii.
        static float Gap(Strand[] s)
        {
            float best = float.MaxValue;
            for (int x = 0; x < s.Length; x++)
                for (int y = x + 1; y < s.Length; y++)
                    for (int i = 0; i + 1 < s[x].Rope.Count; i++)
                        for (int j = 0; j + 1 < s[y].Rope.Count; j++)
                        {
                            float d = SegmentDistance(s[x].Rope[i], s[x].Rope[i + 1], s[y].Rope[j], s[y].Rope[j + 1]);
                            best = Mathf.Min(best, d - s[x].Radius - s[y].Radius);
                        }

            return best;
        }

        static float SegmentDistance(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1)
        {
            // Sampled finely enough for a test (segments ~7 mm, 64 samples a side: ~0.1 mm).
            float best = float.MaxValue;
            for (int a = 0; a <= 64; a++)
            {
                Vector3 p = Vector3.Lerp(p0, p1, a / 64f);
                Vector3 d = q1 - q0;
                float u = d.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector3.Dot(p - q0, d) / d.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector3.Distance(p, q0 + d * u));
            }

            return best;
        }

        static void AssertOnAnchors(Strand[] s, string when)
        {
            foreach (var x in s)
            {
                WireRope r = x.Rope;
                int last = r.Count - 1;
                Assert.Less(Vector3.Distance(r[0], x.A), 1e-4f, "port A " + when);
                Assert.Less(Vector3.Distance(r[1], x.A + Down * Bend), 1e-4f, "lead A " + when);
                Assert.Less(Vector3.Distance(r[last], x.B), 1e-4f, "port B " + when);
                Assert.Less(Vector3.Distance(r[last - 1], x.B + Down * Bend), 1e-4f, "lead B " + when);
            }
        }

        // A sags along x; B, along z and longer, starts 6 cm up (clear above A) and is lowered to 2 cm over
        // a second, so it would sag ~9 mm below A where they cross if nothing held it; then 3 s to settle.
        // With touch, a thin wire C hangs beside A, 4 mm off (its radii 3.3 mm), and B is the hose.
        static Strand[] Drape(out WireLoom loom, bool collide = true, bool withC = false)
        {
            var a = Strung(new Vector3(-0.05f, 0f, 0f), new Vector3(0.05f, 0f, 0f), 1.05f, Thin);
            var b = Strung(new Vector3(0f, 0.06f, -0.05f), new Vector3(0f, 0.06f, 0.05f), 1.5f, withC ? Hose : Thin);
            Strand[] s = withC
                ? new[] { a, b, Strung(new Vector3(-0.05f, 0f, 0.004f), new Vector3(0.05f, 0f, 0.004f), 1.08f, Red) }
                : new[] { a, b };
            loom = Loom(s);
            loom.Collide = collide;
            loom.ResetLeastGap();
            Run(loom, s, 1f, (t, k) => k == 1
                ? (new Vector3(0f, 0.06f - 0.04f * t, -0.05f), new Vector3(0f, 0.06f - 0.04f * t, 0.05f))
                : (s[k].A, s[k].B));
            Run(loom, s, 3f);
            return s;
        }

        [Test]
        public void Draped_RestsOnTheOther_DoesNotSinkThrough()
        {
            Strand[] s = Drape(out WireLoom loom);
            AssertOnAnchors(s, "draped");
            Assert.GreaterOrEqual(loom.LeastGap, -Tolerance, "B sank into A (m)");
            Assert.GreaterOrEqual(Gap(s), -Tolerance, "B sank into A, measured (m)");
            Assert.Greater(Mid(s[1]).y, Mid(s[0]).y, "B's middle not above A's");
        }

        [Test]
        public void Collide_Off_PassesThrough()
        {
            Strand[] s = Drape(out WireLoom loom, collide: false);
            AssertOnAnchors(s, "draped, no touch");
            Assert.Less(Mid(s[1]).y, Mid(s[0]).y - 0.005f, "setup: B doesn't sag through A without touch");
        }

        [Test]
        public void Shaken_NeverCloserThanTheirRadii()
        {
            Strand[] s = Drape(out WireLoom loom, withC: true);
            Vector3[] home = { s[0].A, s[0].B, s[1].A, s[1].B, s[2].A, s[2].B };
            loom.ResetLeastGap();
            Run(loom, s, 2f, (t, k) =>
            {
                Vector3 o = new Vector3(0.02f * Mathf.Sin(2f * Mathf.PI * 2f * t), 0.02f * Mathf.Sin(2f * Mathf.PI * 3f * t), 0f);
                return (home[2 * k] + o, home[2 * k + 1] + o);
            }, _ =>
            {
                AssertOnAnchors(s, "shaking");
                Assert.GreaterOrEqual(Gap(s), -Tolerance, "two wires closer than their radii while shaking, measured (m)");
            });
            Run(loom, s, 1f, (t, k) => (home[2 * k], home[2 * k + 1]));
            AssertOnAnchors(s, "after the shake");
            Assert.GreaterOrEqual(loom.LeastGap, -Tolerance, "two wires closer than their radii (m)");
        }

        // B, draped over A, has its ports dropped 5 cm in one 0.1 s frame (a hitch mid-fold): it must stay
        // over A (hooked, dragging A down), never pass to its underside. Once with the travel reported, once
        // with none (more than the sub-step cap can split: the side memory alone must hold).
        [TestCase(true)]
        [TestCase(false)]
        public void FoldInOneLongFrame_NoPassThrough(bool travelReported)
        {
            Strand[] s = Drape(out WireLoom loom);
            loom.ResetLeastGap();
            Vector3 drop = new Vector3(0f, -0.05f, 0f);
            Frame(loom, s, 0.1f, k => k == 1 ? (s[1].A + drop, s[1].B + drop) : (s[k].A, s[k].B), travelReported ? (float?)null : 0f);
            AssertOnAnchors(s, "after the hitch");
            Assert.Greater(Mid(s[1]).y, Mid(s[0]).y, "B passed under A in the long frame");
            Assert.GreaterOrEqual(loom.LeastGap, -Tolerance, "B in A after the long frame (m)");
            Assert.GreaterOrEqual(Gap(s), -Tolerance, "B in A after the long frame, measured (m)");
            Run(loom, s, 1f);
            Assert.Greater(Mid(s[1]).y, Mid(s[0]).y, "B under A a second later");
            Assert.GreaterOrEqual(loom.LeastGap, -Tolerance, "B in A a second later (m)");
        }

        // Past the sub-step cap (a hitch beyond 64 sub-steps): one sub-step a frame, travel not counted. A taut
        // wire is driven down onto another at 0.25 m/s, 2 mm a sub-step, more than the cap would allow, so the
        // pair ends a sub-step part-way through. Pushed apart along the line between them now, B would go on
        // through; it must go back to the side it was on.
        [Test]
        public void PastTheCap_DrivenDown_StaysOnItsSide()
        {
            var a = Strung(new Vector3(-0.05f, 0f, 0f), new Vector3(0.05f, 0f, 0f), 1.05f, Thin);
            Strand[] solo = { a };
            Run(Loom(solo), solo, 3f);
            float y = Mid(a).y + 2f * Thin + 0.01f + Bend;   // B's line 10 mm clear of A's top
            var b = Strung(new Vector3(0f, y, -0.05f), new Vector3(0f, y, 0.05f), 1f, Thin);   // taut, straight
            Strand[] s = { a, b };
            WireLoom loom = Loom(s);
            Vector3 step = new Vector3(0f, -0.25f / 120f, 0f);
            for (int f = 0; f < 8; f++)   // 17 mm down: onto A, ports still above it (any further, taut B must stretch)
            {
                Frame(loom, s, 1f / 120f, k => k == 1 ? (s[1].A + step, s[1].B + step) : (s[k].A, s[k].B), 0f);
                Assert.AreEqual(1, loom.LastSteps, "setup: not one sub-step");
                Assert.Greater(Mid(b).y, Mid(a).y, $"B went through A in frame {f}");
            }
            Assert.Less(s[1].A.y - Bend, Mid(a).y + 2f * Thin, "setup: B's line not driven into A");
            AssertOnAnchors(s, "driven down");
        }

        [Test]
        public void AtRest_Contacts_StayStill()
        {
            Strand[] s = Drape(out WireLoom loom, withC: true);
            Run(loom, s, 1f);
            Assert.Greater(loom.Contacts, 0, "setup: nothing touches");
            Vector3[] before = Points(s);
            float most = 0f;
            Run(loom, s, 1f, each: _ => { most = Mathf.Max(most, MaxMove(before, s) / Dt); before = Points(s); });
            Assert.Less(most, Still, "a wire at rest still moves (m/s)");
        }

        // The chair walking: every port bobbed together 2 cm at 2 Hz (less than gravity, so B stays on A).
        // Buzz is B's contact jittering against A's: the frame-to-frame change of their relative velocity.
        [Test]
        public void Bobbed_Contacts_DoNotBuzz()
        {
            Strand[] s = Drape(out WireLoom loom);
            Vector3[] home = { s[0].A, s[0].B, s[1].A, s[1].B };
            Vector3 lastRel = Mid(s[1]) - Mid(s[0]);
            Vector3 lastV = Vector3.zero;
            float worst = 0f;
            int frame = 0;
            Run(loom, s, 3f, (t, k) =>
            {
                Vector3 o = new Vector3(0f, 0.02f * Mathf.Sin(2f * Mathf.PI * 2f * t), 0f);
                return (home[2 * k] + o, home[2 * k + 1] + o);
            }, _ =>
            {
                AssertOnAnchors(s, "bobbing");
                Vector3 rel = Mid(s[1]) - Mid(s[0]);
                Vector3 v = (rel - lastRel) / Dt;
                if (frame++ > 72) worst = Mathf.Max(worst, (v - lastV).magnitude);   // after the first second
                lastRel = rel;
                lastV = v;
            }, travel: 0f);
            Assert.Less(worst, 0.005f, "the contact buzzes: relative velocity changed this much in a frame (m/s)");
            Assert.Greater(Mid(s[1]).y, Mid(s[0]).y, "B fell off or through A");
        }

        [Test]
        public void Walking_DoesNotMultiplySubSteps()
        {
            Strand[] s = Drape(out WireLoom loom);
            int baseline = Mathf.CeilToInt(Dt * 120f - 1e-4f);
            Vector3 step = new Vector3(0.02f, 0f, 0f);
            for (int i = 0; i < 10; i++)
            {
                Frame(loom, s, Dt, k => (s[k].A + step, s[k].B + step), travel: 0f);
                Assert.AreEqual(baseline, loom.LastSteps, "sub-steps while walking, frame " + i);
            }

            Vector3 nudge = new Vector3(0f, -0.01f, 0f);
            Frame(loom, s, Dt, k => k == 1 ? (s[1].A + nudge, s[1].B + nudge) : (s[k].A, s[k].B));
            Assert.GreaterOrEqual(loom.LastSteps, Mathf.CeilToInt(0.01f / MaxTravel), "sub-steps for a 1 cm port move");
        }

        [Test]
        public void Placed_Overlapping_SeparateWithoutAJump()
        {
            // Two equal ropes crossing at the same point and height: placed straight through each other.
            var a = Strung(new Vector3(-0.05f, 0f, 0f), new Vector3(0.05f, 0f, 0f), 1.05f, Thin);
            var b = Strung(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.05f), 1.05f, Thin);
            Strand[] s = { a, b };
            WireLoom loom = Loom(s);
            Vector3[] before = Points(s);
            float most = 0f;
            Run(loom, s, 0.5f, each: _ => { most = Mathf.Max(most, MaxMove(before, s)); before = Points(s); });
            Assert.Less(most, 0.005f, "a point jumped this far in one frame (m)");
            loom.ResetLeastGap();
            Run(loom, s, Dt);
            Assert.GreaterOrEqual(loom.LeastGap, -Tolerance, "still through each other after 0.5 s (m)");
            Assert.GreaterOrEqual(Gap(s), -Tolerance, "still through each other after 0.5 s, measured (m)");
            AssertOnAnchors(s, "separated");
        }

        // ---- Cost (Task 4d, owner 2026-12-07: the contacts stuttered over Link, 28 ms frames) -------------

        // Six thin wires fanned as from a clip: 6 mm apart at one end (3 mm gaps), 15 mm at the other, so
        // most pairs' bounds overlap, as in a side's loom; their slack
        // 1.04 to 1.09 so each swings at its own pace; settled 2 s.
        static Strand[] Bundle(out WireLoom loom)
        {
            var s = new Strand[6];
            for (int k = 0; k < 6; k++)
            {
                s[k] = Strung(new Vector3(-0.05f, 0f, 0.006f * k), new Vector3(0.05f, 0f, 0.015f * k), 1.04f + 0.01f * k, Thin);
            }

            loom = Loom(s);
            Run(loom, s, 2f);
            return s;
        }

        // A slow frame must not buy more sub-steps (each costs a contact solve): past three, the wires run a
        // little behind instead, so a slow frame can't make the next slower. A port's travel still splits.
        [Test]
        public void LongFrame_SubStepsCapped_TravelStillSplits()
        {
            Strand[] s = Drape(out WireLoom loom);
            Frame(loom, s, 0.1f, travel: 0f);
            Assert.AreEqual(3, loom.LastSteps, "sub-steps for a still 0.1 s frame");
            Vector3 drop = new Vector3(0f, -0.01f, 0f);
            Frame(loom, s, 0.1f, k => k == 1 ? (s[1].A + drop, s[1].B + drop) : (s[k].A, s[k].B));
            Assert.GreaterOrEqual(loom.LastSteps, Mathf.CeilToInt(0.01f / MaxTravel), "a 1 cm port move in a long frame");
        }

        // The contact sweeps look only at segment pairs that are near: one full search a sub-step finds them,
        // the sweeps go over those. A 72 Hz frame's segment-pair tests: at most 4 full searches' worth (the old
        // all-pairs sweeps cost ~15).
        [Test]
        public void Bundle_SweepsOnlyNearPairs()
        {
            Strand[] s = Bundle(out WireLoom loom);
            int segs = s[0].Rope.Count - 1, all = 15 * segs * segs;
            Frame(loom, s, Dt);
            Assert.AreEqual(2, loom.LastSteps, "setup: sub-steps at 72 Hz");
            Assert.Greater(loom.SegmentTests, 0, "setup: nothing tested");
            Assert.LessOrEqual(loom.SegmentTests, 4 * all, $"segment-pair tests in a frame ({loom.SegmentTests}; all pairs {all})");
        }

        // The near list is safe while the chair shakes the bundle hard (sideways 1.5 cm at 2.5 Hz, up and down
        // 2 cm at 3 Hz): the wires, each swinging at its own pace, knock together; never closer than their
        // radii. Measured every third frame (the test's own measure is slow).
        [Test]
        public void Bundle_Shaken_NeverCloserThanTheirRadii()
        {
            Strand[] s = Bundle(out WireLoom loom);
            var home = new Vector3[12];
            for (int k = 0; k < 6; k++) { home[2 * k] = s[k].A; home[2 * k + 1] = s[k].B; }
            loom.ResetLeastGap();
            int frame = 0, knocks = 0;
            Run(loom, s, 2f, (t, k) =>
            {
                Vector3 o = new Vector3(0f, 0.02f * Mathf.Sin(2f * Mathf.PI * 3f * t), 0.015f * Mathf.Sin(2f * Mathf.PI * 2.5f * t));
                return (home[2 * k] + o, home[2 * k + 1] + o);
            }, _ =>
            {
                if (loom.Contacts > 0) knocks++;
                if (frame++ % 3 == 0) Assert.GreaterOrEqual(Gap(s), -Tolerance, "two wires closer than their radii while shaking, measured (m)");
            });
            Assert.Greater(knocks, 0, "setup: the wires never touched");
            Assert.GreaterOrEqual(loom.LeastGap, -Tolerance, "two wires closer than their radii (m)");
        }

        // ---- LiveLoom: the glue ---------------------------------------------------------------------------

        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root == null) return;
            foreach (var w in _root.GetComponentsInChildren<LiveWire>(true)) w.Release();
            UnityEngine.Object.DestroyImmediate(_root);
        }

        // A chair root with two ports under it and two LiveWires (thin, crossing) under a LiveLoom.
        LiveLoom Rig()
        {
            _root = new GameObject("Chair");
            Transform End(string n, Vector3 at)
            {
                var t = new GameObject(n).transform;
                t.SetParent(_root.transform, false);
                t.localPosition = at;
                return t;
            }

            var loomGo = new GameObject("Loom");
            loomGo.transform.SetParent(_root.transform, false);
            var wires = new LiveWire[2];
            for (int k = 0; k < 2; k++)
            {
                Vector3 a = k == 0 ? new Vector3(-0.05f, 0f, 0f) : new Vector3(0f, 0.02f, -0.05f);
                Vector3 b = k == 0 ? new Vector3(0.05f, 0f, 0f) : new Vector3(0f, 0.02f, 0.05f);
                var go = new GameObject("Wire" + k, typeof(MeshFilter), typeof(MeshRenderer), typeof(LiveWire));
                go.transform.SetParent(loomGo.transform, false);
                var so = new SerializedObject(go.GetComponent<LiveWire>());
                so.FindProperty("plateEnd").objectReferenceValue = End("A" + k, a);
                so.FindProperty("chairEnd").objectReferenceValue = End("B" + k, b);
                so.FindProperty("plateAxis").vector3Value = Vector3.down;
                so.FindProperty("chairAxis").vector3Value = Vector3.down;
                so.FindProperty("hangLength").floatValue = 1.1f * Vector3.Distance(a, b);
                so.FindProperty("bend").floatValue = Bend;
                so.FindProperty("radius").floatValue = Thin;
                so.ApplyModifiedPropertiesWithoutUndo();
                wires[k] = go.GetComponent<LiveWire>();
            }

            var loom = loomGo.AddComponent<LiveLoom>();
            var lo = new SerializedObject(loom);
            SerializedProperty list = lo.FindProperty("wires");
            list.arraySize = 2;
            for (int k = 0; k < 2; k++) list.GetArrayElementAtIndex(k).objectReferenceValue = wires[k];
            lo.FindProperty("chair").objectReferenceValue = _root.transform;
            lo.ApplyModifiedPropertiesWithoutUndo();
            return loom;
        }

        [Test]
        public void LiveLoom_OwnsItsWires_TheyDoNotTickThemselves()
        {
            LiveLoom loom = Rig();
            loom.Init();
            Assert.IsNotNull(loom.Loom, "no WireLoom made");
            foreach (var w in loom.Wires)
            {
                Assert.IsTrue(w.Owned, w.name + " not owned");
                Assert.IsNotNull(w.Rope, w.name + " has no rope");
            }

            // Its port moved 1 cm: an owned wire's own frame tick (LateUpdate's) leaves the rope where it was;
            // the loom's tick takes it to the port.
            LiveWire first = loom.Wires[0];
            Vector3 before = first.Rope[0];
            first.PlateEnd.position += new Vector3(0f, 0.01f, 0f);
            first.LateTick(Dt);
            Assert.Less(Vector3.Distance(first.Rope[0], before), 1e-6f, "an owned wire ticked itself");
            loom.Tick(Dt);
            Assert.Less(Vector3.Distance(first.Rope[0], first.PlateEnd.position), 1e-5f, "the loom's tick didn't take the rope to its port");
        }

        [Test]
        public void Walking_LiveLoom_CountsTravelInTheChairsSpace()
        {
            LiveLoom loom = Rig();
            loom.Init();
            loom.Tick(Dt);
            int baseline = Mathf.CeilToInt(Dt * 120f - 1e-4f);
            for (int i = 0; i < 10; i++)
            {
                _root.transform.position += new Vector3(0.02f, 0.01f, 0f);   // the whole chair walks
                loom.Tick(Dt);
                Assert.AreEqual(baseline, loom.Loom.LastSteps, "the chair's walk multiplied the sub-steps, frame " + i);
            }

            loom.Wires[1].PlateEnd.localPosition += new Vector3(0f, -0.01f, 0f);   // one port moves on the chair
            loom.Tick(Dt);
            Assert.GreaterOrEqual(loom.Loom.LastSteps, Mathf.CeilToInt(0.01f / MaxTravel), "a port's 1 cm move on the chair");
        }
    }
}
