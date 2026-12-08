using System;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// A side's live wires stepped together so they touch without passing through each other (pilot chair
    /// plan 2026-12-06, Task 4c; owner, 2026-12-07: "The wires can touch just not phase through each other
    /// or glitch out on each other"). Each sub-step every rope moves on (<see cref="WireRope.Move"/>); then
    /// its lengths (<see cref="WireRope.Relax"/>) and the contacts are solved in turn, a contact pass last:
    /// any two segments of different ropes closer than their radii are pushed apart, as capsules, so a thin
    /// wire cannot slip between two points of another. No pass-through: a close pair is pushed apart along
    /// the line between the same two spots at the start of the sub-step, so a pair that a long step carried
    /// across goes back to the side it was on; and the sub-steps are many enough that no port moves more
    /// than half the thinnest radius in one, counted against the chair (the caller's travel), so a walking
    /// mech costs no extra sub-steps. Past the cap (64 sub-steps, 48 mm of a thin wire's port travel in one
    /// frame) a pair can still jump clean through; Task 4d checks the fold stays under it.
    /// No buzz: a push counts as motion like the length solve's, so the two never pump speed into a wire by
    /// undoing each other, and a pushed pair is left with no closing speed of its own (inelastic, with no
    /// speed pass for it: owner, 2026-12-07). Once a sub-step, after the places, friction takes a share of
    /// each touching pair's sliding, relative to each other (a walking chair, which moves both, isn't
    /// fought). Nothing allocates after construction.
    /// Cost (Task 4d; owner, 2026-12-07: the contacts stuttered over Link, 28 ms frames): one search a
    /// frame lists the segment pairs within reach plus <see cref="Near"/> (every segment sorted along the
    /// loom's longest extent, so only those that overlap along it are tried), and the sweeps go over those
    /// only. A pair left off was farther than that, and while no point has moved half of Near since the
    /// list was made (less what the whole loom moved together) it cannot touch; past that the list is
    /// made again. And a slow frame buys at most three
    /// sub-steps (25 ms; the wires run a little behind past that), so it can't make the next frame slower; a
    /// port's travel still splits as above. The gaps are measured (<see cref="LeastGap"/>, a full search a
    /// tick) only from <see cref="ResetLeastGap"/> on: tests and probes ask; the game doesn't pay for it.
    /// </summary>
    public sealed class WireLoom
    {
        const float MaxStep = 1f / 120f;
        const float MaxFrame = 3f * MaxStep;        // a slow frame's sub-steps: three at most (owner, 2026-12-07)
        const int MaxSteps = 64;
        const int ExtraSweeps = 3;
        const float Settled = 0.0001f;

        /// <summary>The near list's margin past touching (metres): a point may move half this before the list is made again.</summary>
        public const float Near = 0.0015f;

        /// <summary>Whether the ropes touch at all (off: each hangs as if alone).</summary>
        public bool Collide = true;

        /// <summary>A pair within this of touching counts as a contact and gets friction; it is pushed only when pressed in (metres).</summary>
        public float Skin = 0.0002f;

        /// <summary>The share of two touching wires' sliding taken away each sub-step: a feel setting, judged in the headset (owner, 2026-12-07).</summary>
        public float Friction = 0.5f;

        /// <summary>
        /// Length solves and contact sweeps in turn, each sub-step. A lone rope's 3 leave a wire draped on
        /// another unconverged, so it rattles when the chair walks (66 mm/s jolts measured); 4 and more settle
        /// it (~0.6 mm/s); 6 for margin.
        /// </summary>
        public int Sweeps = 6;

        readonly WireRope[] _ropes;
        readonly float[] _radii;
        readonly Vector3[][] _start;              // each rope's points at the start of the sub-step
        readonly Vector3[] _a, _aAxis, _b, _bAxis;
        readonly Vector3[] _min, _max;            // each rope's bounding box, grown by its radius and the skin
        readonly float _maxTravel;
        readonly Vector3[][] _built;              // each rope's points when the near list was made
        readonly int[] _nx, _ny, _ni, _nj;        // the near list: rope x's segment i, rope y's segment j
        int _near;
        readonly int[] _segRope, _segIdx, _order;    // every segment of every rope, and their order along the axis
        readonly float[] _lo, _hi;                   // each segment's extent along the axis, grown by its reach
        readonly Vector3[] _mid;                     // each segment's middle
        readonly float[] _reach;                     // half its length plus its radius and half the margin
        readonly bool[] _pinned;                     // both its points pinned
        bool _measuring;
        float _deepest;                           // the deepest pair pushed in the last sweep

        /// <param name="ropes">The side's ropes, each placed.</param>
        /// <param name="radii">Each rope's radius (metres).</param>
        public WireLoom(WireRope[] ropes, float[] radii)
        {
            if (ropes == null || radii == null || ropes.Length != radii.Length)
            {
                throw new ArgumentException("one radius per rope");
            }

            _ropes = ropes;
            _radii = radii;
            int n = ropes.Length;
            _start = new Vector3[n][];
            _built = new Vector3[n][];
            float thinnest = float.MaxValue;
            int pairs = 0;
            for (int k = 0; k < n; k++)
            {
                _start[k] = new Vector3[ropes[k].Count];
                _built[k] = new Vector3[ropes[k].Count];
                thinnest = Math.Min(thinnest, radii[k]);
                for (int y = k + 1; y < n; y++) pairs += (ropes[k].Count - 1) * (ropes[y].Count - 1);
            }

            int segs = 0;
            for (int k = 0; k < n; k++) segs += ropes[k].Count - 1;
            _segRope = new int[segs];
            _segIdx = new int[segs];
            _order = new int[segs];
            _lo = new float[segs];
            _hi = new float[segs];
            _mid = new Vector3[segs];
            _reach = new float[segs];
            _pinned = new bool[segs];
            for (int k = 0, c = 0; k < n; k++)
            {
                for (int i = 0; i + 1 < ropes[k].Count; i++, c++)
                {
                    _segRope[c] = k;
                    _segIdx[c] = i;
                    _order[c] = c;
                }
            }

            _nx = new int[pairs];
            _ny = new int[pairs];
            _ni = new int[pairs];
            _nj = new int[pairs];

            _a = new Vector3[n];
            _aAxis = new Vector3[n];
            _b = new Vector3[n];
            _bAxis = new Vector3[n];
            _min = new Vector3[n];
            _max = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                int last = ropes[k].Count - 1;
                _a[k] = ropes[k][0];
                _aAxis[k] = ropes[k][1] - ropes[k][0];
                _b[k] = ropes[k][last];
                _bAxis[k] = ropes[k][last - 1] - ropes[k][last];
            }

            _maxTravel = n > 0 ? Math.Max(1e-5f, thinnest / 2f) : 1f;
        }

        /// <summary>Sub-steps in the last tick.</summary>
        public int LastSteps { get; private set; }

        /// <summary>Segment pairs within the skin of touching at the last sub-step.</summary>
        public int Contacts { get; private set; }

        /// <summary>Segment pairs looked at in the last tick, by every search and sweep (the contact cost).</summary>
        public int SegmentTests { get; private set; }

        /// <summary>The least surface gap between two ropes at the end of any tick since <see cref="ResetLeastGap"/> (before it, not measured).</summary>
        public float LeastGap { get; private set; } = float.MaxValue;

        /// <summary>Starts (or starts again) measuring <see cref="LeastGap"/>: a full search each tick from now on.</summary>
        public void ResetLeastGap()
        {
            LeastGap = float.MaxValue;
            _measuring = true;
        }

        /// <summary>Rope k's ports for the next tick.</summary>
        public void SetEnds(int k, Vector3 a, Vector3 aAxis, Vector3 b, Vector3 bAxis)
        {
            _a[k] = a;
            _aAxis[k] = aAxis;
            _b[k] = b;
            _bAxis[k] = bAxis;
        }

        /// <summary>
        /// Advances every rope by <paramref name="dt"/> with its ports as last set (past 25 ms, 25 ms of it).
        /// <paramref name="travel"/>: the most any port moved this frame against the chair (metres).
        /// </summary>
        public void Tick(float dt, float travel)
        {
            if (!(dt > 0f)) return;
            dt = Math.Min(dt, MaxFrame);
            int steps = (int)Math.Ceiling(dt / MaxStep - 1e-4f);   // 3 x MaxStep is three, not a float's four
            if (travel > 0f && !float.IsInfinity(travel)) steps = Math.Max(steps, (int)Math.Ceiling(travel / _maxTravel));
            steps = Math.Min(steps, MaxSteps);
            LastSteps = steps;
            SegmentTests = 0;

            int n = _ropes.Length;
            for (int k = 0; k < n; k++) _ropes[k].Begin(_a[k], _aAxis[k], _b[k], _bAxis[k], dt, steps);
            for (int s = 1; s <= steps; s++)
            {
                for (int k = 0; k < n; k++)
                {
                    WireRope r = _ropes[k];
                    Vector3[] st = _start[k];
                    for (int i = 0; i < st.Length; i++) st[i] = r[i];
                    if (Collide) r.Move(s); else r.Step(s);
                }

                if (!Collide) continue;
                if (s == 1 || Drifted()) Build();

                // The lengths and the contacts solved in turn, a contact pass last: no rope's own pull ever has
                // the last word against a wire it rests on.
                for (int it = 0; it < Sweeps; it++)
                {
                    for (int k = 0; k < n; k++) _ropes[k].Relax();
                    Contacts = Sweep(false);
                }

                // Under a hard pull one sweep can leave a pair pressed in where pushing its neighbour undid it:
                // a few more contact sweeps while anything is still in deeper than a tenth of a millimetre.
                for (int extra = 0; extra < ExtraSweeps && _deepest > Settled; extra++) Contacts = Sweep(false);

                // Once the places are settled, friction, once a sub-step: a share of each touching pair's sliding.
                Contacts = Sweep(true);
            }

            for (int k = 0; k < n; k++) _ropes[k].End();
            if (!Collide) Contacts = 0;
            if (_measuring) Measure();
        }

        // The end of a tick: every pair of ropes whose boxes meet, every pair of their segments, measured
        // (LeastGap), nothing moved.
        void Measure()
        {
            int n = _ropes.Length;
            for (int k = 0; k < n; k++) Box(k);
            for (int x = 0; x < n; x++)
            {
                for (int y = x + 1; y < n; y++)
                {
                    if (Apart(x, y, out float gap))
                    {
                        LeastGap = Math.Min(LeastGap, gap);
                        continue;
                    }

                    WireRope ra = _ropes[x], rb = _ropes[y];
                    float rr = _radii[x] + _radii[y], least = float.MaxValue;
                    for (int i = 0; i + 1 < ra.Count; i++)
                    {
                        for (int j = 0; j + 1 < rb.Count; j++) Seg(x, y, i, j, rr, false, false, ref least);
                    }

                    LeastGap = Math.Min(LeastGap, least);
                }
            }
        }

        // The near list made afresh: every segment pair of two ropes within reach plus Near (the four points
        // not all pinned), and each rope's points kept to measure how far they move after. Sort and sweep: the
        // segments ordered along the axis the ropes spread farthest on (insertion sort: last time's order is
        // nearly right), and only pairs that overlap along it tried.
        void Build()
        {
            int n = _ropes.Length;
            _near = 0;
            if (n == 0) return;
            Vector3 lo = _ropes[0][0], hi = lo;
            for (int k = 0; k < n; k++)
            {
                WireRope r = _ropes[k];
                Vector3[] b = _built[k];
                for (int i = 0; i < b.Length; i++)
                {
                    b[i] = r[i];
                    lo = Vector3.Min(lo, b[i]);
                    hi = Vector3.Max(hi, b[i]);
                }
            }

            Vector3 size = hi - lo;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int segs = _order.Length;
            for (int c = 0; c < segs; c++)
            {
                int k = _segRope[c], i = _segIdx[c];
                Vector3 p0 = _built[k][i], p1 = _built[k][i + 1];
                float a = p0[axis], b = p1[axis], g = _radii[k] + (Skin + Near) / 2f;
                _lo[c] = Math.Min(a, b) - g;
                _hi[c] = Math.Max(a, b) + g;
                _mid[c] = (p0 + p1) * 0.5f;
                _reach[c] = (p1 - p0).magnitude * 0.5f + g;   // half its length, and its share of the margin
                _pinned[c] = _ropes[k].InvMass(i) + _ropes[k].InvMass(i + 1) <= 0f;
            }

            for (int c = 1; c < segs; c++)
            {
                int o = _order[c], d = c - 1;
                float key = _lo[o];
                for (; d >= 0 && _lo[_order[d]] > key; d--) _order[d + 1] = _order[d];
                _order[d + 1] = o;
            }

            for (int c = 0; c < segs; c++)
            {
                int oa = _order[c];
                for (int e = c + 1; e < segs; e++)
                {
                    int ob = _order[e];
                    if (_lo[ob] > _hi[oa]) break;
                    if (_segRope[oa] == _segRope[ob] || (_pinned[oa] && _pinned[ob])) continue;
                    SegmentTests++;
                    float far = _reach[oa] + _reach[ob];
                    if ((_mid[oa] - _mid[ob]).sqrMagnitude > far * far) continue;   // bounding spheres apart
                    bool swap = _segRope[oa] > _segRope[ob];
                    int x = swap ? _segRope[ob] : _segRope[oa], y = swap ? _segRope[oa] : _segRope[ob];
                    int i = swap ? _segIdx[ob] : _segIdx[oa], j = swap ? _segIdx[oa] : _segIdx[ob];
                    WireRope ra = _ropes[x], rb = _ropes[y];
                    Vector3 p0 = ra[i], p1 = ra[i + 1], q0 = rb[j], q1 = rb[j + 1];
                    float within = _radii[x] + _radii[y] + Skin + Near;
                    Closest(p0, p1, q0, q1, out float s, out float t);
                    if ((p0 + (p1 - p0) * s - q0 - (q1 - q0) * t).sqrMagnitude >= within * within) continue;
                    _nx[_near] = x;
                    _ny[_near] = y;
                    _ni[_near] = i;
                    _nj[_near] = j;
                    _near++;
                }
            }

            // Solved in a fixed order (rope, rope, segment, segment), not the sweep's, which shifts as the wires
            // move: a changing order changes the solve's answer a little each frame, a buzz (measured 8 mm/s).
            for (int c = 1; c < _near; c++)
            {
                int x = _nx[c], y = _ny[c], i = _ni[c], j = _nj[c], d = c - 1;
                for (; d >= 0 && Later(_nx[d], _ny[d], _ni[d], _nj[d], x, y, i, j); d--)
                {
                    _nx[d + 1] = _nx[d];
                    _ny[d + 1] = _ny[d];
                    _ni[d + 1] = _ni[d];
                    _nj[d + 1] = _nj[d];
                }

                _nx[d + 1] = x;
                _ny[d + 1] = y;
                _ni[d + 1] = i;
                _nj[d + 1] = j;
            }
        }

        static bool Later(int x0, int y0, int i0, int j0, int x1, int y1, int i1, int j1)
            => x0 != x1 ? x0 > x1 : y0 != y1 ? y0 > y1 : i0 != i1 ? i0 > i1 : j0 > j1;

        // Whether any rope point has moved half of Near since the near list was made, not counting what the
        // whole loom moved together (the mean of the pinned points' moves: a walking chair carries every wire
        // alike, which changes no gap). A gap closes by at most two points' own moves, so an unlisted pair,
        // Near past reach when listed, can't yet touch.
        bool Drifted()
        {
            const float Half = Near / 2f;
            int n = _ropes.Length, pins = 0;
            Vector3 common = Vector3.zero;
            for (int k = 0; k < n; k++)
            {
                WireRope r = _ropes[k];
                Vector3[] b = _built[k];
                int last = b.Length - 1;
                common += r[0] - b[0] + (r[1] - b[1]) + (r[last - 1] - b[last - 1]) + (r[last] - b[last]);
                pins += 4;
            }

            if (pins > 0) common /= pins;
            for (int k = 0; k < n; k++)
            {
                WireRope r = _ropes[k];
                Vector3[] b = _built[k];
                for (int i = 0; i < b.Length; i++)
                {
                    if ((r[i] - b[i] - common).sqrMagnitude > Half * Half) return true;
                }
            }

            return false;
        }

        // One contact sweep over the near list (made again first if a point has drifted too far): close pairs
        // pushed apart; with speeds, friction too. Returns the pairs within the skin.
        int Sweep(bool speeds)
        {
            if (Drifted()) Build();
            _deepest = 0f;
            int contacts = 0;
            float least = 0f;
            for (int c = 0; c < _near; c++)
            {
                int x = _nx[c], y = _ny[c];
                contacts += Seg(x, y, _ni[c], _nj[c], _radii[x] + _radii[y], true, speeds, ref least);
            }

            return contacts;
        }

        void Box(int k)
        {
            WireRope r = _ropes[k];
            Vector3 lo = r[0], hi = r[0];
            for (int i = 1; i < r.Count; i++)
            {
                lo = Vector3.Min(lo, r[i]);
                hi = Vector3.Max(hi, r[i]);
            }

            Vector3 g = Vector3.one * (_radii[k] + Skin);
            _min[k] = lo - g;
            _max[k] = hi + g;
        }

        // Whether two ropes' boxes don't meet; if so, gap is at least their surface gap (the boxes' gap).
        bool Apart(int x, int y, out float gap)
        {
            gap = 0f;
            if (!(_max[x].x < _min[y].x || _max[y].x < _min[x].x || _max[x].y < _min[y].y || _max[y].y < _min[x].y
                  || _max[x].z < _min[y].z || _max[y].z < _min[x].z)) return false;
            float dx = Math.Max(0f, Math.Max(_min[y].x - _max[x].x, _min[x].x - _max[y].x));
            float dy = Math.Max(0f, Math.Max(_min[y].y - _max[x].y, _min[x].y - _max[y].y));
            float dz = Math.Max(0f, Math.Max(_min[y].z - _max[x].z, _min[x].z - _max[y].z));
            gap = new Vector3(dx, dy, dz).magnitude + 2f * Skin;
            return true;
        }

        // Segment i of rope x against segment j of rope y: measured into least; if resolve, pushed apart when
        // pressed in, and with speeds, friction. Returns 1 if within the skin of touching.
        int Seg(int x, int y, int i, int j, float rr, bool resolve, bool speeds, ref float least)
        {
            SegmentTests++;
            WireRope ra = _ropes[x], rb = _ropes[y];
            float reach = rr + Skin;
            float ia0 = ra.InvMass(i), ia1 = ra.InvMass(i + 1), ib0 = rb.InvMass(j), ib1 = rb.InvMass(j + 1);
            if (resolve && ia0 + ia1 + ib0 + ib1 <= 0f) return 0;   // four pinned points: nothing to move
            Vector3 p0 = ra[i], p1 = ra[i + 1], q0 = rb[j], q1 = rb[j + 1];

            // Far apart: the two segments' bounding spheres don't come within reach.
            Vector3 mid = (p0 + p1 - q0 - q1) * 0.5f;
            float near = ((p1 - p0).magnitude + (q1 - q0).magnitude) * 0.5f + reach;
            if (mid.sqrMagnitude > near * near) return 0;

            Closest(p0, p1, q0, q1, out float s, out float t);
            Vector3 pa = p0 + (p1 - p0) * s, pb = q0 + (q1 - q0) * t;
            Vector3 d = pa - pb;
            float dist = d.magnitude;
            least = Math.Min(least, dist - rr);
            if (dist >= reach) return 0;
            if (!resolve) return 1;

            // Which side each was on at the start of the sub-step: the same two spots then.
            Vector3[] sa = _start[x], sb = _start[y];
            Vector3 was = (sa[i] + (sa[i + 1] - sa[i]) * s) - (sb[j] + (sb[j + 1] - sb[j]) * t);
            float wm = was.magnitude;
            Vector3 nrm = wm > 1e-7f ? was / wm : dist > 1e-7f ? d / dist : Vector3.up;
            float wa0 = 1f - s, wa1 = s, wb0 = 1f - t, wb1 = t;
            float denom = wa0 * wa0 * ia0 + wa1 * wa1 * ia1 + wb0 * wb0 * ib0 + wb1 * wb1 * ib1;
            if (denom < 1e-9f) return 1;

            // Places: pressed in (or carried across) -> pushed back out to touching, along the side it
            // was on; resting inside the skin -> left alone.
            float c = Vector3.Dot(d, nrm) - rr;
            if (c < 0f)
            {
                _deepest = Math.Max(_deepest, -c);
                Vector3 push = nrm * (-c / denom);
                ra.Push(i, push * wa0);
                ra.Push(i + 1, push * wa1);
                rb.Push(j, -push * wb0);
                rb.Push(j + 1, -push * wb1);
            }

            if (!speeds) return 1;

            // Friction, relative to each other (not the world, which a walking mech moves): a share of the
            // pair's sliding taken away. Their closing speed needs nothing: the push above left none.
            Vector3 va = ra.Velocity(i) * wa0 + ra.Velocity(i + 1) * wa1;
            Vector3 vb = rb.Velocity(j) * wb0 + rb.Velocity(j + 1) * wb1;
            Vector3 rel = va - vb;
            Vector3 slide = (rel - nrm * Vector3.Dot(rel, nrm)) * (Friction / denom);
            ra.Slow(i, slide * wa0);
            ra.Slow(i + 1, slide * wa1);
            rb.Slow(j, -slide * wb0);
            rb.Slow(j + 1, -slide * wb1);
            return 1;
        }

        // The closest points between segments p0-p1 and q0-q1, as fractions along each (Ericson, Real-Time
        // Collision Detection 5.1.9).
        static void Closest(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1, out float s, out float t)
        {
            Vector3 d1 = p1 - p0, d2 = q1 - q0, r = p0 - q0;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            if (a <= 1e-12f && e <= 1e-12f)
            {
                s = t = 0f;
                return;
            }

            if (a <= 1e-12f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
                return;
            }

            float c = Vector3.Dot(d1, r);
            if (e <= 1e-12f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
                return;
            }

            float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
            s = denom > 1e-12f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
            t = (b * s + f) / e;
            if (t < 0f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else if (t > 1f)
            {
                t = 1f;
                s = Mathf.Clamp01((b - c) / a);
            }
        }
    }
}
