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
    /// aslant. Let go, the chain carries on as the hand left it, and as the pull springs back the chain
    /// is reeled in through the guide along its own line (not yanked up by its first link). Pulled from
    /// code (the demo), it runs straight down. <see cref="onPulled"/> passes the handle's on. The seams
    /// for the tests are the two Ticks and <see cref="HandAt"/>; LateUpdate feeds them from the pull
    /// handle and the rig's hands.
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
        [Tooltip("How much of the mount's own movement the chain feels as swing (0: it rides the mount rigidly, 1: it hangs " +
                 "in the world). The rest it is carried along by, so a walking mech's chain sways but does not shake.")]
        [SerializeField, Range(0f, 1f)] float inertia = 0.25f;
        [SerializeField, HideInInspector] Vector3[] restPositions;      // the links', then the handle's
        [SerializeField, HideInInspector] Quaternion[] restRotations;

        public UnityEvent onPulled = new UnityEvent();

        // The chain's points, in the world: each link's top joint, the handle's top, the handle's foot.
        Vector3[] _p;
        Vector3[] _old;
        float[] _down;          // each point's way down the chain from the guide's mouth at rest, the parent's units (<= 0: in the guide)
        float[] _span;          // each point to the next, the parent's units
        Vector3 _lastMouth;
        float _travel;          // the last frame's pull, the parent's units
        float _oldSpan;         // > 0: _p - _old is this long a frame's move (held taut), not a sub-step's
        bool _heldByHand;       // last frame a hand held the handle, at _heldAt
        Vector3 _heldAt;
        bool _placed;

        // Scratch for a sub-step: each hand's ball and its velocity, and the chain's line for reeling
        // it in or out.
        readonly Vector3[] _ball = new Vector3[2];
        readonly Vector3[] _ballV = new Vector3[2];
        readonly Vector3[] _ballFrom = new Vector3[2];   // where it was the sub-step before
        readonly bool[] _ballOn = new bool[2];
        float[] _arcS;
        Vector3[] _arcP;
        Vector3[] _reeled;
        bool _listening;
        bool _ready;

        // Free hands, in the world: this frame's and the last.
        readonly Vector3[] _handNow = new Vector3[2];
        readonly Vector3[] _handLast = new Vector3[2];
        readonly bool[] _handFresh = new bool[2];
        readonly bool[] _handHadLast = new bool[2];
        readonly bool[] _quiet = new bool[2];   // the hand that let go: no knocking until it's clear of the chain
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
            _arcS = new float[count + 1];
            _arcP = new Vector3[count + 1];
            _reeled = new Vector3[count];
            for (int i = 0; i < n; i++) _down[i] = pivot.y - restPositions[i].y;
            float foot = n > 1 ? Mathf.Max(0.005f, restPositions[n - 2].y - restPositions[n - 1].y) : 0.01f;   // the handle as long as a link
            _down[n] = _down[n - 1] + foot;
            for (int i = 0; i < count - 1; i++) _span[i] = _down[i + 1] - _down[i];
            _placed = false;
            for (int s = 0; s < 2; s++) _handFresh[s] = _handHadLast[s] = _quiet[s] = false;
            _heldByHand = false;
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
            if (!(dt > 0f) || (held && hasHand && !Finite(hand)))
            {
                // A paused frame, or a holding hand with no place (lost tracking): nothing moves.
                for (int s = 0; s < 2; s++) _handFresh[s] = _handHadLast[s] = false;   // no speed across it
                Pose(travel);
                return;
            }

            Vector3 mouth = frame.TransformPoint(pivot);
            bool jumped = !_placed || (mouth - _lastMouth).sqrMagnitude > 0.25f;
            if (jumped) Place(travel);   // the mount jumped (a teleport): start again
            Vector3 moved = jumped ? Vector3.zero : mouth - _lastMouth;
            _lastMouth = mouth;
            // The mount's move this frame: most of it carries the chain along as it is (its speed kept), the rest it
            // feels, the mouth easing across the sub-steps (a whole frame's move in the first sub-step, fought by the
            // speed limit, was the walking mech's shake: owner, headset 2026-12-11).
            Vector3 carried = moved * (1f - inertia);
            for (int i = 0; i < Count; i++)
            {
                _p[i] += carried;
                _old[i] += carried;
            }

            Vector3 mouthFrom = mouth - moved * inertia;
            float k = WorldPerLocal(frame);
            Vector3 axis = frame.TransformDirection(Vector3.down).normalized;

            if (held && hasHand)
            {
                // A free hand at the holding hand is that hand: its ball would shove the links beside
                // the handle out while their lengths pull them back, every sub-step (the owner's spasm).
                for (int s = 0; s < 2; s++)
                    if (_handFresh[s] && (_handNow[s] - hand).sqrMagnitude < HeldBy * HeldBy) _handFresh[s] = false;
                _heldByHand = true;
                _heldAt = hand;
            }
            else if (_heldByHand)
            {
                // Let go: that hand is still round the handle, and mustn't knock it as it leaves (review 2).
                _heldByHand = false;
                for (int s = 0; s < 2; s++)
                    if (_handFresh[s] && (_handNow[s] - _heldAt).sqrMagnitude < HeldBy * HeldBy) _quiet[s] = true;
            }

            for (int s = 0; s < 2; s++)
            {
                if (!_quiet[s] || !_handFresh[s]) continue;
                if (ClearOfChain(_handNow[s])) _quiet[s] = false;
                else _handFresh[s] = false;
            }

            if (held && !hasHand)
            {
                HoldStraight(dt, mouth, Tilted(axis, Vector3.down), travel, k);   // the demo pulls it straight down
            }
            else if (held && Reaches(mouth, axis, hand, travel, k, out Vector3 dir))
            {
                HoldStraight(dt, mouth, dir, travel, k);   // taut from the guide to the hand
            }
            else
            {
                Reel(travel, mouth, axis, k);
                Simulate(dt, held, hand, mouthFrom, mouth, axis, travel, k, frame);
            }

            _travel = travel;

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

        bool ClearOfChain(Vector3 world)
        {
            for (int i = 0; i < Count; i++)
                if ((_p[i] - world).sqrMagnitude < Reach * Reach) return false;
            return true;
        }

        // Every point on the straight line from the mouth (the ones in the guide in it); the last frame's
        // places stay as the old ones, so a chain let go carries on as the hand moved it (that move is a
        // whole frame's: the first free frame scales it to a sub-step's, review 1).
        void HoldStraight(float dt, Vector3 mouth, Vector3 dir, float travel, float k)
        {
            Transform frame = Frame;
            for (int i = 0; i < Count; i++)
            {
                _old[i] = _p[i];
                float d = _down[i] + travel;
                _p[i] = d > 0f ? mouth + dir * (d * k) : frame.TransformPoint(pivot + Vector3.up * -d);
            }

            LimitSpeed(dt);
            _oldSpan = dt;
        }

        void Simulate(float dt, bool held, Vector3 hand, Vector3 mouthFrom, Vector3 mouth, Vector3 axis, float travel, float k, Transform frame)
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
            if (_oldSpan > 0f)
            {
                float r = h / _oldSpan;
                for (int i = 0; i < Count; i++) _old[i] = _p[i] - (_p[i] - _old[i]) * r;
                _oldSpan = 0f;
            }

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

                Balls(dt, step / (float)steps, (step - 1) / (float)steps);
                Collide(held, travel);
                Vector3 at = Vector3.Lerp(mouthFrom, mouth, step / (float)steps);
                for (int it = 0; it < Iterations; it++) Lengths(held, hand, at, axis, travel, k, frame);   // last: the chain stays joined
                LimitSpeed(h);
            }
        }

        // Each free hand a ball moving from where it was to where it is, at this sub-step.
        void Balls(float dt, float along, float from)
        {
            for (int s = 0; s < 2; s++)
            {
                _ballOn[s] = false;
                if (!_handFresh[s] || !_handHadLast[s]) continue;
                Vector3 v = (_handNow[s] - _handLast[s]) / dt;
                if (v.magnitude > MaxHandSpeed) continue;   // a tracking jump, not a hand
                _ballOn[s] = true;
                _ballV[s] = v;
                _ball[s] = Vector3.Lerp(_handLast[s], _handNow[s], along);
                _ballFrom[s] = Vector3.Lerp(_handLast[s], _handNow[s], from);
            }
        }

        // A free point inside a ball goes out to its surface, straight out from its centre; the length
        // passes after it keep the chain joined (where it can't give way it rests a little in the hand).
        void Collide(bool held, float travel)
        {
            for (int s = 0; s < 2; s++)
            {
                if (!_ballOn[s]) continue;
                Vector3 c = _ball[s];
                for (int i = 0; i < Count; i++)
                {
                    if (_down[i] + travel <= 0f || (held && i == Hand)) continue;
                    Vector3 off = _p[i] - c;
                    float d = off.magnitude;
                    if (d >= Reach) continue;
                    Vector3 v = _ballV[s];
                    Vector3 n;
                    if (d > 1e-6f) n = off / d;
                    else
                    {
                        Vector3 back = _old[i] - c;
                        n = back.sqrMagnitude > 1e-12f ? back.normalized : Vector3.down;
                    }

                    if (v.sqrMagnitude > 1e-6f && Vector3.Dot(n, v) < 0f && (d < Reach * 0.8f || Vector3.Dot(_p[i] - _ballFrom[s], v) > 0f))
                    {
                        // Overtaken (the hand's centre went past it this sub-step, or it's deep in the
                        // hand: the chain couldn't keep ahead): it slides round the hand's side, never out
                        // of its back. A point at the surface the hand is only moving away from (a hand
                        // resting under the chain, jittering) just rests on it. Dead behind, round the
                        // side it came from, else a fixed side.
                        Vector3 side = Vector3.ProjectOnPlane(off, v);
                        if (side.sqrMagnitude < 1e-10f) side = Vector3.ProjectOnPlane(_old[i] - c, v);
                        if (side.sqrMagnitude < 1e-10f) side = Vector3.ProjectOnPlane(Vector3.Cross(v, Vector3.forward).sqrMagnitude > 1e-12f ? Vector3.Cross(v, Vector3.forward) : Vector3.right, v);
                        n = side.normalized;
                    }

                    _p[i] = c + n * Reach;
                }
            }
        }

        // The pull changed (it springs back once let go): the chain slides in or out through the guide
        // along its own line, keeping its shape and its swing, rather than being yanked by its first link.
        void Reel(float travel, Vector3 mouth, Vector3 axis, float k)
        {
            float shift = travel - _travel;
            if (Mathf.Abs(shift) < 1e-7f) return;
            // The line as it is: the mouth, then each point out of the guide at its way down the chain.
            int n = 0;
            _arcS[n] = 0f;
            _arcP[n++] = mouth;
            for (int i = 0; i < Count; i++)
            {
                float d = (_down[i] + _travel) * k;
                if (d <= 0f) continue;
                _arcS[n] = d;
                _arcP[n++] = _p[i];
            }

            for (int i = 0; i < Count; i++)
            {
                float d = (_down[i] + travel) * k;
                _reeled[i] = _p[i];
                if (d <= 0f) continue;   // in the guide: Lengths holds it there
                if (n < 2)
                {
                    _reeled[i] = mouth + axis * d;
                    continue;
                }

                int j = 1;
                while (j < n - 1 && _arcS[j] < d) j++;
                float a = _arcS[j - 1], b = _arcS[j];
                float t = b - a > 1e-9f ? (d - a) / (b - a) : 0f;   // past the end: on along the last link
                _reeled[i] = _arcP[j - 1] + (_arcP[j] - _arcP[j - 1]) * t;
            }

            for (int i = 0; i < Count; i++)
            {
                Vector3 move = _reeled[i] - _p[i];
                _p[i] += move;
                _old[i] += move;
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
            _travel = travel;
            _oldSpan = 0f;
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
