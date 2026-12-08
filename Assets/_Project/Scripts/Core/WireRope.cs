using System;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// A live wire's rope (pilot chair plan 2026-12-06, Task 4b): Verlet points under gravity, pinned
    /// at both ports. Each end leaves its port straight along the port's axis for its lead (<see cref="BendA"/>, <see cref="BendB"/>)
    /// (both points pinned, owner ruling 2026-12-07: no wire meets its boot sideways), then hangs over
    /// <see cref="HangLength"/>, split into equal segments. The segments are held at their length by a
    /// direct solve (a chain's length constraints make a tridiagonal system, solved whole each iteration
    /// in O(n), the Thomas algorithm), so the rope neither stretches under gravity or a jolt nor rests off
    /// the checker's hang, as a few sweeps of one constraint at a time would on a chain this long. Limp
    /// by default; <see cref="MinBendRadius"/> stiffens a thick hose so it never folds tighter than that
    /// (each free joint's neighbours held apart before the length solve). The turn out of each port is
    /// not the rope's: the tube (LiveWire) rounds it. Damped so a shake
    /// dies in a second or two. Stepped in sub-steps of at most 1/120 s; a frame longer than 0.1 s counts
    /// as 0.1 s; a zero, negative or NaN dt changes nothing. Nothing allocates after construction.
    /// </summary>
    public sealed class WireRope
    {
        const float MaxStep = 1f / 120f;
        const float MaxFrame = 0.1f;

        /// <summary>Gravity, world space (m/s^2).</summary>
        public Vector3 Gravity = new Vector3(0f, -9.81f, 0f);

        /// <summary>Velocity damping per second.</summary>
        public float Damping = 2.5f;

        /// <summary>
        /// The tightest bend the hanging part may take (metres); 0 is limp. Each free joint turns at most a
        /// segment / this (radians), the leads' joints excepted.
        /// </summary>
        public float MinBendRadius
        {
            get => _minBend;
            set
            {
                _minBend = Math.Max(0f, value);
                float turn = _minBend > 0f ? Math.Min(_seg / _minBend, Mathf.PI) : Mathf.PI;
                _minSkip = 2f * _seg * Mathf.Cos(turn / 2f);   // the neighbours' least distance
            }
        }

        readonly Vector3[] _p;
        readonly Vector3[] _prev;
        readonly float _seg;         // each hanging segment's length
        // The solve's buffers, one per hanging segment j (points j + 1 to j + 2).
        readonly Vector3[] _dir;
        readonly float[] _diag, _off, _rhs, _c, _lam;
        Vector3 _a, _aLead, _b, _bLead;
        bool _placed;
        // A frame stepped in sub-steps: the pins at its start, the sub-steps, each one's damping and fall.
        Vector3 _a0, _aL0, _b0, _bL0;
        int _steps = 1;
        float _keep = 1f;
        Vector3 _fall;
        float _minBend;
        float _minSkip;
        bool _ceiling;
        Vector3 _cPoint, _cUp;
        float _cClear;
        readonly Matrix4x4[] _boxFrom = new Matrix4x4[MaxBoxes], _boxTo = new Matrix4x4[MaxBoxes];
        readonly Vector3[] _boxCentre = new Vector3[MaxBoxes], _boxHalf = new Vector3[MaxBoxes];
        int _boxes;

        /// <param name="hangLength">The hanging part's length, lead to lead.</param>
        /// <param name="bend">How far each end runs straight out of its port before it hangs.</param>
        /// <param name="segments">Segments in the hanging part.</param>
        public WireRope(float hangLength, float bend, int segments = 16) : this(hangLength, bend, bend, segments)
        {
        }

        /// <param name="hangLength">The hanging part's length, lead to lead.</param>
        /// <param name="bendA">How far end A runs straight out of its port before it hangs.</param>
        /// <param name="bendB">The same for end B (Task 4d: the P-clip's short leads, the plate's graded).</param>
        /// <param name="segments">Segments in the hanging part.</param>
        public WireRope(float hangLength, float bendA, float bendB, int segments = 16)
        {
            HangLength = hangLength;
            BendA = bendA;
            BendB = bendB;
            segments = Math.Max(2, segments);
            int n = segments + 3;
            _p = new Vector3[n];
            _prev = new Vector3[n];
            _seg = hangLength / segments;
            _dir = new Vector3[segments];
            _diag = new float[segments];
            _off = new float[segments];
            _rhs = new float[segments];
            _c = new float[segments];
            _lam = new float[segments];
        }

        public float HangLength { get; }

        /// <summary>End A's lead (the same as B's unless the rope was made with two).</summary>
        public float Bend => BendA;

        public float BendA { get; }

        public float BendB { get; }

        /// <summary>Points, port A first: 0 the port, 1 its lead, ..., Count - 2 B's lead, Count - 1 B's port.</summary>
        public int Count => _p.Length;

        public Vector3 this[int i] => _p[i];

        /// <summary>The hanging part's length as it is now, lead to lead.</summary>
        public float FreeLength()
        {
            float s = 0f;
            for (int i = 1; i < _p.Length - 2; i++) s += Vector3.Distance(_p[i], _p[i + 1]);
            return s;
        }

        /// <summary>Puts the rope at rest between the ports: the hanging part on a parabola of its length.</summary>
        public void Place(Vector3 a, Vector3 aAxis, Vector3 b, Vector3 bAxis)
        {
            Pins(a, aAxis, b, bAxis);
            int n = _p.Length;
            float sag = SagFor(_aLead, _bLead);
            for (int i = 1; i < n - 1; i++)
            {
                float u = (i - 1) / (float)(n - 3);
                _p[i] = Vector3.Lerp(_aLead, _bLead, u) + new Vector3(0f, -4f * sag * u * (1f - u), 0f);
            }

            _p[0] = _a;
            _p[1] = _aLead;
            _p[n - 2] = _bLead;
            _p[n - 1] = _b;
            Array.Copy(_p, _prev, n);
            _placed = true;
        }

        /// <summary>Advances the rope by <paramref name="dt"/> with the ports where they are now.</summary>
        public void Tick(Vector3 a, Vector3 aAxis, Vector3 b, Vector3 bAxis, float dt)
        {
            if (!(dt > 0f)) return;
            int steps = (int)Math.Ceiling(Math.Min(dt, MaxFrame) / MaxStep);
            Begin(a, aAxis, b, bAxis, dt, steps);
            for (int s = 1; s <= steps; s++) Step(s);
            End();
        }

        /// <summary>
        /// Starts a frame stepped from outside (a WireLoom): the ports where they are now, dt (at most 0.1 s)
        /// split into <paramref name="steps"/> sub-steps. Then <see cref="Step"/> 1 to steps, then <see cref="End"/>.
        /// </summary>
        public void Begin(Vector3 a, Vector3 aAxis, Vector3 b, Vector3 bAxis, float dt, int steps)
        {
            if (!_placed)
            {
                Place(a, aAxis, b, bAxis);
            }

            _a0 = _a;
            _aL0 = _aLead;
            _b0 = _b;
            _bL0 = _bLead;
            Pins(a, aAxis, b, bAxis);
            _steps = Math.Max(1, steps);
            float h = Math.Min(dt, MaxFrame) / _steps;
            _keep = Mathf.Exp(-Damping * h);
            _fall = Gravity * (h * h);
        }

        /// <summary>Sub-step s (1 to steps): <see cref="Move"/>, then the lengths solved (<see cref="Iterations"/> relaxes).</summary>
        public void Step(int s)
        {
            Move(s);
            for (int k = 0; k < Iterations; k++) Relax();
        }

        /// <summary>The solve passes in a sub-step (a WireLoom puts its contacts between them).</summary>
        public const int Iterations = 3;

        /// <summary>Sub-step s's motion only: the pins lerped toward where they are now, the free points moved on under gravity and damping.</summary>
        public void Move(int s)
        {
            int n = _p.Length;
            float u = s / (float)_steps;
            _prev[0] = _p[0];
            _prev[1] = _p[1];
            _prev[n - 2] = _p[n - 2];
            _prev[n - 1] = _p[n - 1];
            _p[0] = Vector3.Lerp(_a0, _a, u);
            _p[1] = Vector3.Lerp(_aL0, _aLead, u);
            _p[n - 2] = Vector3.Lerp(_bL0, _bLead, u);
            _p[n - 1] = Vector3.Lerp(_b0, _b, u);
            for (int i = 2; i < n - 2; i++)
            {
                Vector3 p = _p[i];
                _p[i] = p + (p - _prev[i]) * _keep + _fall;
                _prev[i] = p;
            }
        }

        /// <summary>One stiffening and length solve (a WireLoom runs one more after its contacts).</summary>
        public void Relax()
        {
            if (_minBend > 0f) Stiffen();
            Solve();
            if (_ceiling) Ceil();
            if (_boxes > 0) Boxes();
        }

        /// <summary>Ends a frame stepped from outside: the pins exactly on the ports, a NaN never kept.</summary>
        public void End()
        {
            if (!Finite())
            {
                Place(_a, _aLead - _a, _b, _bLead - _b);   // never seen; a NaN would stay forever
            }

            int n = _p.Length;
            _prev[0] = _p[0];
            _prev[1] = _p[1];
            _prev[n - 2] = _p[n - 2];
            _prev[n - 1] = _p[n - 1];
        }

        /// <summary>
        /// Moves point i by d times its inverse mass (a pinned point never moves), as the length solve moves
        /// points: the move counts as motion this sub-step. A contact's speeds are the caller's to settle
        /// afterwards (<see cref="Slow"/>).
        /// </summary>
        public void Push(int i, Vector3 d)
        {
            float w = InvMass(i);
            if (w > 0f) _p[i] += d * w;
        }

        /// <summary>Takes v times its inverse mass off point i's motion this sub-step (a contact's friction).</summary>
        public void Slow(int i, Vector3 v)
        {
            float w = InvMass(i);
            if (w > 0f) _prev[i] += v * w;
        }

        /// <summary>Point i's motion so far this sub-step (its velocity times the sub-step).</summary>
        public Vector3 Velocity(int i) => _p[i] - _prev[i];

        /// <summary>Point i's inverse mass: 0 on the two ports and their leads, 1 elsewhere.</summary>
        public float InvMass(int i) => Mass(i, _p.Length);

        void Pins(Vector3 a, Vector3 aAxis, Vector3 b, Vector3 bAxis)
        {
            _a = a;
            _b = b;
            _aLead = a + Unit(aAxis) * BendA;
            _bLead = b + Unit(bAxis) * BendB;
        }

        static Vector3 Unit(Vector3 v)
        {
            float m = v.magnitude;
            return m > 1e-6f ? v / m : Vector3.forward;
        }

        /// <summary>
        /// A plane the free points stay under (settings-screen plan Task 18d: the hatch's cables hang 8 mm under
        /// the ceiling): through <paramref name="point"/>, <paramref name="up"/> out of the cabin, each free point
        /// kept <paramref name="clearance"/> (the tube's radius) below it, its motion into it stopped. World space;
        /// set it each frame the plane moves. The ports and their leads are the caller's to place under it.
        /// </summary>
        public void SetCeiling(Vector3 point, Vector3 up, float clearance)
        {
            _ceiling = true;
            _cPoint = point;
            _cUp = up.normalized;
            _cClear = Math.Max(0f, clearance);
        }

        /// <summary>No ceiling (the default).</summary>
        public void ClearCeiling() => _ceiling = false;

        /// <summary>The most boxes <see cref="AddBox"/> keeps; more are ignored.</summary>
        public const int MaxBoxes = 4;

        /// <summary>No boxes (the default; a caller whose boxes move clears and adds them each frame).</summary>
        public void ClearBoxes() => _boxes = 0;

        /// <summary>
        /// A box the free points stay out of (settings-screen plan Task 18d: the hatch's hoses rest on the tube's
        /// back, not through it): <paramref name="centre"/> and <paramref name="half"/> its extents in the frame
        /// <paramref name="localToWorld"/> maps to world space (rotation and translation; unit scale), grown by
        /// <paramref name="clearance"/> (the tube's radius). A point inside goes out the nearest face, its motion
        /// into that face stopped. At most <see cref="MaxBoxes"/>.
        /// </summary>
        public void AddBox(Matrix4x4 localToWorld, Vector3 centre, Vector3 half, float clearance)
        {
            if (_boxes >= MaxBoxes) return;
            _boxFrom[_boxes] = localToWorld;
            _boxTo[_boxes] = localToWorld.inverse;
            _boxCentre[_boxes] = centre;
            _boxHalf[_boxes] = half + Vector3.one * Math.Max(0f, clearance);
            _boxes++;
        }

        void Boxes()
        {
            int n = _p.Length;
            for (int k = 0; k < _boxes; k++)
            {
                Matrix4x4 to = _boxTo[k], from = _boxFrom[k];
                Vector3 c = _boxCentre[k], e = _boxHalf[k];
                for (int i = 2; i < n - 2; i++)
                {
                    Vector3 q = to.MultiplyPoint3x4(_p[i]) - c;
                    float dx = e.x - Math.Abs(q.x), dy = e.y - Math.Abs(q.y), dz = e.z - Math.Abs(q.z);
                    if (dx <= 0f || dy <= 0f || dz <= 0f) continue;
                    Vector3 face;
                    if (dx <= dy && dx <= dz) { face = new Vector3(q.x < 0f ? -1f : 1f, 0f, 0f); q.x = face.x * e.x; }
                    else if (dy <= dz) { face = new Vector3(0f, q.y < 0f ? -1f : 1f, 0f); q.y = face.y * e.y; }
                    else { face = new Vector3(0f, 0f, q.z < 0f ? -1f : 1f); q.z = face.z * e.z; }
                    _p[i] = from.MultiplyPoint3x4(q + c);
                    Vector3 outward = from.MultiplyVector(face);
                    float into = Vector3.Dot(_p[i] - _prev[i], outward);
                    if (into < 0f) _prev[i] += outward * into;   // it stops on the face, no bounce
                }
            }
        }

        void Ceil()
        {
            int n = _p.Length;
            for (int i = 2; i < n - 2; i++)
            {
                float d = Vector3.Dot(_p[i] - _cPoint, _cUp) + _cClear;
                if (d <= 0f) continue;
                _p[i] -= _cUp * d;
                float into = Vector3.Dot(_p[i] - _prev[i], _cUp);
                if (into > 0f) _prev[i] += _cUp * into;   // it stops against the ceiling, no bounce
            }
        }

        static float Mass(int i, int n) => i <= 1 || i >= n - 2 ? 0f : 1f;   // inverse mass: leads pinned

        bool Finite()
        {
            for (int i = 0; i < _p.Length; i++)
            {
                float v = _p[i].x + _p[i].y + _p[i].z;
                if (float.IsNaN(v) || float.IsInfinity(v)) return false;
            }

            return true;
        }

        // Each free joint (points 2 to Count - 3) turned no more than the least bend allows: its neighbours
        // pushed apart to _minSkip, a lead never moved.
        void Stiffen()
        {
            int n = _p.Length;
            for (int i = 2; i < n - 2; i++)
            {
                Vector3 d = _p[i + 1] - _p[i - 1];
                float m = d.magnitude;
                if (m >= _minSkip || m < 1e-9f) continue;
                Vector3 fix = d * ((_minSkip - m) / m);
                float wa = Mass(i - 1, n), wb = Mass(i + 1, n), w = wa + wb;
                if (w <= 0f) continue;
                _p[i - 1] -= fix * (wa / w);
                _p[i + 1] += fix * (wb / w);
            }
        }

        // One Newton step on every hanging segment's length at once: (J W J^T) lambda = -C, tridiagonal,
        // since each segment shares a point only with the next; then each point moves by W J^T lambda.
        void Solve()
        {
            int n = _p.Length, k = _dir.Length;
            for (int j = 0; j < k; j++)
            {
                Vector3 v = _p[j + 2] - _p[j + 1];
                float m = v.magnitude;
                _dir[j] = m > 1e-9f ? v / m : Vector3.down;
                _rhs[j] = _seg - m;
                _diag[j] = Mass(j + 1, n) + Mass(j + 2, n);
            }

            for (int j = 0; j + 1 < k; j++) _off[j] = -Mass(j + 2, n) * Vector3.Dot(_dir[j], _dir[j + 1]);

            // Thomas: forward sweep (_c the modified upper diagonal, _lam the modified right side), back substitution.
            _c[0] = k > 1 ? _off[0] / _diag[0] : 0f;
            _lam[0] = _rhs[0] / _diag[0];
            for (int j = 1; j < k; j++)
            {
                float m = _diag[j] - _off[j - 1] * _c[j - 1];
                if (Math.Abs(m) < 1e-9f) m = 1e-9f;
                _c[j] = j + 1 < k ? _off[j] / m : 0f;
                _lam[j] = (_rhs[j] - _off[j - 1] * _lam[j - 1]) / m;
            }

            for (int j = k - 2; j >= 0; j--) _lam[j] -= _c[j] * _lam[j + 1];

            for (int j = 0; j < k; j++)
            {
                Vector3 move = _dir[j] * _lam[j];
                _p[j + 1] -= move * Mass(j + 1, n);
                _p[j + 2] += move * Mass(j + 2, n);
            }
        }

        // chair_space.hang: the sag of a parabola between a and b whose polyline has HangLength.
        float SagFor(Vector3 a, Vector3 b)
        {
            const int Samples = 24;
            float Poly(float sag)
            {
                float s = 0f;
                Vector3 last = a;
                for (int j = 1; j <= Samples; j++)
                {
                    float u = j / (float)Samples;
                    Vector3 q = Vector3.Lerp(a, b, u) + new Vector3(0f, -4f * sag * u * (1f - u), 0f);
                    s += Vector3.Distance(last, q);
                    last = q;
                }

                return s;
            }

            if (Poly(0f) >= HangLength) return 0f;
            float lo = 0f, hi = HangLength;
            for (int k = 0; k < 40; k++)
            {
                float mid = (lo + hi) / 2f;
                if (Poly(mid) < HangLength) lo = mid; else hi = mid;
            }

            return (lo + hi) / 2f;
        }
    }
}
