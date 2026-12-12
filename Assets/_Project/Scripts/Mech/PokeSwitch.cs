using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Events;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A cockpit switch the pilot flicks with a fingertip: a toggle, a cover or the breech lid. Its
    /// lever tilts about its local X between two angles. A fingertip in the touch zone (a box at the
    /// lever's free end) moving the way the free end swings throws it (<see cref="FlickRule"/>): the
    /// lever gives under the finger, then snaps over with a click and a tick on that hand. One flip
    /// per pass. While <see cref="Locked"/> a flick wobbles and buzzes and changes nothing.
    /// The fingertip is measured in the lever's state frame (its pose for the current state, without
    /// the give), so the mech walking or turning and the lever's own give don't count as travel.
    /// </summary>
    public class PokeSwitch : MonoBehaviour
    {
        const float WobbleSeconds = 0.15f;
        const float WobbleDegrees = 4f;

        [Tooltip("Tilts about its local X axis between the off and on angles.")]
        [SerializeField] Transform lever;
        [SerializeField] float offAngle = -25f;
        [SerializeField] float onAngle = 25f;
        [SerializeField] bool startOn;
        [SerializeField] Fingertips fingertips;
        [Tooltip("Centre of the touch zone in the lever's state frame: at its free end.")]
        [SerializeField] Vector3 zoneCentre = new Vector3(0f, 0.03f, 0f);
        [Tooltip("Size of the touch zone in the lever's state frame, in metres.")]
        [SerializeField] Vector3 zoneSize = new Vector3(0.06f, 0.06f, 0.06f);
        [Tooltip("How far the lever gives under the finger before it snaps, as a part of its swing.")]
        [SerializeField] float followFraction = 0.4f;
        [Tooltip("Plays the click (and the buzz while locked). Created at runtime if empty.")]
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;

        /// <summary>Raised with the new state when a flick (or <see cref="Set"/> with notify) changes it.</summary>
        public UnityEvent<bool> onChanged = new UnityEvent<bool>();

        FlickRule _rule;
        AudioClip _click;
        AudioClip _buzz;
        Vector3 _dirOn;
        float _extent;     // half the zone's depth along the flick direction
        int _owner = -1;   // the hand whose fingertip owns the zone (0 left, 1 right), -1 none
        // After a flip or a Set the zone has moved with the lever: the finger that is still about it
        // has to leave the whole sweep (the zone at every angle from the old state to the new) before
        // it can flick again, or the pull-back out of the moved zone flips it back (final review 1).
        bool _holding;
        float _holdFrom;
        const int SweepSteps = 8;
        // Each hand's fingertip this frame and last frame, in the state frame (final review 2).
        readonly Vector3[] _local = new Vector3[2];
        readonly Vector3[] _prev = new Vector3[2];
        readonly bool[] _in = new bool[2];
        readonly bool[] _tracked = new bool[2];
        readonly bool[] _prevValid = new bool[2];
        float _wobble;
        float _wobbleClock;
        bool _ready;

        /// <summary>The switch is on.</summary>
        public bool IsOn { get; private set; }

        /// <summary>The hand of the last flick.</summary>
        public Hand LastPokedBy { get; private set; } = Hand.Right;

        /// <summary>While true a flick wobbles, buzzes and does nothing.</summary>
        public bool Locked { get; set; }

        /// <summary>While false the switch ignores fingertips (the arm switch under its shut cover).</summary>
        public bool Pokeable { get; set; } = true;

        // The lever as authored without its start tilt; the tilt goes on top of it, so a lever authored
        // turned (the breech lid, a quarter turn to lie along its rail) keeps that turn (headset run).
        Quaternion Rest
        {
            get
            {
                if (!_hasRest)
                {
                    _hasRest = true;
                    _rest = lever.localRotation * Quaternion.Inverse(Quaternion.Euler(startOn ? onAngle : offAngle, 0f, 0f));
                }

                return _rest;
            }
        }

        Quaternion _rest;
        bool _hasRest;

        void Awake()
        {
            // A switch inside a prefab (the throttle's AUX toggles) can't name the scene's rig: empty, it
            // takes the scene's Fingertips (headset check, owner 2026-12-08).
            if (fingertips == null) fingertips = FindAnyObjectByType<Fingertips>();
            Init();
            Set(startOn, false);
        }

        void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            _rule = new FlickRule(startOn);
            IsOn = startOn;
            // "On" is the way the free end swings from off to on: the tangent of the zone centre about the hinge (local X).
            Vector3 arm = new Vector3(0f, zoneCentre.y, zoneCentre.z);
            Vector3 tangent = arm.sqrMagnitude > 1e-8f ? Vector3.Cross(Vector3.right, arm).normalized : Vector3.forward;
            _dirOn = onAngle >= offAngle ? tangent : -tangent;
            _extent = 0.5f * (Mathf.Abs(_dirOn.x) * zoneSize.x + Mathf.Abs(_dirOn.y) * zoneSize.y + Mathf.Abs(_dirOn.z) * zoneSize.z);
            if (sound == null && Application.isPlaying)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }

            if (sound != null) sound.playOnAwake = false;
            _click = MechSounds.SwitchClick();
            _buzz = MechSounds.OverheatBuzz();
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>A fingertip is on it (the showcase demo leaves it alone).</summary>
        public bool Touched => _owner >= 0;

        /// <summary>Flicks the switch from code (the showcase demo): as <see cref="Set"/>, with its click.</summary>
        public void Flick(bool on)
        {
            Init();
            if (on == IsOn) return;
            Set(on);
            if (sound != null && _click != null) sound.PlayOneShot(_click);
        }

        /// <summary>Sets the switch without a flick (no click); <paramref name="notify"/> raises <see cref="onChanged"/>.</summary>
        public void Set(bool on, bool notify = true)
        {
            Init();
            bool changed = on != IsOn;
            if (changed) Moved(StateAngle);
            IsOn = on;
            _rule.Set(on);
            _wobble = 0f;
            Pose(0f);
            if (changed && notify)
            {
                onChanged.Invoke(on);
            }
        }

        /// <summary>One frame: reads the owning fingertip, steps the flick and poses the lever.</summary>
        public void Tick(float dt)
        {
            Init();
            if (lever == null)
            {
                return;
            }

            Matrix4x4 toState = StateFrame().inverse;
            for (int h = 0; h < 2; h++)
            {
                _tracked[h] = Pokeable && fingertips != null && fingertips.TryGet((Hand)h, out Vector3 world) && Track(h, world, toState);
                if (!_tracked[h]) _in[h] = false;
            }

            bool inside = false;
            bool entered = false;
            if (_owner >= 0)
            {
                // The owner keeps the zone until it leaves (or loses tracking); the other hand can come in next frame.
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

            float along = inside ? Vector3.Dot(_local[_owner] - zoneCentre, _dirOn) : 0f;
            // Coming in: from where it crossed the zone's face, its last sample clamped to the face.
            float enteredAt = entered && _prevValid[_owner]
                ? Mathf.Clamp(Vector3.Dot(_prev[_owner] - zoneCentre, _dirOn), -_extent, _extent)
                : along;
            float angleBefore = StateAngle;
            FlickResult result = _rule.Step(inside, along, Locked, enteredAt);
            if (!inside) _holding = false;
            for (int h = 0; h < 2; h++)
            {
                _prevValid[h] = _tracked[h];
                _prev[h] = _local[h];
            }

            Hand hand = _owner == 0 ? Hand.Left : Hand.Right;
            switch (result)
            {
                case FlickResult.Touched:
                    if (haptics != null) haptics.Pulse(hand, 0.15f, 0.02f);
                    break;
                case FlickResult.Refused:
                    LastPokedBy = hand;
                    _wobble = WobbleSeconds;
                    _wobbleClock = 0f;
                    if (sound != null) sound.PlayOneShot(_buzz, 0.6f);
                    break;
                case FlickResult.Flipped:
                    LastPokedBy = hand;
                    Moved(angleBefore);
                    IsOn = _rule.IsOn;
                    if (sound != null) sound.PlayOneShot(_click);
                    if (haptics != null) haptics.Pulse(hand, 0.3f, 0.03f);
                    onChanged.Invoke(IsOn);
                    break;
            }

            float wobbleAngle = 0f;
            if (_wobble > 0f)
            {
                _wobble = Mathf.Max(0f, _wobble - dt);
                _wobbleClock += dt;
                wobbleAngle = WobbleDegrees * Mathf.Sin(_wobbleClock * 60f) * (_wobble / WobbleSeconds);
            }

            Pose(wobbleAngle);
        }

        /// <summary>Whether a world point is in the touch zone for the current state.</summary>
        public bool InZone(Vector3 world)
        {
            Init();
            return lever != null && Inside(StateFrame().inverse.MultiplyPoint3x4(world));
        }

        // The fingertip of hand h in the state frame; whether it is in the zone (or, while holding, the sweep).
        bool Track(int h, Vector3 world, Matrix4x4 toState)
        {
            _local[h] = toState.MultiplyPoint3x4(world);
            _in[h] = Inside(_local[h]) || (_holding && InSweep(world));
            return true;
        }

        bool InSweep(Vector3 world)
        {
            for (int i = 0; i < SweepSteps; i++)
            {
                float angle = Mathf.Lerp(_holdFrom, StateAngle, i / (float)SweepSteps);
                if (Inside(Frame(angle).inverse.MultiplyPoint3x4(world))) return true;
            }

            return false;
        }

        // The zone moved (a flip or a Set from <paramref name="fromAngle"/>): hold the finger off the
        // sweep, and last frame's samples are in the old frame.
        void Moved(float fromAngle)
        {
            _holding = true;
            _holdFrom = fromAngle;
            _prevValid[0] = _prevValid[1] = false;
        }

        bool Inside(Vector3 p)
        {
            Vector3 d = p - zoneCentre;
            return Mathf.Abs(d.x) <= zoneSize.x * 0.5f && Mathf.Abs(d.y) <= zoneSize.y * 0.5f && Mathf.Abs(d.z) <= zoneSize.z * 0.5f;
        }

        float StateAngle => IsOn ? onAngle : offAngle;

        // The lever's pose for the current state, without the give or the wobble, in the world.
        Matrix4x4 StateFrame() => Frame(StateAngle);

        Matrix4x4 Frame(float angle)
        {
            Matrix4x4 local = Matrix4x4.TRS(lever.localPosition, Rest * Quaternion.Euler(angle, 0f, 0f), lever.localScale);
            return lever.parent != null ? lever.parent.localToWorldMatrix * local : local;
        }

        void Pose(float extraDegrees)
        {
            if (lever == null) return;
            float other = IsOn ? offAngle : onAngle;
            float give = followFraction * _rule.Follow01 * (other - StateAngle);
            lever.localRotation = Rest * Quaternion.Euler(StateAngle + give + extraDegrees, 0f, 0f);
        }
    }
}
