using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K10, a chain pull (control kit Task 9; reworked after the owner's headset pass 2026-12-04): the
    /// chain hangs from where it leaves the bracket's guide (<see cref="pivot"/>) and swings any way
    /// under gravity, as a pendulum as long as the chain is in the world (so a bigger part swings slower).
    /// It hangs along the world's down, whatever the mount's tilt. A hand passing through it knocks it the
    /// way the hand moved; a hand holding the <see cref="handle"/> leads it: the chain points from the guide
    /// to the hand, and the pull (on the <see cref="PullHandle"/>) is measured along the chain, so it can be
    /// pulled aslant. Let go, it swings on with the hand's swing, plus a kick from the pull's speed as
    /// before. Links still inside the guide stay straight. <see cref="onPulled"/> passes the handle's on.
    /// The seams for the tests are <see cref="Tick(float,bool,float)"/>, its holding-hand overload, and
    /// <see cref="HandAt"/>; LateUpdate feeds them from the pull handle and the rig's hands.
    /// </summary>
    public class ChainPull : MonoBehaviour
    {
        const float MaxTilt = 1.2f;         // radians from the part's down: a held or swung chain stops short of the bracket
        const float MaxRate = 15f;          // radians a second, from a hand's throw
        const float MaxKnock = 10f;         // radians a second, from a smack
        const float Reach = 0.035f;         // metres in the world: how near a hand must pass to touch the chain
        const float MaxHandSpeed = 8f;      // metres a second: faster is a tracking jump, not a hand
        const float Gravity = 9.81f;
        const float MaxStep = 0.02f;

        [SerializeField] PullHandle pull;
        [Tooltip("Top to bottom; each one's origin at its top joint.")]
        [SerializeField] Transform[] links;
        [SerializeField] Transform handle;
        [Tooltip("Where the chain leaves the bracket's guide, in the links' parent's frame: the swing's pivot.")]
        [SerializeField] Vector3 pivot;
        [Tooltip("Swing kicked per metre a second of the pull as it's let go, radians a second.")]
        [SerializeField] float kickPerSpeed = 3f;
        [Tooltip("Swing damping, per second.")]
        [SerializeField] float damping = 1.2f;
        [SerializeField, HideInInspector] Vector3[] restPositions;      // the links', then the handle's
        [SerializeField, HideInInspector] Quaternion[] restRotations;

        public UnityEvent onPulled = new UnityEvent();

        // The swing: a tilt from the part's own down toward (x, z) in the links' parent's frame, its
        // length the angle in radians; and how fast it is changing.
        Vector2 _tilt;
        Vector2 _rate;
        Vector2 _restTilt;     // where gravity has it hang
        Vector2 _heldRate;     // how fast the hand was swinging it
        float _length;         // the guide to the handle at rest, the parent's units
        float _lastTravel;
        float _speed;
        bool _wasHeld;
        bool _listening;
        bool _ready;

        // Free hands, in the links' parent's frame: this frame's and the last.
        readonly Vector3[] _handNow = new Vector3[2];
        readonly Vector3[] _handLast = new Vector3[2];
        readonly bool[] _handFresh = new bool[2];
        readonly bool[] _handHadLast = new bool[2];
        readonly List<IXRInteractor> _interactors = new List<IXRInteractor>();

        /// <summary>The swing, radians from hanging straight down.</summary>
        public float Swing
        {
            get
            {
                Init();
                return (_tilt - _restTilt).magnitude;
            }
        }

        /// <summary>The pull handle that moves the chain (the showcase demo pulls it).</summary>
        public PullHandle Pull => pull;

        Transform Frame => links != null && links.Length > 0 && links[0] != null ? links[0].parent : handle != null ? handle.parent : null;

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
            _length = restPositions != null && restPositions.Length > 0
                ? Mathf.Max(0.02f, pivot.y - restPositions[restPositions.Length - 1].y)
                : 0.1f;
            _restTilt = GravityTilt();
            _tilt = _restTilt;
            _rate = Vector2.zero;
            _heldRate = Vector2.zero;
            _lastTravel = 0f;
            _speed = 0f;
            _wasHeld = false;
            for (int s = 0; s < 2; s++) _handFresh[s] = _handHadLast[s] = false;
            Transform frame = Frame;
            if (pull != null && frame != null) pull.ReachFrom(pull.transform.InverseTransformPoint(frame.TransformPoint(pivot)));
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
                if (hand.handedness == InteractorHandedness.Left && !left) { left = true; HandAt(0, hand.transform.position); }
                else if (hand.handedness == InteractorHandedness.Right && !right) { right = true; HandAt(1, hand.transform.position); }
            }
        }

        /// <summary>A free hand (<paramref name="slot"/> 0 or 1) is at <paramref name="world"/> this frame:
        /// passing through the chain, it knocks it. Call before this frame's Tick.</summary>
        public void HandAt(int slot, Vector3 world)
        {
            Transform frame = Frame;
            if (slot < 0 || slot > 1 || frame == null || !Finite(world)) return;
            _handNow[slot] = frame.InverseTransformPoint(world);
            _handFresh[slot] = true;
        }

        /// <summary>One frame with no hand on the handle to lead it (let go, or pulled by the demo).</summary>
        public void Tick(float dt, bool held, float travel) => Step(dt, held, travel, false, Vector3.zero);

        /// <summary>One frame with a hand holding the handle at <paramref name="holdingHand"/> (world).</summary>
        public void Tick(float dt, bool held, float travel, Vector3 holdingHand) => Step(dt, held, travel, held, holdingHand);

        /// <summary>A paused frame (dt 0) moves nothing on its own, but still poses the chain where it is:
        /// the pull handle poses the handle every frame, paused or not (review finding 2).</summary>
        void Step(float dt, bool held, float travel, bool hasHand, Vector3 hand)
        {
            Init();
            if (!(dt > 0f))
            {
                for (int s = 0; s < 2; s++) _handFresh[s] = _handHadLast[s] = false;   // no speed across a pause
                Pose(travel);
                return;
            }

            float k = WorldPerLocal();
            float length = _length + Mathf.Max(0f, travel);
            _restTilt = GravityTilt();
            if (held)
            {
                if (!_wasHeld) _heldRate = Vector2.zero;
                _speed = (travel - _lastTravel) / dt;
                Vector2 target = _restTilt;
                Transform frame = Frame;
                if (hasHand && frame != null && Finite(hand))
                {
                    Vector3 toHand = frame.InverseTransformPoint(hand) - pivot;
                    target = toHand.sqrMagnitude > 1e-8f ? Limit(TiltOf(toHand), MaxTilt) : _tilt;
                }

                if (_wasHeld) _heldRate = Vector2.Lerp(_heldRate, (target - _tilt) / dt, 0.5f);
                _tilt = target;
                _rate = Vector2.zero;
            }
            else
            {
                if (_wasHeld)
                {
                    _rate = Limit(_heldRate, MaxRate) + new Vector2(0f, -kickPerSpeed * Mathf.Abs(_speed));
                    _speed = 0f;
                }

                Knock(dt, k, length);
                Hang(dt, k, length);
            }

            for (int s = 0; s < 2; s++)
            {
                _handHadLast[s] = _handFresh[s];
                if (_handFresh[s]) _handLast[s] = _handNow[s];
                _handFresh[s] = false;
            }

            _wasHeld = held;
            _lastTravel = travel;
            Pose(travel);
        }

        // A free hand passing through the chain carries it along at the hand's speed (never slows it).
        void Knock(float dt, float k, float length)
        {
            Vector3 dir = DirOf(_tilt);
            for (int s = 0; s < 2; s++)
            {
                if (!_handFresh[s] || !_handHadLast[s]) continue;
                Vector3 v = (_handNow[s] - _handLast[s]) / dt;
                if (v.magnitude * k > MaxHandSpeed) continue;
                float along = Mathf.Max(Along(_handNow[s], dir, length, k), Along((_handNow[s] + _handLast[s]) * 0.5f, dir, length, k));
                if (along < 0f) continue;
                Vector3 across = v - Vector3.Dot(v, dir) * dir;
                Vector2 u = Limit(new Vector2(across.x, across.z) / (Mathf.Max(along, 0.3f) * length), MaxKnock);
                float speed = u.magnitude;
                if (speed < 1e-6f) continue;
                Vector2 way = u / speed;
                float now = Vector2.Dot(_rate, way);
                if (speed > now) _rate += (speed - now) * way;
            }
        }

        // How far down the chain (0 guide .. 1 handle) a hand at p touches it, or -1 if it is clear.
        float Along(Vector3 p, Vector3 dir, float length, float k)
        {
            float t = Mathf.Clamp01(Vector3.Dot(p - pivot, dir) / length);
            return (p - (pivot + dir * (t * length))).magnitude * k <= Reach ? t : -1f;
        }

        // Gravity on a pendulum as long as the chain is in the world, damped; stops short of the bracket.
        void Hang(float dt, float k, float length)
        {
            float stiffness = Gravity / Mathf.Max(0.01f, length * k);
            int steps = Mathf.CeilToInt(dt / MaxStep);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector2 off = _tilt - _restTilt;
                float m = off.magnitude;
                Vector2 pullBack = m > 1e-7f ? off * (-stiffness * Mathf.Sin(m) / m) : Vector2.zero;
                _rate += h * (pullBack - damping * _rate);
                _tilt += h * _rate;
                float t = _tilt.magnitude;
                if (t > MaxTilt)
                {
                    Vector2 outward = _tilt / t;
                    _tilt = outward * MaxTilt;
                    float o = Vector2.Dot(_rate, outward);
                    if (o > 0f) _rate -= o * outward;
                }
            }
        }

        void Pose(float travel)
        {
            // Every frame, not only on a change: the pull handle writes the handle's position too.
            if (restPositions == null) return;
            Quaternion r = RotationOf(_tilt);
            for (int i = 0; i < restPositions.Length; i++)
            {
                Transform t = i < links.Length ? links[i] : handle;
                if (t == null) continue;
                Vector3 p = restPositions[i] + Vector3.down * travel;
                if (p.y >= pivot.y)
                {
                    // Still in the guide: straight.
                    t.localPosition = p;
                    t.localRotation = restRotations[i];
                    continue;
                }

                t.localPosition = pivot + r * (p - pivot);
                t.localRotation = r * restRotations[i];
            }
        }

        // The world's down as a tilt from the part's down.
        Vector2 GravityTilt()
        {
            Transform frame = Frame;
            return frame != null ? Limit(TiltOf(frame.InverseTransformDirection(Vector3.down)), MaxTilt) : Vector2.zero;
        }

        float WorldPerLocal()
        {
            Transform frame = Frame;
            float k = frame != null ? Mathf.Abs(frame.lossyScale.y) : 1f;
            return k > 1e-6f ? k : 1f;
        }

        static Vector2 TiltOf(Vector3 dir)
        {
            Vector2 across = new Vector2(dir.x, dir.z);
            float m = across.magnitude;
            if (m < 1e-9f) return Vector2.zero;
            return across / m * (Vector3.Angle(Vector3.down, dir) * Mathf.Deg2Rad);
        }

        static Vector3 DirOf(Vector2 tilt)
        {
            float a = tilt.magnitude;
            if (a < 1e-7f) return Vector3.down;
            Vector2 w = tilt / a;
            float s = Mathf.Sin(a);
            return new Vector3(w.x * s, -Mathf.Cos(a), w.y * s);
        }

        static Quaternion RotationOf(Vector2 tilt)
        {
            float a = tilt.magnitude;
            if (a < 1e-7f) return Quaternion.identity;
            Vector2 w = tilt / a;
            return Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.Cross(Vector3.down, new Vector3(w.x, 0f, w.y)));
        }

        static Vector2 Limit(Vector2 v, float max)
        {
            float m = v.magnitude;
            return m > max ? v * (max / m) : v;
        }

        static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
