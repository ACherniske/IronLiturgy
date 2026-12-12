using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K7, the key and keyhole (control kit Task 7), through <see cref="KeyRule"/>. The key is a loose
    /// grab item; a socket in the barrel (the cockpit's socket pattern, as the cell slot) takes it.
    /// Seated, the hand that reaches for it gets the barrel instead: a two-position
    /// <see cref="RotaryKnob"/> (OFF, ON a quarter turn clockwise) that the key turns with. With the
    /// barrel at its OFF stop, pulling it straight out of the panel (<see cref="pullOut"/>, measured
    /// from where the hand was when the barrel last reached OFF) hands the key back to that hand; at ON,
    /// or part-way round, it's locked in. A key let go away from the keyhole goes back into it after
    /// <see cref="homeAfter"/> seconds (the showcase has no floor to land on). A key with a home of its own (a
    /// <see cref="LooseItem"/>: the cockpit's master key on its hook, cockpit move plan Task 5) starts there, not in the
    /// keyhole, and goes back there, not to the keyhole; <see cref="ColdStart"/> turns the barrel OFF and sends it home.
    /// This is also the select and hover filter on the key, the barrel and the socket: hands take the
    /// key only while it's out, the barrel only while a key is in, and the socket only this key, only
    /// when out; a grab already made is kept.
    /// Seams for the tests: <see cref="Seat"/> (the socket took the key), <see cref="TrackPull"/>,
    /// <see cref="Tick"/>.
    /// </summary>
    public class KeySwitch : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
    {
        [Tooltip("The barrel: a two-position rotary (OFF, ON at 90 degrees).")]
        [SerializeField] RotaryKnob turn;
        [SerializeField] XRGrabInteractable key;
        [Tooltip("Where a seated key's origin (its bit tip) sits; a child of the barrel, so it turns with it.")]
        [SerializeField] Transform seat;
        [SerializeField] XRSocketInteractor socket;
        [Tooltip("How far the held barrel must be pulled straight out at OFF to take the key out, metres.")]
        [SerializeField] float pullOut = 0.03f;
        [Tooltip("The barrel counts as at its OFF stop within this many degrees of it.")]
        [SerializeField] float offSlack = 10f;
        [Tooltip("A key let go further than homeDistance from the keyhole goes back in after this many seconds.")]
        [SerializeField] float homeAfter = 2f;
        [SerializeField] float homeDistance = 0.3f;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;

        /// <summary>Raised once per change: true at ON, false back at OFF (not on taking it out).</summary>
        public UnityEvent<bool> onTurned = new UnityEvent<bool>();

        KeyRule _rule;
        float _pullFrom;
        float _awayFor;
        bool _removing;
        bool _handingOver;
        bool _quiet;
        AudioClip _seatClip;
        LooseItem _keyHome;
        bool _ready;

        public KeyState State => Rule.State;

        /// <summary>The turning barrel (the showcase demo turns it with <see cref="RotaryKnob.Drive"/>).</summary>
        public RotaryKnob Barrel => turn;

        /// <summary>A hand is on the barrel or the key. The keyhole socket holding (and hovering) the
        /// seated key isn't a hand.</summary>
        public bool Touched => (turn != null && turn.Touched) || (key != null && HandOn(key));

        static bool HandOn(XRBaseInteractable item)
        {
            foreach (var i in item.interactorsHovering) if (!(i is XRSocketInteractor)) return true;
            foreach (var i in item.interactorsSelecting) if (!(i is XRSocketInteractor)) return true;
            return false;
        }

        public bool canProcess => isActiveAndEnabled;

        KeyRule Rule
        {
            get
            {
                Init();
                return _rule;
            }
        }

        /// <summary>Sets the switch from code (builders and tests, at edit time: it starts the key out).</summary>
        public void Bind(RotaryKnob barrel, XRGrabInteractable keyItem, Transform keySeat, XRSocketInteractor keyhole = null)
        {
            Unhook();
            turn = barrel;
            key = keyItem;
            seat = keySeat;
            socket = keyhole;
            _ready = false;
            Init();
        }

        void Awake() => Init();

        void Init()
        {
            if (_ready) return;
            _ready = true;
            _rule = new KeyRule();
            _keyHome = key != null ? key.GetComponent<LooseItem>() : null;
            if (turn != null) turn.Changed += OnTurn;
            if (socket != null)
            {
                socket.selectEntered.AddListener(OnSocketEntered);
                socket.selectExited.AddListener(OnSocketExited);
            }

            if (turn != null) turn.selectEntered.AddListener(OnBarrelGrabbed);
            if (sound == null && Application.isPlaying)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }

            if (sound != null) sound.playOnAwake = false;
            _seatClip = MechSounds.SwitchClick();
            // The key sits inside the barrel's grab volume when seated: they must never push each other.
            if (Application.isPlaying && key != null && turn != null)
                foreach (var a in key.colliders)
                    foreach (var b in turn.colliders)
                        if (a != null && b != null) Physics.IgnoreCollision(a, b);
        }

        void Unhook()
        {
            if (!_ready) return;
            if (turn != null)
            {
                turn.Changed -= OnTurn;
                turn.selectEntered.RemoveListener(OnBarrelGrabbed);
            }

            if (socket != null)
            {
                socket.selectEntered.RemoveListener(OnSocketEntered);
                socket.selectExited.RemoveListener(OnSocketExited);
            }
        }

        void OnDestroy() => Unhook();

        void Start()
        {
            if (_keyHome == null && socket != null && key != null && socket.interactionManager != null)
            {
                _quiet = true;
                socket.interactionManager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)key);
                _quiet = false;
            }
        }

        void LateUpdate()
        {
            if (turn != null && turn.isSelected)
                TrackPull(turn.interactorsSelecting[0].GetAttachTransform(turn).position, false);
            Tick();
            GoHomeIfDropped(Time.deltaTime);
        }

        // A key let go away from the keyhole goes back in after a while.
        void GoHomeIfDropped(float dt)
        {
            if (_keyHome != null || Rule.State != KeyState.Out || key == null || socket == null || key.isSelected || seat == null ||
                Vector3.Distance(key.transform.position, seat.position) < homeDistance)
            {
                _awayFor = 0f;
                return;
            }

            _awayFor += dt;
            if (_awayFor < homeAfter || socket.interactionManager == null) return;
            _awayFor = 0f;
            var body = key.GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            key.transform.SetPositionAndRotation(seat.position, seat.rotation);
            socket.interactionManager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)key);
        }

        /// <summary>
        /// Back to cold (the settings' Cold Start): the barrel to OFF, the key out of the keyhole and, if it has a home
        /// of its own, back there (the cockpit's key on its hook), wherever it was: in the keyhole, in a hand or loose.
        /// </summary>
        public void ColdStart()
        {
            Init();
            if (turn != null)
            {
                turn.Drive(0f);
                turn.EndDrive();
            }

            if (Rule.State == KeyState.On && Rule.Turn(false)) onTurned.Invoke(false);
            if (Rule.State == KeyState.Seated)
            {
                Rule.TryRemove();
                _removing = true;
                try
                {
                    if (socket != null && key != null && socket.interactionManager != null && socket.IsSelecting(key))
                        socket.interactionManager.SelectExit((IXRSelectInteractor)socket, (IXRSelectInteractable)key);
                }
                finally
                {
                    _removing = false;
                }
            }

            if (_keyHome != null) _keyHome.GoHome();
        }

        /// <summary>
        /// The key in the keyhole and ON at once (the start-up's power-up), from wherever it was: out of a hand or off its
        /// hook into the socket (or, with no interaction manager, as edit-mode tests run, seated by the rule alone).
        /// </summary>
        public void SeatAndTurnOn()
        {
            Init();
            if (Rule.State == KeyState.Out && key != null)
            {
                if (seat != null) key.transform.SetPositionAndRotation(seat.position, seat.rotation);
                var manager = socket != null ? socket.interactionManager : null;
                if (manager != null && !socket.IsSelecting(key))
                {
                    if (key.isSelected) manager.CancelInteractableSelection((IXRSelectInteractable)key);
                    manager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)key);
                }

                if (Rule.State == KeyState.Out) Seat();
            }

            if (turn != null)
            {
                turn.Drive(turn.StepDegrees);
                turn.EndDrive();
            }
        }

        // ---- seams -------------------------------------------------------------------------------

        /// <summary>The key goes in (the socket took it). True when it changed the state.</summary>
        public bool Seat()
        {
            if (!Rule.Seat()) return false;
            // The barrel may have been left at ON (turned by anything while out): the key is ON then.
            if (turn != null && turn.Index == 1 && Rule.Turn(true)) onTurned.Invoke(true);
            Tick();
            if (!_quiet && sound != null && _seatClip != null) sound.PlayOneShot(_seatClip, 1f);
            return true;
        }

        /// <summary>Holds a seated key on the barrel's keyhole, so it turns with the barrel.</summary>
        public void Tick()
        {
            if (Rule.State == KeyState.Out || key == null || seat == null) return;
            key.transform.SetPositionAndRotation(seat.position, seat.rotation);
        }

        /// <summary>
        /// The hand holding the barrel is at <paramref name="handWorld"/> (<paramref name="atGrab"/>: it
        /// just took it). Until the barrel is at its OFF stop the pull is measured from where the hand is
        /// (so a hand already out when the barrel comes back to OFF isn't a pull); from there, pulled
        /// straight out far enough, the key comes out into that hand. True when it came out.
        /// </summary>
        public bool TrackPull(Vector3 handWorld, bool atGrab)
        {
            Transform panel = turn != null ? turn.transform : transform;
            float outward = panel.InverseTransformPoint(handWorld).y;   // along the panel normal, in the panel's frame
            bool atOff = Rule.State == KeyState.Seated && (turn == null || (turn.Index == 0 && turn.Angle < offSlack));
            if (atGrab || !atOff)
            {
                _pullFrom = outward;
                return false;
            }

            if (outward - _pullFrom < pullOut) return false;
            return TakeOut();
        }

        bool TakeOut()
        {
            if (Rule.State != KeyState.Seated) return false;
            if (turn == null || !turn.isSelected || turn.interactionManager == null || key == null)
                return Rule.TryRemove();   // the test seam: no XRI to hand over through

            // Hand the grab over: the barrel lets go (at OFF); the hand must be able to take the key
            // (the cockpit filter: its grab sphere on it) or it keeps the barrel; the socket lets go;
            // the hand takes the key.
            IXRSelectInteractor hand = turn.interactorsSelecting[0];
            XRInteractionManager manager = turn.interactionManager;
            manager.SelectExit(hand, turn);
            bool can;
            _handingOver = true;
            try
            {
                can = manager.IsSelectPossible(hand, key);
            }
            finally
            {
                _handingOver = false;
            }

            if (!can)
            {
                manager.SelectEnter(hand, turn);
                return false;
            }

            Rule.TryRemove();
            _removing = true;
            try
            {
                if (socket != null && socket.IsSelecting(key)) manager.SelectExit((IXRSelectInteractor)socket, (IXRSelectInteractable)key);
            }
            finally
            {
                _removing = false;
            }

            manager.SelectEnter(hand, (IXRSelectInteractable)key);
            if (haptics != null) haptics.Pulse(hand.handedness == InteractorHandedness.Right ? Hand.Right : Hand.Left, 0.4f, 0.05f);
            return true;
        }

        // ---- events ------------------------------------------------------------------------------

        void OnTurn(int index)
        {
            bool on = index == 1;
            if (Rule.Turn(on)) onTurned.Invoke(on);
        }

        void OnBarrelGrabbed(SelectEnterEventArgs args) =>
            TrackPull(args.interactorObject.GetAttachTransform(turn).position, true);

        void OnSocketEntered(SelectEnterEventArgs args)
        {
            if (key != null && (Object)args.interactableObject == key) Seat();
        }

        void OnSocketExited(SelectExitEventArgs args)
        {
            if (_removing || key == null || (Object)args.interactableObject != key) return;
            // The key left some other way (the socket switched off): it's out, and off.
            if (Rule.State == KeyState.On && Rule.Turn(false)) onTurned.Invoke(false);
            Rule.TryRemove();
        }

        // ---- the select filter (on the key, the barrel and the socket) ---------------------------

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (interactable.interactorsSelecting.Contains(interactor)) return true;   // keep a grab already made
            return Allows(interactor, interactable);
        }

        bool IXRHoverFilter.Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) =>
            Allows(interactor, interactable);

        bool Allows(IXRInteractor interactor, IXRInteractable interactable)
        {
            bool keyOut = Rule.State == KeyState.Out;
            bool isSocket = interactor is XRSocketInteractor;
            if (key != null && (Object)interactable == key)
            {
                if (isSocket) return (Object)interactor == socket && keyOut;
                return keyOut || _handingOver;
            }

            if (turn != null && (Object)interactable == turn) return !keyOut && !isSocket;
            if (socket != null && (Object)interactor == socket) return false;   // the keyhole takes only its key
            return true;
        }
    }
}
