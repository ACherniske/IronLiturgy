using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The round counter (overhead panels plan, Task 6): three number wheels behind a window, hundreds,
    /// tens and units, on an axle along the part's X. <see cref="Show"/> sets the count (0-999); each
    /// wheel rolls toward its digit at <see cref="DigitsPerSecond"/>, 36 degrees a digit, the way the
    /// count went (counting down rolls the digits down the window, as a mechanical counter does: 0 -> 9
    /// is one digit down, not nine up). Counting up rolls a digit up the face (the kit's -Z: the
    /// window's point turns toward -Z). An output: nothing to grab. The seam for the tests is <see cref="Tick"/>.
    /// </summary>
    public class RoundCounter : MonoBehaviour
    {
        public const float DigitsPerSecond = 10f;
        public const float DegreesPerDigit = 36f;
        public const int Max = 999;

        [SerializeField] Transform hundreds;
        [SerializeField] Transform tens;
        [SerializeField] Transform units;
        [Tooltip("The count at start, 0-999.")]
        [SerializeField, Range(0, Max)] int startValue;
        [SerializeField, HideInInspector] Quaternion hundredsRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion tensRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion unitsRest = Quaternion.identity;
        [SerializeField, HideInInspector] bool hasRest;

        // Each wheel's place, in digits 0..10 (0 and 10 the same face); [0] hundreds, [1] tens, [2] units.
        readonly float[] _place = new float[3];
        readonly float[] _posed = { float.NaN, float.NaN, float.NaN };
        int _shown;
        int _direction = 1;
        bool _ready;

        /// <summary>The count last shown (clamped to 0-999); the wheels may still be rolling to it.</summary>
        public int Shown
        {
            get
            {
                Init();
                return _shown;
            }
        }

        /// <summary>Sets the counter from code (builders and tests); the wheels must be at their authored rest (0 in the window).</summary>
        public void Bind(Transform hundredsWheel, Transform tensWheel, Transform unitsWheel)
        {
            if (!hasRest || units != unitsWheel)
            {
                hundredsRest = hundredsWheel.localRotation;
                tensRest = tensWheel.localRotation;
                unitsRest = unitsWheel.localRotation;
            }

            hasRest = true;
            hundreds = hundredsWheel;
            tens = tensWheel;
            units = unitsWheel;
            _ready = false;
            Init();
        }

        void Awake() => Init();

        void Init()
        {
            if (_ready) return;
            _ready = true;
            if (!hasRest && units != null)
            {
                hundredsRest = hundreds != null ? hundreds.localRotation : Quaternion.identity;
                tensRest = tens != null ? tens.localRotation : Quaternion.identity;
                unitsRest = units.localRotation;
                hasRest = true;
            }

            _shown = Mathf.Clamp(startValue, 0, Max);
            _place[0] = _shown / 100;
            _place[1] = _shown / 10 % 10;
            _place[2] = _shown % 10;
            for (int i = 0; i < 3; i++) _posed[i] = float.NaN;
            Pose();
        }

        /// <summary>The count to show, clamped to 0-999; the wheels roll to it the way it went.</summary>
        public void Show(int value)
        {
            Init();
            value = Mathf.Clamp(value, 0, Max);
            if (value != _shown) _direction = value > _shown ? 1 : -1;
            _shown = value;
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>One frame: each wheel rolls toward its digit. A paused frame (dt 0) moves nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (dt <= 0f) return;
            float step = DigitsPerSecond * dt;
            Roll(0, _shown / 100, step);
            Roll(1, _shown / 10 % 10, step);
            Roll(2, _shown % 10, step);
            Pose();
        }

        void Roll(int wheel, int digit, float step)
        {
            float place = _place[wheel];
            // How far to go the way the count went, 0..10 digits.
            float left = _direction > 0 ? Mathf.Repeat(digit - place, 10f) : Mathf.Repeat(place - digit, 10f);
            if (left < 1e-5f || left > 10f - 1e-5f)
            {
                _place[wheel] = digit;
                return;
            }

            _place[wheel] = Mathf.Repeat(place + _direction * Mathf.Min(step, left), 10f);
        }

        void Pose()
        {
            PoseWheel(0, hundreds, hundredsRest);
            PoseWheel(1, tens, tensRest);
            PoseWheel(2, units, unitsRest);
        }

        void PoseWheel(int i, Transform wheel, Quaternion rest)
        {
            float place = _place[i];
            if (wheel == null || place == _posed[i]) return;
            _posed[i] = place;
            // A digit up turns the window's point toward -Z: about -X in Unity's left-handed turn.
            wheel.localRotation = Quaternion.AngleAxis(-place * DegreesPerDigit, Vector3.right) * rest;
        }
    }
}
