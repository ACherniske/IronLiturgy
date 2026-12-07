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
    /// </summary>
    public sealed class WireLoom
    {
        const float MaxStep = 1f / 120f;
        const float MaxFrame = 0.1f;
        const int MaxSteps = 64;
        const int ExtraSweeps = 3;
        const float Settled = 0.0001f;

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
            float thinnest = float.MaxValue;
            for (int k = 0; k < n; k++)
            {
                _start[k] = new Vector3[ropes[k].Count];
                thinnest = Math.Min(thinnest, radii[k]);
            }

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

        /// <summary>The least surface gap between two ropes at the end of any tick since <see cref="ResetLeastGap"/>.</summary>
        public float LeastGap { get; private set; } = float.MaxValue;

        public void ResetLeastGap() => LeastGap = float.MaxValue;

        /// <summary>Rope k's ports for the next tick.</summary>
        public void SetEnds(int k, Vector3 a, Vector3 aAxis, Vector3 b, Vector3 bAxis)
        {
            _a[k] = a;
            _aAxis[k] = aAxis;
            _b[k] = b;
            _bAxis[k] = bAxis;
        }

        /// <summary>
        /// Advances every rope by <paramref name="dt"/> (at most 0.1 s) with its ports as last set.
        /// <paramref name="travel"/>: the most any port moved this frame against the chair (metres).
        /// </summary>
        public void Tick(float dt, float travel)
        {
            if (!(dt > 0f)) return;
            dt = Math.Min(dt, MaxFrame);
            int steps = (int)Math.Ceiling(dt / MaxStep);
            if (travel > 0f && !float.IsInfinity(travel)) steps = Math.Max(steps, (int)Math.Ceiling(travel / _maxTravel));
            steps = Math.Min(steps, MaxSteps);
            LastSteps = steps;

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
                // The lengths and the contacts solved in turn, a contact pass last: no rope's own pull ever has
                // the last word against a wire it rests on.
                for (int it = 0; it < Sweeps; it++)
                {
                    for (int k = 0; k < n; k++) _ropes[k].Relax();
                    Contacts = Pass(true);
                }

                // Under a hard pull one sweep can leave a pair pressed in where pushing its neighbour undid it:
                // a few more contact sweeps while anything is still in deeper than a tenth of a millimetre.
                for (int extra = 0; extra < ExtraSweeps && _deepest > Settled; extra++) Contacts = Pass(true);

                // Once the places are settled, friction, once a sub-step: a share of each touching pair's sliding.
                Contacts = Pass(true, true);
            }

            for (int k = 0; k < n; k++) _ropes[k].End();
            if (!Collide) Contacts = 0;
            Pass(false);
        }

        // Every pair of ropes whose boxes meet, every pair of their segments near enough: pushed apart if
        // resolve, else only measured (LeastGap). Returns the pairs within the skin.
        int Pass(bool resolve, bool speeds = false)
        {
            int n = _ropes.Length, contacts = 0;
            _deepest = 0f;
            for (int k = 0; k < n; k++) Box(k);
            for (int x = 0; x < n; x++)
            {
                for (int y = x + 1; y < n; y++)
                {
                    if (_max[x].x < _min[y].x || _max[y].x < _min[x].x || _max[x].y < _min[y].y || _max[y].y < _min[x].y
                        || _max[x].z < _min[y].z || _max[y].z < _min[x].z)
                    {
                        if (!resolve) LeastGap = Math.Min(LeastGap, Apart(x, y));
                        continue;
                    }

                    contacts += Pair(x, y, resolve, speeds);
                }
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

        // The surface gap between two ropes whose boxes don't meet: at least the boxes' gap.
        float Apart(int x, int y)
        {
            float dx = Math.Max(0f, Math.Max(_min[y].x - _max[x].x, _min[x].x - _max[y].x));
            float dy = Math.Max(0f, Math.Max(_min[y].y - _max[x].y, _min[x].y - _max[y].y));
            float dz = Math.Max(0f, Math.Max(_min[y].z - _max[x].z, _min[x].z - _max[y].z));
            return new Vector3(dx, dy, dz).magnitude + 2f * Skin;
        }

        int Pair(int x, int y, bool resolve, bool speeds)
        {
            WireRope ra = _ropes[x], rb = _ropes[y];
            float rr = _radii[x] + _radii[y];
            float reach = rr + Skin;
            int contacts = 0;
            float least = float.MaxValue;
            for (int i = 0; i + 1 < ra.Count; i++)
            {
                for (int j = 0; j + 1 < rb.Count; j++)
                {
                    float ia0 = ra.InvMass(i), ia1 = ra.InvMass(i + 1), ib0 = rb.InvMass(j), ib1 = rb.InvMass(j + 1);
                    if (resolve && ia0 + ia1 + ib0 + ib1 <= 0f) continue;   // four pinned points: nothing to move
                    Vector3 p0 = ra[i], p1 = ra[i + 1], q0 = rb[j], q1 = rb[j + 1];

                    // Far apart: the two segments' bounding spheres don't come within reach.
                    Vector3 mid = (p0 + p1 - q0 - q1) * 0.5f;
                    float near = ((p1 - p0).magnitude + (q1 - q0).magnitude) * 0.5f + reach;
                    if (mid.sqrMagnitude > near * near) continue;

                    Closest(p0, p1, q0, q1, out float s, out float t);
                    Vector3 pa = p0 + (p1 - p0) * s, pb = q0 + (q1 - q0) * t;
                    Vector3 d = pa - pb;
                    float dist = d.magnitude;
                    least = Math.Min(least, dist - rr);
                    if (dist >= reach) continue;
                    contacts++;
                    if (!resolve) continue;

                    // Which side each was on at the start of the sub-step: the same two spots then.
                    Vector3[] sa = _start[x], sb = _start[y];
                    Vector3 was = (sa[i] + (sa[i + 1] - sa[i]) * s) - (sb[j] + (sb[j + 1] - sb[j]) * t);
                    float wm = was.magnitude;
                    Vector3 nrm = wm > 1e-7f ? was / wm : dist > 1e-7f ? d / dist : Vector3.up;
                    float wa0 = 1f - s, wa1 = s, wb0 = 1f - t, wb1 = t;
                    float denom = wa0 * wa0 * ia0 + wa1 * wa1 * ia1 + wb0 * wb0 * ib0 + wb1 * wb1 * ib1;
                    if (denom < 1e-9f) continue;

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

                    if (!speeds) continue;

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
                }
            }

            if (!resolve) LeastGap = Math.Min(LeastGap, least);
            return contacts;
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
