using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Events;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K10, a chain pull (control kit Task 9): a <see cref="PullHandle"/> on the part's root pulls the
    /// <see cref="handle"/> straight down; the <see cref="links"/> come down with it out of the bracket's
    /// guide. Let go with speed, the chain and handle swing as one about where the chain leaves the
    /// guide (<see cref="pivot"/>), on one <see cref="Pendulum"/> kicked by the pull's speed as it's let
    /// go; a hand taking hold stops the swing. Links still inside the guide don't swing.
    /// <see cref="onPulled"/> passes the handle's on. The seam for the tests is <see cref="Tick"/>,
    /// which LateUpdate feeds with the handle's held state and travel (after the handle has moved).
    /// </summary>
    public class ChainPull : MonoBehaviour
    {
        [SerializeField] PullHandle pull;
        [Tooltip("Top to bottom; each one's origin at its top joint.")]
        [SerializeField] Transform[] links;
        [SerializeField] Transform handle;
        [Tooltip("Where the chain leaves the bracket's guide, in the links' parent's frame: the swing's pivot.")]
        [SerializeField] Vector3 pivot;
        [Tooltip("Swing kicked per metre a second of the pull as it's let go, radians a second.")]
        [SerializeField] float kickPerSpeed = 3f;
        [SerializeField, HideInInspector] Vector3[] restPositions;      // the links', then the handle's
        [SerializeField, HideInInspector] Quaternion[] restRotations;

        public UnityEvent onPulled = new UnityEvent();

        Pendulum _swing;
        float _lastTravel;
        float _speed;
        bool _wasHeld;
        float _angle;   // the swing the chain was last posed at, radians
        bool _listening;
        bool _ready;

        /// <summary>The swing, radians from hanging straight down.</summary>
        public float Swing
        {
            get
            {
                Init();
                return _swing.Angle;
            }
        }

        /// <summary>Sets the chain from code (builders and tests); the links and handle must be at rest.</summary>
        /// <summary>The pull handle that moves the chain (the showcase demo pulls it).</summary>
        public PullHandle Pull => pull;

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
            // A pendulum as long as the hanging chain: stiffness g / length.
            float length = restPositions != null && restPositions.Length > 0
                ? Mathf.Max(0.02f, pivot.y - restPositions[restPositions.Length - 1].y)
                : 0.1f;
            _swing = new Pendulum { Stiffness = 9.81f / length, Damping = 1.2f };
            _lastTravel = 0f;
            _speed = 0f;
            _wasHeld = false;
            _angle = 0f;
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
            if (pull != null) Tick(Time.deltaTime, pull.IsHeld, pull.Travel);
        }

        /// <summary>One frame: the handle is <paramref name="held"/> or not, pulled <paramref name="travel"/>
        /// metres. A paused frame (dt 0) moves nothing on its own, but still poses the chain where it is:
        /// the pull handle poses the handle every frame, paused or not (review finding 2).</summary>
        public void Tick(float dt, bool held, float travel)
        {
            Init();
            if (!(dt > 0f))
            {
                Pose(travel, _angle);   // the swing it had: a grab or let-go waits for time to run
                return;
            }

            if (held)
            {
                if (!_wasHeld) _swing.Stop();
                _speed = (travel - _lastTravel) / dt;
            }
            else if (_wasHeld)
            {
                _swing.Kick(kickPerSpeed * Mathf.Abs(_speed));
                _speed = 0f;
            }

            _wasHeld = held;
            _lastTravel = travel;
            _angle = held ? 0f : _swing.Update(dt);
            Pose(travel, _angle);
        }

        void Pose(float travel, float angle)
        {
            // Every frame, not only on a change: the pull handle writes the handle's position too.
            if (restPositions == null) return;
            Quaternion r = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.right);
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
    }
}
