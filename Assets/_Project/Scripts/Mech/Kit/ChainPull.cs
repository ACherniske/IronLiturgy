using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K10, a chain pull (control kit Task 9; reworked after the owner's headset passes of 2026-12-04):
    /// a real chain. Every link's top joint, the handle's and the handle's foot are points in the world,
    /// each a link's length from the next (Verlet, several sub-steps a frame): they fall under the
    /// world's gravity, so the chain hangs straight down whatever the mount's tilt, swings slower the
    /// bigger it is, and bends at every joint as it swings. Links still inside the bracket's guide are
    /// held in it; the first one out hangs from the guide's mouth (<see cref="pivot"/>), and nothing
    /// swings up past <see cref="MaxTilt"/> from the guide. A free hand is a moving ball the chain is
    /// knocked aside by (never flung: a hit leaves a link at most as fast as the hand). A hand holding the
    /// <see cref="handle"/> holds it in the hand: the chain runs taut from the guide to the hand when the
    /// hand is as far as the chain is long, and hangs slack between them when it's nearer; the pull (on
    /// the <see cref="PullHandle"/>) is the hand's distance from the guide's mouth, so it can be pulled
    /// aslant. Let go, the chain carries on as the hand left it. Pulled from code (the demo), it runs
    /// straight down. <see cref="onPulled"/> passes the handle's on. The seams for the tests are the two
    /// Ticks and <see cref="HandAt"/>; LateUpdate feeds them from the pull handle and the rig's hands.
    /// </summary>
    public class ChainPull : MonoBehaviour
    {
        const float MaxTilt = 1.2f;         // radians from the guide: the chain stops short of swinging up into the bracket
        const float Reach = 0.035f;         // metres in the world: the hand's ball
        const float HeldBy = 2f * Reach;    // metres: a free hand this near the holding hand is the holding hand
        const float MaxHandSpeed = 8f;      // metres a second: faster is a tracking jump, not a hand
        const float MaxSpeed = 6f;          // metres a second: no link moves faster
        const float MaxStep = 1f / 240f;    // the longest sub-step, seconds
        const int MaxSteps = 12;
        const int Iterations = 6;           // length passes a sub-step
        const float Gravity = 9.81f;

        [SerializeField] PullHandle pull;
        [Tooltip("Top to bottom; each one's origin at its top joint.")]
        [SerializeField] Transform[] links;
        [SerializeField] Transform handle;
        [Tooltip("Where the chain leaves the bracket's guide, in the links' parent's frame.")]
        [SerializeField] Vector3 pivot;
        [Tooltip("How fast a swing dies away, per second.")]
        [SerializeField] float damping = 1.2f;
        [SerializeField, HideInInspector] Vector3[] restPositions;      // the links', then the handle's
        [SerializeField, HideInInspector] Quaternion[] restRotations;

        public UnityEvent onPulled = new UnityEvent();

        // The chain's points, in the world: each link's top joint, the handle's top, the handle's foot.
        Vector3[] _p;
        Vector3[] _old;
        float[] _down;          // each point's way down the chain from the guide's mouth at rest, the parent's units (<= 0: in the guide)
        float[] _span;          // each point to the next, the parent's units
        Vector3 _lastMouth;
        bool _placed;
        bool _listening;
        bool _ready;

        // Free hands, in the world: this frame's and the last.
        readonly Vector3[] _handNow = new Vector3[2];
        readonly Vector3[] _handLast = new Vector3[2];
        readonly bool[] _handFresh = new bool[2];
        readonly bool[] _handHadLast = new bool[2];
        readonly List<IXRInteractor> _interactors = new List<IXRInteractor>();

        /// <summary>How far the handle swings, radians from hanging straight down from the guide.</summary>
        public float Swing
        {
            get
            {
                Init();
                Transform frame = Frame;
                if (frame == null || !_placed) return 0f;
                Vector3 hang = _p[Hand] - frame.TransformPoint(pivot);
                return hang.sqrMagnitude < 1e-12f ? 0f : Vector3.Angle(Vector3.down, hang) * Mathf.Deg2Rad;
            }
        }

        /// <summary>The pull handle that moves the chain (the showcase demo pulls it).</summary>
        public PullHandle Pull => pull;

        Transform Frame => links != null && links.Length > 0 && links[0] != null ? links[0].parent : handle != null ? handle.parent : null;

        int Hand => links.Length;           // the handle's top: the point a hand holds
        int Count => links.Length + 2;

        /// <summary>Sets the chain from code (builders and tests); the links and handle must be at rest.</summary>
        public void Bind(PullHandle pullHandle, Transform[] chainLinks, Transform chainHandle, Vector3 pivotPoint)
        {
            Unhook();
            pull = pullHandle;
            links = chainLinks;
            handle = chainHandle;
            pivot = pivotPoint;
            int n = links.Length + 1;
            restPositions = new Vector3[n];
            restRotations = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                Transform t = i < links.Length ? links[i] : handle;
                restPositions[i] = t.localPosition;
                restRotations[i] = t.localRotation;
            }

            _ready = false;
            Init();
        }

        void Awake() => Init();

        void Init()
        {
            if (_ready) return;
            _ready = true;
            int n = restPositions != null ? restPositions.Length : 0;
            if (links == null || n != links.Length + 1)
            {
                _p = _old = null;
                return;
            }

            int count = Count;
            _p = new Vector3[count];
            _old = new Vector3[count];
            _down = new float[count];
            _span = new float[count - 1];
            for (int i = 0; i < n; i++) _down[i] = pivot.y - restPositions[i].y;
            float foot = n > 1 ? Mathf.Max(0.005f, restPositions[n - 2].y - restPositions[n - 1].y) : 0.01f;   // the handle as long as a link
            _down[n] = _down[n - 1] + foot;
            for (int i = 0; i < count - 1; i++) _span[i] = _down[i + 1] - _down[i];
            _placed = false;
            for (int s = 0; s < 2; s++) _handFresh[s] = _handHadLast[s] = false;
            Transform frame = Frame;
            if (pull != null && frame != null) pull.ReachFrom(pull.transform.InverseTransformPoint(frame.TransformPoint(pivot)));
            Place(0f);
            if (Application.isPlaying && pull != null && !_listening)
            {
                pull.onPulled.AddListener(Relay);
                _listening = true;
            }
        }

        void Relay() => onPulled.Invoke();

        void Unhook()
        {
            if (_listening && pull != null) pull.onPulled.RemoveListener(Relay);
            _listening = false;
        }

        void OnDestroy() => Unhook();

        void LateUpdate()
        {
            if (pull == null) return;
            FeedHands();
            if (pull.isSelected) Tick(Time.deltaTime, true, pull.Travel, pull.interactorsSelecting[0].GetAttachTransform(pull).position);
            else Tick(Time.deltaTime, pull.IsHeld, pull.Travel);
        }

        // One free hand a side from the rig: its hand interactor (not a ray, not a socket).
        void FeedHands()
        {
            var manager = pull.interactionManager;
            if (manager == null) return;
            manager.GetRegisteredInteractors(_interactors);
            bool left = false, right = false;
            foreach (var i in _interactors)
            {
                if (i is XRRayInteractor || !(i is XRBaseInputInteractor hand) || !hand.isActiveAndEnabled) continue;
                if (hand.IsSelecting(pull)) continue;   // the hand holding the handle isn't a ball knocking it
                if (hand.handedness == InteractorHandedness.Left && !left) { left = true; HandAt(0, hand.transform.position); }
                else if (hand.handedness == InteractorHandedness.Right && !right) { right = true; HandAt(1, hand.transform.position); }
            }
        }

        /// <summary>A free hand (<paramref name="slot"/> 0 or 1) is at <paramref name="world"/> this frame:
        /// the chain is knocked aside by it. Call before this frame's Tick.</summary>
        public void HandAt(int slot, Vector3 world)
        {
            if (slot < 0 || slot > 1 || !Finite(world)) return;
            _handNow[slot] = world;
            _handFresh[slot] = true;
        }

        /// <summary>One frame with no hand on the handle (let go, or pulled straight down by the demo).</summary>
        public void Tick(float dt, bool held, float travel) => Step(dt, held, travel, false, Vector3.zero);

        /// <summary>One frame with a hand holding the handle at <paramref name="holdingHand"/> (world).</summary>
        public void Tick(float dt, bool held, float travel, Vector3 holdingHand) => Step(dt, held, travel, held, holdingHand);

        /// <summary>A paused frame (dt 0) moves nothing, but still poses the chain where it is: the pull
        /// handle poses the handle every frame, paused or not (review finding 2).</summary>
        void Step(float dt, bool held, float travel, bool hasHand, Vector3 hand)
        {
            Init();
            Transform frame = Frame;
            if (_p == null || frame == null) return;
            travel = Mathf.Max(0f, travel);
            if (!(dt > 0f))
            {
                for (int s = 0; s < 2; s++) _handFresh[s] = _handHadLast[s] = false;   // no speed across a pause
                Pose(travel);
                return;
            }

            Vector3 mouth = frame.TransformPoint(pivot);
            if (!_placed || (mouth - _lastMouth).sqrMagnitude > 0.25f) Place(travel);   // the mount jumped (a teleport): start again
            _lastMouth = mouth;
            float k = WorldPerLocal(frame);
            Vector3 axis = frame.TransformDirection(Vector3.down).normalized;

            if (held && hasHand && Finite(hand))
            {
                // A free hand at the holding hand is that hand: its ball would shove the links beside
                // the handle out while their lengths pull them back, every sub-step (the owner's spasm).
                for (int s = 0; s < 2; s++)
                    if (_handFresh[s] && (_handNow[s] - hand).sqrMagnitude < HeldBy * HeldBy) _handFresh[s] = false;
            }

            if (held && (!hasHand || !Finite(hand)))
            {
                HoldStraight(mouth, Tilted(axis, Vector3.down), travel, k);   // the demo pulls it straight down
            }
            else if (held && Reaches(mouth, axis, hand, travel, k, out Vector3 dir))
            {
                HoldStraight(mouth, dir, travel, k);   // taut from the guide to the hand
            }
            else
            {
                Simulate(dt, held, hand, mouth, axis, travel, k, frame);
            }

            for (int s = 0; s < 2; s++)
            {
                _handHadLast[s] = _handFresh[s];
                if (_handFresh[s]) _handLast[s] = _handNow[s];
                _handFresh[s] = false;
            }

            Pose(travel);
        }

        // The hand as far from the mouth as the chain is long (or further): which way the chain runs.
        bool Reaches(Vector3 mouth, Vector3 axis, Vector3 hand, float travel, float k, out Vector3 dir)
        {
            Vector3 toHand = hand - mouth;
            dir = toHand.sqrMagnitude > 1e-12f ? Tilted(axis, toHand.normalized) : axis;
            return toHand.magnitude >= (_down[Hand] + travel) * k - 1e-5f;
        }

        // Every point on the straight line from the mouth (the ones in the guide in it); the last frame's
        // places stay as the old ones, so a chain let go carries on as the hand moved it.
        void HoldStraight(Vector3 mouth, Vector3 dir, float travel, float k)
        {
            Transform frame = Frame;
            for (int i = 0; i < Count; i++)
            {
                _old[i] = _p[i];
                float d = _down[i] + travel;
                _p[i] = d > 0f ? mouth + dir * (d * k) : frame.TransformPoint(pivot + Vector3.up * -d);
            }

            LimitSpeed(1f / 72f);
        }

        void Simulate(float dt, bool held, Vector3 hand, Vector3 mouth, Vector3 axis, float travel, float k, Transform frame)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / MaxStep), 1, MaxSteps);
            // Enough sub-steps that a hand moves at most half its ball between them.
            for (int s = 0; s < 2; s++)
            {
                if (!_handFresh[s] || !_handHadLast[s]) continue;
                float moved = (_handNow[s] - _handLast[s]).magnitude;
                if (moved / dt <= MaxHandSpeed) steps = Mathf.Clamp(Mathf.CeilToInt(moved / (Reach * 0.5f)), steps, MaxSteps);
            }

            float h = dt / steps;
            Vector3 g = Vector3.down * Gravity;
            float keep = Mathf.Clamp01(1f - damping * h);
            for (int step = 1; step <= steps; step++)
            {
                for (int i = 0; i < Count; i++)
                {
                    Vector3 v = (_p[i] - _old[i]) * keep;
                    _old[i] = _p[i];
                    _p[i] += v + g * (h * h);
                }

                Knock(dt, h, step / (float)steps);
                for (int it = 0; it < Iterations; it++) Lengths(held, hand, mouth, axis, travel, k, frame);
                LimitSpeed(h);
            }
        }

        // Each free hand a ball moving from where it was to where it is: a point inside it goes to its
        // surface, leaving no slower than the ball's own speed that way (and no faster).
        void Knock(float dt, float h, float along)
        {
            for (int s = 0; s < 2; s++)
            {
                if (!_handFresh[s] || !_handHadLast[s]) continue;
                Vector3 v = (_handNow[s] - _handLast[s]) / dt;
                if (v.magnitude > MaxHandSpeed) continue;
                Vector3 c = Vector3.Lerp(_handLast[s], _handNow[s], along);
                for (int i = 0; i < Count; i++)
                {
                    Vector3 off = _p[i] - c;
                    float d = off.magnitude;
                    if (d >= Reach) continue;
                    Vector3 n = d > 1e-6f ? off / d : (v.sqrMagnitude > 1e-12f ? v.normalized : Vector3.right);
                    if (v.sqrMagnitude > 1e-6f && Vector3.Dot(n, v) < 0f)
                    {
                        // Overtaken (the chain can't keep ahead of the hand): it slides round the hand's
                        // side, never out of its back.
                        Vector3 side = Vector3.ProjectOnPlane(off, v);
                        n = side.sqrMagnitude > 1e-12f ? side.normalized : Vector3.down;
                    }

                    Vector3 vel = (_p[i] - _old[i]) / h;
                    _p[i] = c + n * Reach;
                    float own = Vector3.Dot(vel, n), push = Vector3.Dot(v, n);
                    if (own < push) vel += (push - own) * n;
                    _old[i] = _p[i] - vel * h;
                }
            }
        }

        // The guide's links in the guide, the first one out on a string from its mouth, each point its
        // length from the next, nothing up past MaxTilt; held, the handle in the hand.
        void Lengths(bool held, Vector3 hand, Vector3 mouth, Vector3 axis, float travel, float k, Transform frame)
        {
            int first = -1;
            for (int i = 0; i < Count; i++)
            {
                float d = _down[i] + travel;
                if (d <= 0f)
                {
                    _p[i] = frame.TransformPoint(pivot + Vector3.up * -d);
                    continue;
                }

                if (first < 0)
                {
                    first = i;
                    _p[i] = mouth + Cone(axis, _p[i] - mouth, d * k);
                }
            }

            if (first < 0) return;
            for (int i = first; i < Count - 1; i++)
            {
                Vector3 ab = _p[i + 1] - _p[i];
                float len = ab.magnitude;
                if (len < 1e-9f) continue;
                float want = _span[i] * k;
                Vector3 fix = ab * ((len - want) / len);
                bool pinA = i == first || (held && i == Hand);
                bool pinB = held && i + 1 == Hand;
                if (pinA && pinB) continue;
                if (pinA) _p[i + 1] -= fix;
                else if (pinB) _p[i] += fix;
                else
                {
                    _p[i] += fix * 0.5f;
                    _p[i + 1] -= fix * 0.5f;
                }
            }

            if (held) _p[Hand] = hand;
            for (int i = first + 1; i < Count; i++)
            {
                if (held && i == Hand) continue;
                Vector3 r = _p[i] - mouth;
                _p[i] = mouth + Cone(axis, r, r.magnitude);
            }
        }

        // r, given the length len, swung back inside MaxTilt of the guide's axis if it's past it.
        static Vector3 Cone(Vector3 axis, Vector3 r, float len)
        {
            if (r.sqrMagnitude < 1e-12f) return axis * len;
            Vector3 dir = r.normalized;
            float angle = Vector3.Angle(axis, dir) * Mathf.Deg2Rad;
            if (angle <= MaxTilt) return dir * len;
            Vector3 across = Vector3.ProjectOnPlane(dir, axis);
            across = across.sqrMagnitude > 1e-12f ? across.normalized : Vector3.Cross(axis, Vector3.right).normalized;
            return (axis * Mathf.Cos(MaxTilt) + across * Mathf.Sin(MaxTilt)) * len;
        }

        static Vector3 Tilted(Vector3 axis, Vector3 dir) => Cone(axis, dir, 1f);

        void LimitSpeed(float h)
        {
            float max = MaxSpeed * h;
            for (int i = 0; i < Count; i++)
            {
                Vector3 v = _p[i] - _old[i];
                if (v.magnitude > max) _old[i] = _p[i] - v.normalized * max;
            }
        }

        // The chain at rest as built, pulled out by travel: hanging straight from the guide, still.
        void Place(float travel)
        {
            Transform frame = Frame;
            if (_p == null || frame == null) return;
            for (int i = 0; i < Count; i++)
            {
                float d = _down[i] + travel;
                _p[i] = _old[i] = frame.TransformPoint(pivot + Vector3.down * d);
            }

            _lastMouth = frame.TransformPoint(pivot);
            _placed = true;
        }

        void Pose(float travel)
        {
            Transform frame = Frame;
            if (restPositions == null || _p == null || frame == null) return;
            for (int i = 0; i <= links.Length; i++)
            {
                Transform t = i < links.Length ? links[i] : handle;
                if (t == null) continue;
                if (_down[i] + travel <= 0f && _down[i + 1] + travel <= 0f)
                {
                    // In the guide: straight.
                    t.localPosition = restPositions[i] + Vector3.down * travel;
                    t.localRotation = restRotations[i];
                    continue;
                }

                Vector3 at = frame.InverseTransformPoint(_p[i]);
                Vector3 aim = frame.InverseTransformDirection(_p[i + 1] - _p[i]);
                t.localPosition = at;
                t.localRotation = aim.sqrMagnitude > 1e-14f ? Quaternion.FromToRotation(Vector3.down, aim) * restRotations[i] : restRotations[i];
            }
        }

        static float WorldPerLocal(Transform frame)
        {
            float k = Mathf.Abs(frame.lossyScale.y);
            return k > 1e-6f ? k : 1f;
        }

        static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
