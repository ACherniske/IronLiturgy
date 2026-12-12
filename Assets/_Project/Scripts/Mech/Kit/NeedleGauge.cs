using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K12, a needle gauge (control kit Task 10): <see cref="needle"/> turns about its rest's up axis
    /// (the dial's face normal) through <see cref="sweepDegrees"/>, centred on straight up the dial,
    /// clockwise as the reading rises, following <see cref="Target"/> (0..1) on a
    /// <see cref="NeedleSpring"/>. A white index <see cref="mark"/> sits at <see cref="markAt"/> (a
    /// limit line, set per gauge). An output: nothing to grab. The seam for the tests is <see cref="Tick"/>.
    /// </summary>
    public class NeedleGauge : MonoBehaviour
    {
        [Tooltip("Turns about its rest's up axis; its origin on the spindle.")]
        [SerializeField] Transform needle;
        [Tooltip("A white index mark round the same spindle (optional).")]
        [SerializeField] Transform mark;
        [SerializeField] float sweepDegrees = 240f;
        [Tooltip("Where the white mark stands, 0..1 of the sweep.")]
        [SerializeField, Range(0f, 1f)] float markAt = 0.8f;
        [Tooltip("The reading at start, 0..1.")]
        [SerializeField, Range(0f, 1f)] float startTarget;
        [SerializeField, HideInInspector] Quaternion needleRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion markRest = Quaternion.identity;
        [SerializeField, HideInInspector] bool hasRest;

        NeedleSpring _spring;
        float _posed = float.NaN;
        bool _ready;

        /// <summary>The reading the needle heads for, 0..1 (beyond that it rests on a stop).</summary>
        public float Target
        {
            get => float.IsNaN(_target) ? startTarget : _target;
            set => _target = value;
        }

        float _target = float.NaN;   // NaN until set: the start reading (a reading set before Awake is kept)

        /// <summary>ANN LT at TEST (<see cref="LampTest"/>): the needle sweeps to full scale and holds there; off, it
        /// goes back to <see cref="Target"/>, which its owner kept writing.</summary>
        public bool Test { get; set; }

        /// <summary>Where the needle points now, 0..1.</summary>
        public float Reading
        {
            get
            {
                Init();
                return _spring.Value;
            }
        }

        /// <summary>Sets the gauge from code (builders and tests); the needle and mark must be at their authored rest (straight up the dial).</summary>
        public void Bind(Transform needleTransform, Transform markTransform, float sweep, float markPosition)
        {
            if (!hasRest || needle != needleTransform)
            {
                needleRest = needleTransform.localRotation;
                markRest = markTransform != null ? markTransform.localRotation : Quaternion.identity;
            }

            hasRest = true;
            needle = needleTransform;
            mark = markTransform;
            sweepDegrees = sweep;
            markAt = markPosition;
            _ready = false;
            Init();
        }

        void Awake() => Init();

        void Init()
        {
            if (_ready) return;
            _ready = true;
            _spring = new NeedleSpring();
            _posed = float.NaN;
            if (!hasRest && needle != null)
            {
                needleRest = needle.localRotation;
                markRest = mark != null ? mark.localRotation : Quaternion.identity;
                hasRest = true;
            }

            if (mark != null) mark.localRotation = markRest * Quaternion.Euler(0f, AngleAt(markAt), 0f);
            Pose();
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>One frame: the needle swings toward the target. A paused frame (dt 0) moves nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            _spring.Tick(Test ? 1f : Target, dt);
            Pose();
        }

        float AngleAt(float reading) => (reading - 0.5f) * sweepDegrees;

        void Pose()
        {
            float v = _spring.Value;
            if (needle == null || v == _posed) return;
            _posed = v;
            needle.localRotation = needleRest * Quaternion.Euler(0f, AngleAt(v), 0f);
        }
    }
}
