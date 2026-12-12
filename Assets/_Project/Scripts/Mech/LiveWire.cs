using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// One live wire across a chair hinge (pilot chair plan 2026-12-06, Task 4b): a <see cref="WireRope"/>
    /// from its port on the plate's gland tower to its port on the hinge's junction box, simulated in
    /// world space so it sags, swings when the mech walks and follows the plate through the fold, drawn
    /// as a tube rebuilt each frame. The length is the builder's (CS3_Chair.cs: slack x the in-pose span),
    /// never measured here: ChairFold poses the plates out in its Awake. Each end runs a little back into
    /// its boot. The hose's rings alternate in radius (ribs). Buffers are made once: nothing allocates per
    /// frame. Ticks in LateUpdate, after ChairFold has posed the plates.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class LiveWire : MonoBehaviour
    {
        [SerializeField] Transform plateEnd;
        [SerializeField] Transform chairEnd;
        [Tooltip("Each port's axis, in its anchor's own frame: the wire leaves along it.")]
        [SerializeField] Vector3 plateAxis = Vector3.forward;
        [SerializeField] Vector3 chairAxis = Vector3.forward;
        [Tooltip("The hanging part's length, lead to lead (the builder's: slack x the in-pose span).")]
        [SerializeField] float hangLength = 0.1f;
        [Tooltip("How far the plate's end runs straight out of its port before it hangs.")]
        [SerializeField] float bend = 0.007f;
        [Tooltip("How far the chair's end runs straight out of its port before it hangs (Task 4d: the P-clip's).")]
        [SerializeField] float chairBend = 0.007f;
        [SerializeField] float radius = 0.0018f;
        [Tooltip("How far each end runs back into its boot or ferrule.")]
        [SerializeField] float tuck = 0.003f;
        [SerializeField, Range(3, 16)] int sides = 6;
        [Tooltip("Rings along the tube, end to end.")]
        [SerializeField, Range(2, 128)] int rings = 16;
        [Tooltip("Every other ring this much thinner, as a fraction of the radius (ribs); 0 is smooth.")]
        [SerializeField, Range(0f, 0.5f)] float ribDepth;

        [Tooltip("Metres of ring spacing a radian of turning is worth: the rings bunch where the wire bends. "
                 + "0 spaces them evenly (the hose, whose ribs keep their pitch).")]
        [SerializeField, Min(0f)] float ringTurn;
        [Tooltip("The tightest the wire may bend between the ports (metres); 0 is limp (the thin wires).")]
        [SerializeField, Min(0f)] float minBendRadius;
        [Tooltip("Stepped by a LiveLoom: the wire skips its own tick and is redrawn by the loom.")]
        [SerializeField] bool owned;
        [Tooltip("The rope's hanging segments (2026-12-07: 14; 16 shook where a hang runs near straight, at a 60 Hz "
                 + "frame's 8.3 ms sub-step; 10 and 12 pinched where a wire drapes). Fewer is steadier, coarser.")]
        [SerializeField, Range(4, 32)] int segments = 14;
        [Tooltip("Optional: a plane the rope stays a radius under, through this transform, its up out of the cabin "
                 + "(settings-screen plan Task 18d: the hatch's cables). Not read for a wire a LiveLoom owns.")]
        [SerializeField] Transform ceiling;
        [Tooltip("Optional: parts the rope stays a radius out of, each its mesh's box (at most WireRope.MaxBoxes; "
                 + "Task 18d: the tube and its back cover). Not read for a wire a LiveLoom owns.")]
        [SerializeField] Transform[] keepOut;

        const int Sub = 4;     // centre-line samples per rope span
        const int Curve = 8;   // centre-line samples per port Bezier

        Vector3[] _path;     // the rope points, this transform's space
        Vector3[] _dense;    // the centre line
        float[] _cost;       // arc length plus ringTurn x turning, at each centre-line sample
        Bounds[] _keep = new Bounds[0];   // each keepOut part's mesh bounds, its own space (read once in Init)
        int _count;          // centre-line samples in use
        Vector3[] _verts;
        Vector3[] _normals;
        bool _ready;

        public int Segments => segments;
        public Transform PlateEnd => plateEnd;
        public Transform ChairEnd => chairEnd;
        public Vector3 PlateAxis => plateAxis;
        public Vector3 ChairAxis => chairAxis;
        public float HangLength => hangLength;
        public float Bend => bend;
        public float ChairBend => chairBend;
        public float Radius => radius;
        public int Sides => sides;
        public int Rings => rings;
        public WireRope Rope { get; private set; }
        public Mesh Mesh { get; private set; }

        /// <summary>Stepped by a LiveLoom: its own LateUpdate does nothing.</summary>
        public bool Owned { get => owned; set => owned = value; }

        /// <summary>Port A's axis in world space.</summary>
        public Vector3 PlateAxisWorld => AxisA;

        /// <summary>Port B's axis in world space.</summary>
        public Vector3 ChairAxisWorld => AxisB;

        Vector3 AxisA => plateEnd.TransformDirection(plateAxis);
        Vector3 AxisB => chairEnd.TransformDirection(chairAxis);

        // After every Awake (ChairFold poses the plates out in its own), so the rope starts where they are.
        void Start() => Init();

        void LateUpdate() => LateTick(Time.deltaTime);

        /// <summary>The frame's tick: <see cref="Tick"/>, unless a LiveLoom owns the wire.</summary>
        public void LateTick(float dt)
        {
            if (!owned) Tick(dt);
        }

        void OnDestroy() => Release();

        /// <summary>Makes the rope (at rest between the ports as they are now), the buffers and the mesh.</summary>
        public void Init()
        {
            if (_ready || plateEnd == null || chairEnd == null) return;
            _ready = true;
            Rope = new WireRope(hangLength, bend, chairBend, segments) { MinBendRadius = minBendRadius };
            _keep = new Bounds[keepOut == null ? 0 : keepOut.Length];
            for (int k = 0; k < _keep.Length; k++)
            {
                var mf = keepOut[k] != null ? keepOut[k].GetComponent<MeshFilter>() : null;
                _keep[k] = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds();
            }

            Rope.Place(plateEnd.position, AxisA, chairEnd.position, AxisB);
            _path = new Vector3[Rope.Count];
            _dense = new Vector3[Rope.Count * Sub + 2 * Curve + 4];
            _cost = new float[_dense.Length];
            int nv = rings * sides;
            _verts = new Vector3[nv];
            _normals = new Vector3[nv];
            var uv = new Vector2[nv];
            var tris = new int[(rings - 1) * sides * 6];
            int t = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    uv[r * sides + s] = new Vector2(s / (float)sides, r / (float)(rings - 1));
                    if (r == rings - 1) continue;
                    int a = r * sides + s, b = r * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    tris[t++] = a; tris[t++] = b; tris[t++] = c;   // outward faces (Unity: clockwise)
                    tris[t++] = b; tris[t++] = d; tris[t++] = c;
                }
            }

            Mesh = new Mesh { name = name + "_Live" };
            Mesh.MarkDynamic();
            Build();
            Mesh.vertices = _verts;
            Mesh.normals = _normals;
            Mesh.uv = uv;
            Mesh.triangles = tris;
            Mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = Mesh;
        }

        /// <summary>Advances the rope by <paramref name="dt"/> with the ports where they are now, and redraws.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!_ready || !(dt > 0f)) return;
            if (ceiling != null) Rope.SetCeiling(ceiling.position, ceiling.up, radius);
            else Rope.ClearCeiling();
            Rope.ClearBoxes();
            for (int k = 0; k < _keep.Length; k++)
            {
                Transform part = keepOut[k];
                if (part == null) continue;
                Vector3 s = part.lossyScale;
                s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                Bounds b = _keep[k];
                Rope.AddBox(Matrix4x4.TRS(part.position, part.rotation, Vector3.one), Vector3.Scale(b.center, part.lossyScale),
                    Vector3.Scale(b.extents, s), radius);
            }

            Rope.Tick(plateEnd.position, AxisA, chairEnd.position, AxisB, dt);
            Redraw();
        }

        /// <summary>Rebuilds the tube from the rope as it is (a LiveLoom's tick).</summary>
        public void Redraw()
        {
            if (!_ready || Mesh == null) return;
            Build();
            Mesh.SetVertices(_verts);
            Mesh.SetNormals(_normals);
            Mesh.RecalculateBounds();
        }

        /// <summary>Destroys the mesh made by <see cref="Init"/>.</summary>
        public void Release()
        {
            if (Mesh == null) return;
            if (Application.isPlaying) Destroy(Mesh); else DestroyImmediate(Mesh);
            Mesh = null;
            _ready = false;
        }

        // The centre line, this transform's space: tucked back into the plate's boot, a cubic Bezier from the
        // port (tangent its axis) into the first rope point a bend past the lead (chair_space.wire_path's
        // blend, the curve the owner approved), a centripetal Catmull-Rom curve through the rope's middle,
        // the same Bezier into the chair's port, tucked back into its boot. The rings go evenly by arc length
        // plus ringTurn x turning, so they bunch where the wire bends; parallel transport keeps the tube
        // from twisting.
        void Build()
        {
            int n = Rope.Count;
            for (int i = 0; i < n; i++) _path[i] = transform.InverseTransformPoint(Rope[i]);
            Vector3 axA = transform.InverseTransformDirection(AxisA).normalized;
            Vector3 axB = transform.InverseTransformDirection(AxisB).normalized;
            int half = n / 2;
            int ja = 2;
            while (ja < half && (_path[ja] - _path[1]).magnitude < bend) ja++;
            int jb = n - 3;
            while (jb > half && (_path[jb] - _path[n - 2]).magnitude < chairBend) jb--;
            if (jb <= ja) jb = ja + 1;
            float legA = bend * 0.9f, legB = chairBend * 0.9f;

            int d = 0;
            _dense[d++] = _path[0] - axA * tuck;
            Vector3 ta = Unit(_path[ja] - _path[ja - 1]);
            for (int k = 0; k < Curve; k++)
                _dense[d++] = Bezier(_path[0], _path[0] + axA * legA, _path[ja] - ta * legA, _path[ja], k / (float)Curve);
            for (int j = ja; j < jb; j++)
                for (int k = 0; k < Sub; k++)
                    _dense[d++] = CatmullRom(_path[j - 1], _path[j], _path[j + 1], _path[j + 2], k / (float)Sub);
            Vector3 tb = Unit(_path[jb + 1] - _path[jb]);
            for (int k = 0; k <= Curve; k++)
                _dense[d++] = Bezier(_path[jb], _path[jb] + tb * legB, _path[n - 1] + axB * legB, _path[n - 1], k / (float)Curve);
            _dense[d++] = _path[n - 1] - axB * tuck;
            _count = d;

            _cost[0] = 0f;
            for (int i = 1; i < d; i++)
            {
                float turn = i > 1 ? Vector3.Angle(_dense[i - 1] - _dense[i - 2], _dense[i] - _dense[i - 1]) * Mathf.Deg2Rad : 0f;
                _cost[i] = _cost[i - 1] + Vector3.Distance(_dense[i - 1], _dense[i]) + ringTurn * turn;
            }

            float total = _cost[d - 1];
            int seg = 0;
            Vector3 normal = Vector3.zero;
            for (int r = 0; r < rings; r++)
            {
                float at = total * r / (rings - 1);
                while (seg < d - 2 && _cost[seg + 1] < at) seg++;
                float len = _cost[seg + 1] - _cost[seg];
                float u = len > 1e-9f ? Mathf.Clamp01((at - _cost[seg]) / len) : 0f;
                Vector3 centre = Vector3.LerpUnclamped(_dense[seg], _dense[seg + 1], u);
                Vector3 t = Dir(seg);
                if (r == 0) normal = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right);
                normal = Vector3.ProjectOnPlane(normal, t).normalized;
                if (normal.sqrMagnitude < 0.5f) normal = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 binormal = Vector3.Cross(t, normal);
                float rr = ribDepth > 0f && (r & 1) == 1 ? radius * (1f - ribDepth) : radius;
                for (int s = 0; s < sides; s++)
                {
                    float a = 2f * Mathf.PI * s / sides;
                    Vector3 out1 = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    _verts[r * sides + s] = centre + out1 * rr;
                    _normals[r * sides + s] = out1;
                }
            }
        }

        static Vector3 Unit(Vector3 v)
        {
            float m = v.magnitude;
            return m > 1e-9f ? v / m : Vector3.forward;
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 e, float u)
        {
            float v = 1f - u;
            return a * (v * v * v) + b * (3f * u * v * v) + c * (3f * u * u * v) + e * (u * u * u);
        }

        Vector3 Dir(int i)
        {
            Vector3 v = _dense[i + 1] - _dense[i];
            float m = v.magnitude;
            return m > 1e-9f ? v / m : Vector3.forward;
        }

        // Centripetal Catmull-Rom (Barry-Goldman), p1 to p2 as u goes 0 to 1: no loops or cusps on uneven spans.
        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float t1 = Knot(p0, p1), t2 = t1 + Knot(p1, p2), t3 = t2 + Knot(p2, p3);
            if (t2 - t1 < 1e-6f) return Vector3.Lerp(p1, p2, u);
            float t = Mathf.Lerp(t1, t2, u);
            Vector3 a1 = Mix(p0, p1, 0f, t1, t), a2 = Mix(p1, p2, t1, t2, t), a3 = Mix(p2, p3, t2, t3, t);
            Vector3 b1 = Mix(a1, a2, 0f, t2, t), b2 = Mix(a2, a3, t1, t3, t);
            return Mix(b1, b2, t1, t2, t);
        }

        static float Knot(Vector3 a, Vector3 b) => Mathf.Max(Mathf.Sqrt(Vector3.Distance(a, b)), 1e-4f);

        static Vector3 Mix(Vector3 a, Vector3 b, float ta, float tb, float t) =>
            tb - ta < 1e-9f ? a : a * ((tb - t) / (tb - ta)) + b * ((t - ta) / (tb - ta));
    }
}
