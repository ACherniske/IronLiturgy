using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A cockpit toggle the pilot pokes with a fingertip (an XRSimpleInteractable with an
    /// XRPokeFilter, the Starter Assets poke button pattern). Each poke flips it, tilts its lever
    /// between two angles, clicks and ticks the poking hand. While <see cref="Locked"/> a poke
    /// buzzes and changes nothing. A select by anything but a poke interactor (a grab, a ray) is ignored.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class PokeSwitch : MonoBehaviour
    {
        [Tooltip("Tilts about its local X axis between the off and on angles.")]
        [SerializeField] Transform lever;
        [SerializeField] float offAngle = -25f;
        [SerializeField] float onAngle = 25f;
        [SerializeField] bool startOn;
        [Tooltip("For a cover that flips over: while on it is poked from the opposite side (the XRPokeFilter's poke axis is reversed), since the raised cover turns its other face to the pilot.")]
        [SerializeField] bool pokeFromTheOtherSideWhenOn;
        [Tooltip("Plays the click (and the buzz while locked). Created at runtime if empty.")]
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;

        /// <summary>Raised with the new state when a poke (or <see cref="Set"/> with notify) changes it.</summary>
        public UnityEvent<bool> onChanged = new UnityEvent<bool>();

        XRSimpleInteractable _interactable;
        XRPokeFilter _pokeFilter;
        PokeAxis _offPokeAxis;
        AudioClip _click;
        AudioClip _buzz;

        /// <summary>The switch is on.</summary>
        public bool IsOn { get; private set; }

        /// <summary>The hand of the last fingertip poke.</summary>
        public Hand LastPokedBy { get; private set; } = Hand.Right;

        /// <summary>While true a poke buzzes and does nothing.</summary>
        public bool Locked { get; set; }

        /// <summary>
        /// While false nothing can poke it: its interactable is off, so XRI never hands it a poke
        /// meant for a switch over or beside it (XRI gives a poke to the pokable whose attach point
        /// is nearest the fingertip).
        /// </summary>
        public bool Pokeable
        {
            get => Interactable.enabled;
            set => Interactable.enabled = value;
        }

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

        XRSimpleInteractable Interactable => _interactable != null ? _interactable : (_interactable = GetComponent<XRSimpleInteractable>());

        void Awake()
        {
            _interactable = GetComponent<XRSimpleInteractable>();
            _pokeFilter = GetComponent<XRPokeFilter>();
            if (_pokeFilter != null && _pokeFilter.pokeConfiguration.Value != null)
            {
                _offPokeAxis = _pokeFilter.pokeConfiguration.Value.pokeDirection;
            }

            if (sound == null)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }

            sound.playOnAwake = false;
            _click = MechSounds.SwitchClick();
            _buzz = MechSounds.OverheatBuzz();
            Set(startOn, false);
        }

        void OnEnable() => _interactable.selectEntered.AddListener(OnPoked);

        void OnDisable() => _interactable.selectEntered.RemoveListener(OnPoked);

        /// <summary>Sets the switch without a poke (no click); <paramref name="notify"/> raises <see cref="onChanged"/>.</summary>
        public void Set(bool on, bool notify = true)
        {
            bool changed = on != IsOn;
            IsOn = on;
            if (lever != null)
            {
                lever.localRotation = Rest * Quaternion.Euler(on ? onAngle : offAngle, 0f, 0f);
            }

            if (pokeFromTheOtherSideWhenOn && _pokeFilter != null && _pokeFilter.pokeConfiguration.Value != null)
            {
                _pokeFilter.pokeConfiguration.Value.pokeDirection = on ? Opposite(_offPokeAxis) : _offPokeAxis;
            }

            if (changed && notify)
            {
                onChanged.Invoke(on);
            }
        }

        static PokeAxis Opposite(PokeAxis axis)
        {
            switch (axis)
            {
                case PokeAxis.X: return PokeAxis.NegativeX;
                case PokeAxis.Y: return PokeAxis.NegativeY;
                case PokeAxis.Z: return PokeAxis.NegativeZ;
                case PokeAxis.NegativeX: return PokeAxis.X;
                case PokeAxis.NegativeY: return PokeAxis.Y;
                case PokeAxis.NegativeZ: return PokeAxis.Z;
                default: return axis;
            }
        }

        void OnPoked(SelectEnterEventArgs args)
        {
            // Only a fingertip poke flips it. The poke filter lets any other select through, so a
            // grip or a ray landing on the switch would otherwise flip it (review R3).
            if (!(args.interactorObject is XRPokeInteractor))
            {
                return;
            }

            Hand hand = args.interactorObject.handedness == InteractorHandedness.Left
                ? Hand.Left
                : Hand.Right;
            LastPokedBy = hand;

            if (Locked)
            {
                sound.PlayOneShot(_buzz, 0.6f);
                return;
            }

            Set(!IsOn);
            sound.PlayOneShot(_click);
            if (haptics != null)
            {
                haptics.Pulse(hand, 0.3f, 0.03f);
            }
        }
    }
}
