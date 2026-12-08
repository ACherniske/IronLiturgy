using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The live wire's rope (pilot chair plan 2026-12-06, Task 4b): a Verlet rope pinned at both ports,
    /// each end leaving its port straight along the port's axis for the bend before it hangs. It rests
    /// close to the hang the chair's checker holds (chair_space.hang: a parabola of the same length,
    /// 1 cm), never stretches past its length by more than 2 %, settles after a shake, and a long, zero
    /// or NaN frame is safe. (The round turn out of each port is the tube's: LiveWireTests.)
    /// </summary>
    public class WireRopeTests
    {
        const float Dt = 1f / 72f;
        const float Bend = 0.007f;
        const float Slack = 1.08f;
        static readonly Vector3 A = new Vector3(0.17f, 2.72f, 0f);
        static readonly Vector3 B = new Vector3(0.26f, 2.68f, -0.02f);
        static readonly Vector3 Axis = Vector3.forward;

        static Vector3 LeadA => A + Axis * Bend;
        static Vector3 LeadB => B + Axis * Bend;
        static float HangLength => Slack * Vector3.Distance(LeadA, LeadB);

        static WireRope Rope()
        {
            var r = new WireRope(HangLength, Bend);
            r.Place(A, Axis, B, Axis);
            return r;
        }

        static void Run(WireRope r, float seconds) => Run(r, seconds, _ => Vector3.zero);

        // Ticks for this many seconds with both anchors moved by offset(t).
        static void Run(WireRope r, float seconds, System.Func<float, Vector3> offset, System.Action<float> each = null)
        {
            int n = Mathf.RoundToInt(seconds * 72f);
            for (int i = 0; i < n; i++)
            {
                Vector3 o = offset(i * Dt);
                r.Tick(A + o, Axis, B + o, Axis, Dt);
                each?.Invoke(i * Dt);
            }
        }

        static Vector3 Stomp(float t) => new Vector3(0.02f * Mathf.Sin(2f * Mathf.PI * 2f * t), 0.03f * Mathf.Sin(2f * Mathf.PI * 3f * t), 0f);

        static Vector3[] Points(WireRope r)
        {
            var p = new Vector3[r.Count];
            for (int i = 0; i < r.Count; i++) p[i] = r[i];
            return p;
        }

        // chair_space.hang: a parabola sagging straight down between a and b, its sag found by bisection so
        // the polyline (n segments) has the length; a span longer than the length comes back straight.
        static Vector3[] Hang(Vector3 a, Vector3 b, float length, int n = 24)
        {
            Vector3[] Pts(float sag)
            {
                var p = new Vector3[n + 1];
                for (int j = 0; j <= n; j++)
                {
                    float u = j / (float)n;
                    p[j] = Vector3.Lerp(a, b, u) - new Vector3(0f, 4f * sag * u * (1f - u), 0f);
                }

                return p;
            }

            float Poly(Vector3[] p)
            {
                float s = 0f;
                for (int j = 0; j < n; j++) s += Vector3.Distance(p[j], p[j + 1]);
                return s;
            }

            if (Poly(Pts(0f)) >= length) return Pts(0f);
            float lo = 0f, hi = length;
            for (int k = 0; k < 50; k++)
            {
                float mid = (lo + hi) / 2f;
                if (Poly(Pts(mid)) < length) lo = mid; else hi = mid;
            }

            return Pts((lo + hi) / 2f);
        }

        static float DistanceToPolyline(Vector3 q, Vector3[] line)
        {
            float best = float.MaxValue;
            for (int j = 0; j + 1 < line.Length; j++)
            {
                Vector3 d = line[j + 1] - line[j];
                float u = Mathf.Clamp01(Vector3.Dot(q - line[j], d) / d.sqrMagnitude);
                best = Mathf.Min(best, Vector3.Distance(q, line[j] + d * u));
            }

            return best;
        }

        static void AssertOnAnchors(WireRope r, Vector3 a, Vector3 aAxis, Vector3 b, Vector3 bAxis, string when)
        {
            int last = r.Count - 1;
            Assert.Less(Vector3.Distance(r[0], a), 1e-5f, "port A " + when);
            Assert.Less(Vector3.Distance(r[1], a + aAxis * Bend), 1e-5f, "lead A " + when);
            Assert.Less(Vector3.Distance(r[last], b), 1e-5f, "port B " + when);
            Assert.Less(Vector3.Distance(r[last - 1], b + bAxis * Bend), 1e-5f, "lead B " + when);
        }

        static float MaxSpeed(Vector3[] before, WireRope r, float dt)
        {
            float v = 0f;
            for (int i = 0; i < r.Count; i++) v = Mathf.Max(v, Vector3.Distance(before[i], r[i]) / dt);
            return v;
        }

        [Test]
        public void Has_TheBendAndHangLength_ItWasGiven()
        {
            var r = Rope();
            Assert.AreEqual(HangLength, r.HangLength, 1e-6f);
            Assert.AreEqual(Bend, r.Bend, 1e-6f);
            Assert.GreaterOrEqual(r.Count, 12, "too few points to hang smoothly");
        }

        [Test]
        public void EachEnd_KeepsItsOwnLead_AndRestsOnTheHangBetweenThem()
        {
            // Task 4d (owner, 2026-12-07: the clip looks inboard): the plate's lead is graded, the clip's
            // short, and the clip's port looks across, not forward.
            const float bendA = 0.012f, bendB = 0.004f;
            Vector3 bAxis = Vector3.left;
            Vector3 leadA = A + Axis * bendA, leadB = B + bAxis * bendB;
            float hang = Slack * Vector3.Distance(leadA, leadB);
            var r = new WireRope(hang, bendA, bendB);
            Assert.AreEqual(bendA, r.BendA, 1e-6f, "bend A");
            Assert.AreEqual(bendB, r.BendB, 1e-6f, "bend B");
            r.Place(A, Axis, B, bAxis);
            for (int i = 0; i < 4 * 72; i++) r.Tick(A, Axis, B, bAxis, Dt);
            int last = r.Count - 1;
            Assert.Less(Vector3.Distance(r[1], leadA), 1e-5f, "lead A");
            Assert.Less(Vector3.Distance(r[last - 1], leadB), 1e-5f, "lead B");
            Vector3[] want = Hang(leadA, leadB, hang);
            for (int i = 1; i < last; i++)
                Assert.Less(DistanceToPolyline(r[i], want), 0.01f, "point " + i + " off the hang");
        }

        [Test]
        public void Rests_WithinACentimetre_OfTheHang()
        {
            var r = Rope();
            Run(r, 4f);
            Vector3[] hang = Hang(LeadA, LeadB, HangLength);
            float low = float.MaxValue, hangLow = float.MaxValue;
            for (int i = 1; i < r.Count - 1; i++)
            {
                Assert.Less(DistanceToPolyline(r[i], hang), 0.01f, "point " + i + " at " + r[i].ToString("F4"));
                low = Mathf.Min(low, r[i].y);
            }

            foreach (Vector3 q in hang) hangLow = Mathf.Min(hangLow, q.y);
            Assert.AreEqual(hangLow, low, 0.003f, "lowest point (sag) differs from the hang's");
        }

        [Test]
        public void NeverLonger_ThanItsLength_PlusTwoPercent()
        {
            var r = Rope();
            float worst = 0f;
            Run(r, 2f, Stomp, _ => worst = Mathf.Max(worst, r.FreeLength()));
            Run(r, 2f, _ => Vector3.zero, _ => worst = Mathf.Max(worst, r.FreeLength()));
            Assert.LessOrEqual(worst, HangLength * 1.02f, "stretched");
            Assert.Greater(r.FreeLength(), HangLength * 0.97f, "shrank at rest");
        }

        [Test]
        public void Ends_StayOnTheAnchors_ThroughAShakeAndAFold()
        {
            var r = Rope();
            for (int i = 0; i < 144; i++)
            {
                Vector3 o = Stomp(i * Dt);
                r.Tick(A + o, Axis, B + o, Axis, Dt);
                AssertOnAnchors(r, A + o, Axis, B + o, Axis, "shake tick " + i);
            }

            // A fold: end A turned 90 deg about +Z around a pivot 6 cm inboard; its axis (+Z) stays.
            Vector3 pivot = A + new Vector3(-0.06f, 0f, 0f);
            for (int i = 0; i <= 108; i++)
            {
                Vector3 a = pivot + Quaternion.AngleAxis(90f * i / 108f, Vector3.forward) * (A - pivot);
                r.Tick(a, Axis, B, Axis, Dt);
                AssertOnAnchors(r, a, Axis, B, Axis, "fold tick " + i);
            }

            // A port that turns its axis: end A pointing down.
            r.Tick(A, Vector3.down, B, Axis, Dt);
            AssertOnAnchors(r, A, Vector3.down, B, Axis, "turned port");
        }

        [Test]
        public void Swings_WhenShaken_ThenSettles()
        {
            var r = Rope();
            Run(r, 3f);
            Run(r, 1f, Stomp);
            Run(r, 0.25f);
            Vector3[] before = Points(r);
            float early = 0f;
            Run(r, 0.25f, _ => Vector3.zero, _ => { early = Mathf.Max(early, MaxSpeed(before, r, Dt)); before = Points(r); });
            Assert.Greater(early, 0.03f, "no swing after the shake (m/s)");

            // Damped: still (0.05 mm/s, the float floor) from 2.5 s after the shake. The length solve alone
            // bleeds energy too, but slower: undamped it still moves ~0.3 mm/s at 3 s.
            Run(r, 2f);
            float late = 0f;
            before = Points(r);
            Run(r, 1f, _ => Vector3.zero, _ => { late = Mathf.Max(late, MaxSpeed(before, r, Dt)); before = Points(r); });
            Assert.Less(late, 0.0001f, "still swinging 2.5 to 3.5 s after the shake (m/s)");
        }

        [Test]
        public void Stiff_NeverFoldsTighterThanItsMinBendRadius_Limp_Does()
        {
            // Squeeze the span to a third, as the fold does to the hose: a limp rope folds at a joint; a stiff
            // one (8 mm least bend, a 6.7 mm segment: at most ~48 deg a joint) bows instead.
            Vector3 near = A + (B - A) / 3f;
            float Worst(WireRope r)
            {
                Run(r, 1f);
                for (int i = 0; i < 216; i++) r.Tick(A, Axis, near, Axis, Dt);
                float worst = 0f;
                for (int i = 2; i < r.Count - 2; i++) worst = Mathf.Max(worst, Vector3.Angle(r[i] - r[i - 1], r[i + 1] - r[i]));
                return worst;
            }

            var stiff = new WireRope(0.107f, 0.012f) { MinBendRadius = 0.008f };
            stiff.Place(A, Axis, B, Axis);
            float seg = 0.107f / 16f;
            float limit = seg / 0.008f * Mathf.Rad2Deg;
            Assert.LessOrEqual(Worst(stiff), limit + 3f, "stiff rope folded");
            Assert.LessOrEqual(stiff.FreeLength(), 0.107f * 1.02f, "stiff rope stretched");

            var limp = new WireRope(0.107f, 0.012f);
            limp.Place(A, Axis, B, Axis);
            Assert.Greater(Worst(limp), limit + 3f, "setup: the squeeze doesn't fold even a limp rope");
        }

        [Test]
        public void ZeroNegativeOrNaNDt_ChangesNothing()
        {
            var r = Rope();
            Run(r, 1f);
            Vector3[] before = Points(r);
            r.Tick(A + Vector3.up, Axis, B, Axis, 0f);
            r.Tick(A + Vector3.up, Axis, B, Axis, -0.1f);
            r.Tick(A + Vector3.up, Axis, B, Axis, float.NaN);
            for (int i = 0; i < r.Count; i++) Assert.AreEqual(before[i], r[i], "point " + i);
        }

        [Test]
        public void LongFrame_IsSafe()
        {
            var r = Rope();
            Run(r, 1f);
            r.Tick(A, Axis, B, Axis, 1f);
            // A jump within the wire's reach (a jump that pulls the span past the length is Taut_...).
            Vector3 jumped = A + new Vector3(0.01f, 0.01f, 0f);
            r.Tick(jumped, Axis, B, Axis, 10f);
            for (int i = 0; i < r.Count; i++)
            {
                Assert.IsFalse(float.IsNaN(r[i].x) || float.IsInfinity(r[i].x) || float.IsNaN(r[i].y) || float.IsNaN(r[i].z), "point " + i);
            }

            Assert.LessOrEqual(r.FreeLength(), HangLength * 1.02f, "stretched by a long frame");
            AssertOnAnchors(r, jumped, Axis, B, Axis, "after a long frame");
        }

        [Test]
        public void Taut_WhenTheSpanIsLongerThanTheWire_StaysOnItsAnchors()
        {
            var r = Rope();
            Vector3 far = B + new Vector3(0.2f, 0f, 0f);
            Run(r, 0.1f);
            for (int i = 0; i < 72; i++) r.Tick(A, Axis, far, Axis, Dt);
            AssertOnAnchors(r, A, Axis, far, Axis, "pulled taut");
            for (int i = 0; i < r.Count; i++) Assert.IsFalse(float.IsNaN(r[i].x), "point " + i);
        }

        // Settings-screen plan Task 18d: the hatch's cables hang from ports 8 mm under the ceiling; a jolt (the
        // ports 4 cm out and down for three frames, then back) throws the loop up. Returns the highest free point's
        // height above the ceiling over the second after the jolt.
        static float Jolted(bool ceiling)
        {
            const float Top = 3.60f, Clear = 0.0055f;
            Vector3 roof = new Vector3(0f, Top - 0.008f, 0.16f), back = new Vector3(0f, 3.501f, 0.037f);   // the fitting's, screen down
            Vector3 out_ = new Vector3(0f, 0.62f, 0.78f);   // the tube's back port, up and out
            var r = new WireRope(0.256f, 0.012f, 14);   // the thin black wire's hang, limp
            r.Place(back, out_, roof, Vector3.down);
            void Tick(Vector3 o)
            {
                if (ceiling) r.SetCeiling(new Vector3(0f, Top, 0f), Vector3.up, Clear);
                r.Tick(back + o, out_, roof + o, Vector3.down, Dt);
            }

            for (int i = 0; i < 144; i++) Tick(Vector3.zero);
            for (int i = 0; i < 3; i++) Tick(new Vector3(0.04f, -0.04f, 0f));
            float high = float.MinValue;
            for (int i = 0; i < 72; i++)
            {
                Tick(Vector3.zero);
                for (int j = 0; j < r.Count; j++)
                    if (r.InvMass(j) > 0f) high = Mathf.Max(high, r[j].y - Top);
            }

            return high;
        }

        [Test]
        public void Ceiling_KeepsTheFreePointsUnderIt_ThroughAJolt()
        {
            float without = Jolted(false), with = Jolted(true);
            TestContext.WriteLine($"highest above the ceiling: {without * 1000f:F1} mm without, {with * 1000f:F1} mm with");
            Assert.Greater(without, 0f, "control: with no ceiling the jolt throws the wire through it");
            Assert.LessOrEqual(with, -0.0055f + 1e-4f, "with one, no free point closer to it than the clearance");
        }

        [Test]
        public void Ceiling_Cleared_LetsItRiseAgain()
        {
            var r = Rope();
            r.SetCeiling(A + new Vector3(0f, -0.5f, 0f), Vector3.up, 0f);   // far below: would pin the rope down
            r.ClearCeiling();
            Run(r, 1f);
            float low = float.MaxValue;
            for (int i = 0; i < r.Count; i++) low = Mathf.Min(low, r[i].y);
            Assert.Greater(low, A.y - 0.2f, "no ceiling once cleared: it hangs as before");
        }

        // Settings-screen plan Task 18d: the hatch's hoses hang from the tube's back, which faces up when the
        // screen is down, so their slack falls onto it. A rope between two ports over a box tilted 30 degrees
        // (the back cover, about), settled: the deepest a free point gets into the box grown by the clearance
        // (positive is in).
        static float IntoTheBox(bool box)
        {
            const float Clear = 0.0055f;
            var at = Matrix4x4.TRS(new Vector3(0f, 2.62f, 0.04f), Quaternion.Euler(30f, 0f, 0f), Vector3.one);
            Vector3 half = new Vector3(0.10f, 0.02f, 0.08f);
            Vector3 a = new Vector3(-0.06f, 2.70f, 0f), b = new Vector3(0.06f, 2.70f, 0.06f);
            var r = new WireRope(0.30f, 0.01f, 14);
            r.Place(a, Vector3.down, b, Vector3.down);
            Matrix4x4 to = at.inverse;
            float deepest = float.MinValue;
            for (int i = 0; i < 216; i++)
            {
                r.ClearBoxes();
                if (box) r.AddBox(at, Vector3.zero, half, Clear);
                r.Tick(a, Vector3.down, b, Vector3.down, Dt);
            }

            for (int j = 0; j < r.Count; j++)
            {
                if (r.InvMass(j) <= 0f) continue;
                Vector3 q = to.MultiplyPoint3x4(r[j]);
                float d = Mathf.Min(half.x + Clear - Mathf.Abs(q.x), Mathf.Min(half.y + Clear - Mathf.Abs(q.y), half.z + Clear - Mathf.Abs(q.z)));
                deepest = Mathf.Max(deepest, d);
            }

            return deepest;
        }

        [Test]
        public void Box_KeepsTheFreePointsOutOfIt()
        {
            float without = IntoTheBox(false), with = IntoTheBox(true);
            TestContext.WriteLine($"deepest into the box: {without * 1000f:F1} mm without, {with * 1000f:F1} mm with");
            Assert.Greater(without, 0.005f, "control: with no box the slack falls into it");
            Assert.LessOrEqual(with, 1e-4f, "with one, no free point in it or nearer than the clearance");
        }
    }
}
