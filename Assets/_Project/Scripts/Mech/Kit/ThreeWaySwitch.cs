using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Events;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K2, the three-position toggle (control kit Task 4): <see cref="PokeSwitch"/>'s flick with a
    /// centre stop. The bat tilts about its local X between the down, centre and up angles; a
    /// fingertip in the zone at its tip flicking up or down moves it one position per pass
    /// (<see cref="ThreeWayFlick"/>), with the same give, click and tick. With
    /// <c>springCentre</c> it is momentary: held up or down only while the finger stays.
    /// The fingertip is measured in the bat's state frame (its pose for the current position, without
    /// the give), so the mech moving and the bat's own give don't count as travel.
    /// </summary>
    public class ThreeWaySwitch : MonoBehaviour
    {
        const int SweepSteps = 8;

        [Tooltip("Tilts about its local X axis.")]
        [SerializeField] Transform lever;
        [SerializeField] float downAngle = 25f;
        [SerializeField] float centreAngle;
        [SerializeField] float upAngle = -25f;
        [SerializeField] ThreeWay start = ThreeWay.Centre;
        [Tooltip("Momentary: springs back to centre when the finger leaves.")]
        [SerializeField] bool springCentre;
        [Tooltip("Down is momentary, up stays (ANN LT: TEST springs back to BRT, DIM holds).")]
        [SerializeField] bool springDownOnly;
        [SerializeField] Fingertips fingertips;
        [Tooltip("Centre of the touch zone in the bat's state frame: at its tip.")]
        [SerializeField] Vector3 zoneCentre = new Vector3(0f, 0.02f, 0f);
        [SerializeField] Vector3 zoneSize = new Vector3(0.06f, 0.06f, 0.06f);
        [Tooltip("How far the bat gives under the finger before it snaps, as a part of the step.")]
        [SerializeField] float followFraction = 0.4f;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;

        /// <summary>Raised with the new position on every change (a flick, a spring-back or <see cref="Set"/> with notify).</summary>
        public UnityEvent<ThreeWay> onChanged = new UnityEvent<ThreeWay>();

        ThreeWayFlick _rule;
        AudioClip _click;
        Vector3 _dirUp;
        float _extent;
        int _owner = -1;
        // After a move the zone has moved with the bat: the finger still about it has to leave the
        // whole sweep before it can flick again (as PokeSwitch, final review 1).
        bool _holding;
        float _holdFrom;
        readonly Vector3[] _local = new Vector3[2];
        readonly Vector3[] _prev = new Vector3[2];
        readonly bool[] _in = new bool[2];
        readonly bool[] _tracked = new bool[2];
        readonly bool[] _prevValid = new bool[2];
        Quaternion _rest;
        bool _ready;

        public ThreeWay State { get; private set; }

        /// <summary>While false the switch ignores fingertips.</summary>
        public bool Pokeable { get; set; } = true;

        void Awake()
        {
            Init();
            Set(start, false);
        }

        void Init()
        {
            if (_ready && _rule != null) return;   // a domain reload keeps _ready but drops the rule
            _ready = true;
            // Placed from its prefab, it can't name the scene's rig: take the scene's Fingertips, as PokeSwitch does
            // (look gate 2, owner 2026-12-09: breakers wouldn't push in, three-way switches and buttons did nothing).
            if (fingertips == null) fingertips = FindAnyObjectByType<Fingertips>();
            _rule = new ThreeWayFlick(start, springCentre, springDownOnly: springDownOnly);
            State = start;
            // The bat as authored, without its start tilt.
            if (lever != null) _rest = lever.localRotation * Quaternion.Inverse(Quaternion.Euler(Angle(start), 0f, 0f));
            Vector3 arm = new Vector3(0f, zoneCentre.y, zoneCentre.z);
            Vector3 tangent = arm.sqrMagnitude > 1e-8f ? Vector3.Cross(Vector3.right, arm).normalized : Vector3.forward;
            _dirUp = upAngle >= downAngle ? tangent : -tangent;
            _extent = 0.5f * (Mathf.Abs(_dirUp.x) * zoneSize.x + Mathf.Abs(_dirUp.y) * zoneSize.y + Mathf.Abs(_dirUp.z) * zoneSize.z);
            if (sound == null && Application.isPlaying)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }

            if (sound != null) sound.playOnAwake = false;
            _click = MechSounds.SwitchClick();
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>A fingertip is on it (the showcase demo leaves it alone).</summary>
        public bool Touched => _owner >= 0;

        /// <summary>Flicks the bat from code (the showcase demo): as <see cref="Set"/>, with its click.</summary>
        public void Flick(ThreeWay s)
        {
            Init();
            if (s == State) return;
            Set(s);
            if (sound != null && _click != null) sound.PlayOneShot(_click);
        }

        /// <summary>Sets the position without a flick (no click); <paramref name="notify"/> raises <see cref="onChanged"/>.</summary>
        public void Set(ThreeWay s, bool notify = true)
        {
            Init();
            bool changed = s != State;
            if (changed) Moved(Angle(State));
            State = s;
            _rule.Set(s);
            Pose();
            if (changed && notify) onChanged.Invoke(s);
        }

        /// <summary>One frame: reads the owning fingertip, steps the flick and poses the bat.</summary>
        public void Tick(float dt)
        {
            Init();
            if (lever == null) return;
            Matrix4x4 toState = Frame(Angle(State)).inverse;
            for (int h = 0; h < 2; h++)
            {
                Vector3 world = default;
                _tracked[h] = Pokeable && fingertips != null && fingertips.TryGet((Hand)h, out world);
                if (_tracked[h])
                {
                    _local[h] = toState.MultiplyPoint3x4(world);
                    _in[h] = Inside(_local[h]) || (_holding && InSweep(world));
                }
                else
                {
                    _in[h] = false;
                }
            }

            bool inside = false, entered = false;
            if (_owner >= 0)
            {
                if (_in[_owner]) inside = true;
                else _owner = -1;
            }
            else
            {
                for (int h = 0; h < 2 && !inside; h++)
                {
                    if (_in[h])
                    {
                        _owner = h;
                        inside = entered = true;
                    }
                }
            }

            float along = inside ? Vector3.Dot(_local[_owner] - zoneCentre, _dirUp) : 0f;
            // Coming in: from where it crossed the zone's face, its last sample clamped to the face, but
            // only from a sample one fast flick away. A finger that comes back from far off (tracking
            // regained, a hand swung in from the side) would otherwise count the whole zone as travel,
            // and with two directions that throws it the wrong way.
            float enteredAt = entered && _prevValid[_owner] && Near(_prev[_owner])
                ? Mathf.Clamp(Vector3.Dot(_prev[_owner] - zoneCentre, _dirUp), -_extent, _extent)
                : along;
            float angleBefore = Angle(State);
            int owner = _owner;
            FlickResult result = _rule.Step(inside, along, enteredAt);
            if (!inside) _holding = false;
            for (int h = 0; h < 2; h++)
            {
                _prevValid[h] = _tracked[h];
                _prev[h] = _local[h];
            }

            if (result == FlickResult.Touched && haptics != null) haptics.Pulse(owner == 0 ? Hand.Left : Hand.Right, 0.15f, 0.02f);
            if (result == FlickResult.Flipped)
            {
                Moved(angleBefore);
                State = _rule.State;
                if (sound != null) sound.PlayOneShot(_click);
                if (haptics != null && owner >= 0) haptics.Pulse(owner == 0 ? Hand.Left : Hand.Right, 0.3f, 0.03f);
                onChanged.Invoke(State);
            }

            Pose();
        }

        float Angle(ThreeWay s) => s == ThreeWay.Up ? upAngle : s == ThreeWay.Down ? downAngle : centreAngle;

        bool Inside(Vector3 p)
        {
            Vector3 d = p - zoneCentre;
            return Mathf.Abs(d.x) <= zoneSize.x * 0.5f && Mathf.Abs(d.y) <= zoneSize.y * 0.5f && Mathf.Abs(d.z) <= zoneSize.z * 0.5f;
        }

        // Within one fast flick (3 cm, about 2 m/s at 72 Hz) of the zone's box.
        bool Near(Vector3 p)
        {
            const float Reach = 0.03f;
            Vector3 d = p - zoneCentre;
            return Mathf.Abs(d.x) <= zoneSize.x * 0.5f + Reach && Mathf.Abs(d.y) <= zoneSize.y * 0.5f + Reach && Mathf.Abs(d.z) <= zoneSize.z * 0.5f + Reach;
        }

        bool InSweep(Vector3 world)
        {
            for (int i = 0; i < SweepSteps; i++)
            {
                float angle = Mathf.Lerp(_holdFrom, Angle(State), i / (float)SweepSteps);
                if (Inside(Frame(angle).inverse.MultiplyPoint3x4(world))) return true;
            }

            return false;
        }

        void Moved(float fromAngle)
        {
            _holding = true;
            _holdFrom = fromAngle;
            _prevValid[0] = _prevValid[1] = false;
        }

        Matrix4x4 Frame(float angle)
        {
            Matrix4x4 local = Matrix4x4.TRS(lever.localPosition, _rest * Quaternion.Euler(angle, 0f, 0f), lever.localScale);
            return lever.parent != null ? lever.parent.localToWorldMatrix * local : local;
        }

        void Pose()
        {
            if (lever == null) return;
            float angle = Angle(State);
            int sign = _rule.FollowSign;
            float target = sign == 0 ? angle : Angle((ThreeWay)Mathf.Clamp((int)State + sign, -1, 1));
            float give = followFraction * _rule.Follow01 * (target - angle);
            lever.localRotation = _rest * Quaternion.Euler(angle + give, 0f, 0f);
        }
    }
}
