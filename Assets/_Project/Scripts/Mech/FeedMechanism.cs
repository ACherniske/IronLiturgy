using System;
using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The chain-fed reload on the right console: a box mount (socket), the chain tab dragged along
    /// the cradle, the breech lid (a fingertip-poked flap) and the prime lever. It drives
    /// <see cref="ChainFeed"/> from those controls, times each reload (<see cref="ReloadClock"/>, from the box
    /// leaving to the prime) and keeps the visible chain and the mounted box's rounds in step with the feed.
    /// Weapon arm plan Task 5 (design 6): the tip lever, pulled toward the pilot, tips the cradle bed outboard;
    /// past the tip point with the lid open the mounted box (full or empty) is dumped: it slides down the bed,
    /// pushes the sprung flap open, leaves at the chute exit with the kick and the mech's speed, and the flap
    /// slaps shut behind it. With the lid shut the bed stops at a few degrees. Let go, lever and bed spring back
    /// (the bed after a running slide). The handlers the XRI events call are public, and <see cref="Tick"/>,
    /// so EditMode tests can drive the ritual without sockets or Play.
    /// </summary>
    public class FeedMechanism : MonoBehaviour, IXRSelectFilter
    {
        [Tooltip("Socket on the box mount; interaction layer AmmoBox only.")]
        [SerializeField] XRSocketInteractor mount;
        [Tooltip("The first link at the box mouth: drag it along the cradle to lay the chain.")]
        [SerializeField] PullHandle chainTab;
        [Tooltip("The breech lid: on = shut.")]
        [SerializeField] PokeSwitch lid;
        [SerializeField] PullHandle primeLever;
        [SerializeField] ChainView chain;
        [Tooltip("A dumped box leaves from here, along its forward.")]
        [SerializeField] Transform chuteExit;
        [SerializeField] float kickSpeed = 2f;
        [SerializeField] float fadeSeconds = 10f;
        [Tooltip("Its speed is added to a dumped box.")]
        [SerializeField] MechMover mover;
        [SerializeField] MechHaptics haptics;
        [Tooltip("With startPowered (restarts, testing) a full chain is loaded from the rack at start.")]
        [SerializeField] MechPower power;
        [SerializeField] AmmoRack rack;
        [Tooltip("3D source at the cradle. Created at runtime if empty.")]
        [SerializeField] AudioSource sfx;
        [Header("Tip lever (weapon arm Task 5)")]
        [Tooltip("Sprung; rests forward (1). Pulled toward the pilot (to 0) it tips the bed.")]
        [SerializeField] KitLever tipLever;
        [Tooltip("The cradle bed: tilts about bedAxis (its own frame) with the lever's pull.")]
        [SerializeField] Transform bed;
        [SerializeField] Vector3 bedAxis = Vector3.back;
        [Tooltip("The sprung flap in the wall: swings out about flapAxis (its own frame) as the box passes.")]
        [SerializeField] Transform flap;
        [SerializeField] Vector3 flapAxis = Vector3.back;
        [Tooltip("The bed's tilt at a full pull, degrees. Kept low: a box leaning further jams in the 0.21 m port.")]
        [SerializeField] float tipAngle = 15f;
        [Tooltip("The pull (0..1) past which the box is dumped.")]
        [SerializeField] float tipPoint = 0.8f;
        [Tooltip("With the lid shut the bed tilts only this far, degrees: a stop.")]
        [SerializeField] float stopAngle = 3f;
        [SerializeField] float slideSeconds = 0.4f;
        [SerializeField] float flapOpen = 70f;
        [SerializeField] float flapShutSeconds = 0.25f;

        ChainFeed _feed;
        ReloadClock _clock;
        AudioClip _seat, _rattle, _slam, _kick, _clack, _dull;
        InteractionLayerMask _lockedLayers;
        bool _tabShown = true;
        bool _releasing;   // our own releases of the mounted box (dump, ClearFeed)
        bool _ready;
        Quaternion _bedRest = Quaternion.identity, _flapRest = Quaternion.identity, _mountRest = Quaternion.identity;
        Vector3 _mountRestPos;
        AmmoBox _sliding;                 // the dumped box on its way out
        float _slide;                     // 0..1 along its way
        float _bedHold;                   // the bed's tilt held until the slide is done
        float _flapAt;                    // where along the way the flap stands, 0..1
        float _flapShut = -1f;            // seconds left of the flap's swing shut
        float _flapAngle;
        bool _heldThrough;                // the lever still past the tip point since the last dump: no dump until eased back
        Vector3 _fromPos, _toPos;         // the way out, in the feed's frame (the mech walks under it)
        Quaternion _fromRot, _toRot;

        /// <summary>The feed rules: mounted box, chain, lid, prime, rounds.</summary>
        public ChainFeed Feed { get { Init(); return _feed; } }
        /// <summary>Times each reload from the box leaving to the prime.</summary>
        public ReloadClock Clock { get { Init(); return _clock; } }
        /// <summary>The box in the mount, or null.</summary>
        public AmmoBox Mounted { get; private set; }

        public event Action BoxMounted;
        /// <summary>A dumped box left through the chute exit.</summary>
        public event Action BoxKicked;
        /// <summary>A reload finished: seconds from the box leaving to the prime.</summary>
        public event Action<float> Reloaded;

        public bool canProcess => isActiveAndEnabled;

        /// <summary>A dumped box is on its way down the bed and out.</summary>
        public bool Dumping => _sliding != null;

        float ShutTime => Mathf.Max(flapShutSeconds, 0.02f);   // never 0: the flap's swing shut must run to slap

        float Pull => tipLever != null ? 1f - tipLever.Normalized : 0f;

        /// <summary>One frame (Update calls it): the reload clock, the bed, the dump and the flap. A paused frame does nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!(dt > 0f))
            {
                return;
            }

            _clock.Tick(dt);
            float pull = Pull;
            if (pull < tipPoint) _heldThrough = false;
            if (_sliding != null)
            {
                Slide(dt);
            }
            else if (pull >= tipPoint && _feed.CanDump && !_heldThrough)
            {
                StartDump(pull);
            }
            else if (_flapShut > 0f)
            {
                _flapShut = Mathf.Max(0f, _flapShut - dt);
                _flapAngle = flapOpen * _flapShut / ShutTime;
                if (_flapShut == 0f)
                {
                    sfx.PlayOneShot(_slam, 0.5f);   // the flap slaps shut
                }
            }

            // The bed follows the lever: free with the lid open, held at the stop with it shut; held tipped while a
            // box is still sliding off it.
            float tilt = tipAngle * pull;
            if (!_feed.LidOpen) tilt = Mathf.Min(tilt, stopAngle);
            if (_sliding != null) tilt = Mathf.Max(tilt, _bedHold);
            PoseBed(tilt);

            // A mounted box tipped past the stop leans its top into the port and pushes the flap: it opens with the lean,
            // most for the first degrees (the box's top corner sits just under the flap's hinge). With nothing leaning on
            // it, an open flap springs shut.
            if (_sliding == null && _flapShut <= 0f)
            {
                if (Mounted != null)
                {
                    _flapAngle = flapOpen * Mathf.Sqrt(Mathf.Clamp01((tilt - stopAngle) / Mathf.Max(tipAngle - stopAngle, 1e-3f)));
                }
                else if (_flapAngle > 0f)
                {
                    _flapShut = ShutTime * Mathf.Clamp01(_flapAngle / flapOpen);
                }
            }
            if (flap != null) flap.localRotation = _flapRest * Quaternion.AngleAxis(_flapAngle, flapAxis);
        }

        // The bed at a tilt; the socket on it (a sibling, so the cockpit's paths keep it under Feed) turns with it about
        // the bed's hinge, and a seated box with the socket.
        void PoseBed(float tilt)
        {
            if (bed == null) return;
            bed.localRotation = _bedRest * Quaternion.AngleAxis(tilt, bedAxis);
            if (mount == null) return;
            Transform m = mount.transform;
            if (m.parent != bed.parent) return;
            Quaternion turn = bed.localRotation * Quaternion.Inverse(_bedRest);
            m.localPosition = bed.localPosition + turn * (_mountRestPos - bed.localPosition);
            m.localRotation = turn * _mountRest;
        }

        // Past the tip point: the feed lets the box go, and it starts down the bed.
        void StartDump(float pull)
        {
            AmmoBox box = Mounted;
            Mounted = null;
            _feed.Dump();
            _bedHold = tipAngle * pull;
            _heldThrough = true;
            _clock.Started();
            sfx.PlayOneShot(_dull);   // the bed's clunk at the tip
            if (haptics != null) haptics.Pulse(Hand.Right, 0.5f, 0.08f);   // the lever is on the right console
            if (box == null)
            {
                return;
            }

            box.SetFeeding(false);   // out of the feed: its own mouth round shows again
            box.Item.Grab.interactionLayers = InteractionLayerMask.GetMask("Default", "AmmoBox");
            _releasing = true;
            try
            {
                box.Item.Discard(Vector3.zero, fadeSeconds);   // out of the socket, unparented, on Debris, no hands
            }
            finally
            {
                _releasing = false;
            }

            var body = box.GetComponent<Rigidbody>();
            if (body != null) body.isKinematic = true;          // placed along the way until it leaves
            Quaternion inv = Quaternion.Inverse(transform.rotation);
            _fromPos = transform.InverseTransformPoint(box.transform.position);
            _fromRot = inv * box.transform.rotation;
            _toPos = chuteExit != null ? transform.InverseTransformPoint(chuteExit.position) : _fromPos + Vector3.down * 0.3f;
            _toRot = chuteExit != null ? inv * chuteExit.rotation : _fromRot;
            Vector3 way = _toPos - _fromPos;
            _flapAt = flap != null && way.sqrMagnitude > 1e-8f
                ? Mathf.Clamp01(Vector3.Dot(transform.InverseTransformPoint(flap.position) - _fromPos, way) / way.sqrMagnitude)
                : 0.5f;
            _sliding = box;
            _slide = 0f;
            _flapShut = -1f;
        }

        // Down the bed, gathering speed; the flap is pushed open ahead of the box; at the exit it is let go.
        void Slide(float dt)
        {
            _slide = Mathf.Min(1f, _slide + dt / Mathf.Max(slideSeconds, 1e-4f));
            float e = _slide * _slide;
            Vector3 pos = transform.TransformPoint(Vector3.Lerp(_fromPos, _toPos, e));
            // Still at the bed's lean through the port (a box passes it only square to the bed), then pitched to the chute.
            float pitch = Mathf.Clamp01((e - _flapAt) / Mathf.Max(1f - _flapAt, 1e-3f));
            Quaternion rot = transform.rotation * Quaternion.Slerp(_fromRot, _toRot, pitch);
            _sliding.transform.SetPositionAndRotation(pos, rot);
            var body = _sliding.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = pos;
                body.rotation = rot;
            }

            const float Push = 0.35f;   // of the way: the box's lead edge reaches the flap this far ahead of its centre
            _flapAngle = Mathf.Max(_flapAngle, flapOpen * Mathf.Clamp01((e - (_flapAt - Push)) / Push));
            if (_slide >= 1f)
            {
                LetGoAtTheExit(body);
            }
        }

        void LetGoAtTheExit(Rigidbody body)
        {
            Vector3 mechVelocity = mover != null && mover.Motion != null ? mover.transform.forward * mover.Motion.Speed : Vector3.zero;
            Vector3 direction = chuteExit != null ? chuteExit.forward : -transform.up;
            if (body != null)
            {
                body.isKinematic = false;
                body.linearVelocity = direction * kickSpeed + mechVelocity;
                body.angularVelocity = Vector3.zero;
            }

            _sliding = null;
            _flapShut = ShutTime;
            sfx.PlayOneShot(_kick);
            BoxKicked?.Invoke();
        }

        // A reset during a dump: the box is already out of the feed; it stops where it is, and bed and flap go home.
        void CancelDump()
        {
            if (_sliding != null)
            {
                var body = _sliding.GetComponent<Rigidbody>();
                if (body != null) body.isKinematic = false;
                _sliding = null;
            }

            _flapShut = -1f;
            _flapAngle = 0f;
            PoseBed(0f);
            if (flap != null) flap.localRotation = _flapRest;
        }

        void Awake() => Init();

        /// <summary>Builds the feed and hooks the controls once (Awake in play, or a test).</summary>
        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            _feed = new ChainFeed();
            _clock = new ReloadClock();
            _lockedLayers = InteractionLayerMask.GetMask("AmmoBox");
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.spatialBlend = 1f;
                sfx.minDistance = 0.5f;
            }

            sfx.playOnAwake = false;
            _seat = MechSounds.BoxSeat();
            _rattle = MechSounds.ChainRattle();
            _slam = MechSounds.LidSlam();
            _kick = MechSounds.BoxKick();
            _clack = MechSounds.PrimeClack();
            _dull = MechSounds.PurgeClunk();
            if (bed != null) _bedRest = bed.localRotation;
            if (mount != null)
            {
                _mountRestPos = mount.transform.localPosition;
                _mountRest = mount.transform.localRotation;
            }
            if (flap != null) _flapRest = flap.localRotation;

            if (mount != null)
            {
                mount.selectEntered.AddListener(OnSocketSelected);
                mount.selectExited.AddListener(OnSocketExited);
                mount.selectFilters.Add(this);
            }
            if (lid != null) lid.onChanged.AddListener(OnLidChanged);
            if (chainTab != null)
            {
                chainTab.onPulled.AddListener(OnChainPulled);
                chainTab.selectFilters.Add(this);
            }

            if (primeLever != null) primeLever.onPulled.AddListener(OnPrimed);
        }

        void OnDestroy()
        {
            if (!_ready) return;
            if (mount != null)
            {
                mount.selectEntered.RemoveListener(OnSocketSelected);
                mount.selectExited.RemoveListener(OnSocketExited);
                mount.selectFilters.Remove(this);
            }
            if (lid != null) lid.onChanged.RemoveListener(OnLidChanged);
            if (chainTab != null)
            {
                chainTab.onPulled.RemoveListener(OnChainPulled);
                chainTab.selectFilters.Remove(this);
            }

            if (primeLever != null) primeLever.onPulled.RemoveListener(OnPrimed);
        }

        /// <summary>The mount takes a box only when it is empty and the box has rounds (the box already in it stays).</summary>
        public bool CanMount(AmmoBox box)
        {
            Init();
            return box != null && (box == Mounted || (!_feed.BoxMounted && box.Rounds > 0));
        }

        /// <summary>
        /// The mounted box left the mount without a kick-out or ClearFeed (the socket switched off, a
        /// cancelled hold): the feed has no box and the box is unlocked for the hands again.
        /// </summary>
        public void OnBoxLost(AmmoBox box)
        {
            Init();
            if (box == null || box != Mounted)
            {
                return;
            }

            Mounted = null;
            box.Item.Grab.interactionLayers = InteractionLayerMask.GetMask("Default", "AmmoBox");
            _feed.Clear();
            box.SetFeeding(false);
            if (lid != null) lid.Set(true, false);
        }

        void OnSocketExited(SelectExitEventArgs args)
        {
            if (_releasing)
            {
                return;
            }

            OnBoxLost(args.interactableObject.transform.GetComponent<AmmoBox>());
        }

        void OnSocketSelected(SelectEnterEventArgs args)
        {
            OnBoxSeated(args.interactableObject.transform.GetComponent<AmmoBox>());
        }

        /// <summary>
        /// Select filter on the box mount (only a box it can take, so a refused box is never grabbed
        /// and dropped every frame) and on the chain tab (only when laying the chain is the next step).
        /// </summary>
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (_feed == null)
            {
                return false;
            }

            if (mount != null && ReferenceEquals(interactor, mount))
            {
                return CanMount(interactable.transform.GetComponent<AmmoBox>());
            }

            return _feed.Status == FeedStatus.LayChain;
        }

        void Start()
        {
            // Session start: dead, the mount is empty and the first chain is loaded by hand. With
            // startPowered the gun starts ready, as in Plan 2.
            if (power != null && power.StartPowered && rack != null && Mounted == null)
            {
                LoadReady(rack);
            }
        }

        void Update()
        {
            Init();
            Tick(Time.deltaTime);

            bool showTab = _feed.Status == FeedStatus.LayChain;
            if (chainTab != null && showTab != _tabShown)
            {
                _tabShown = showTab;
                chainTab.gameObject.SetActive(showTab);
                if (showTab)
                {
                    chainTab.ResetPull();
                }
            }

            if (chain != null)
            {
                float pull = chainTab != null && _tabShown && chainTab.gameObject.activeInHierarchy ? chainTab.Pull01 : 0f;
                chain.Show(_feed.Rounds, _feed.ChainLaid, pull);
            }
        }

        /// <summary>A box landed in the mount: it is mounted and locked in, unless the feed refuses it.</summary>
        public void OnBoxSeated(AmmoBox box)
        {
            Init();
            if (box == null || box == Mounted)
            {
                return;
            }

            if (!_feed.MountBox(box.Rounds))
            {
                if (mount != null && mount.interactionManager != null && box.Item.Grab.isSelected)
                {
                    mount.interactionManager.SelectCancel((IXRSelectInteractor)mount, (IXRSelectInteractable)box.Item.Grab);
                }

                return;
            }

            Mounted = box;
            box.Item.Grab.interactionLayers = _lockedLayers;   // hands (Default) can no longer take it
            box.SetFeeding(true);
            sfx.PlayOneShot(_seat);
            if (haptics != null) haptics.Pulse(box.Item.LastHand, 0.6f, 0.08f);
            BoxMounted?.Invoke();
        }

        /// <summary>The breech lid poked: <paramref name="shut"/> true when it closes.</summary>
        public void OnLidChanged(bool shut)
        {
            Init();
            if (shut)
            {
                if (_feed.CloseLid())
                {
                    if (_feed.ChainLaid)
                    {
                        sfx.PlayOneShot(_slam);
                        if (haptics != null) haptics.Pulse(lid != null ? lid.LastPokedBy : Hand.Right, 0.8f, 0.1f);
                    }
                    else
                    {
                        sfx.PlayOneShot(_dull, 0.6f);   // shut on nothing: a dull clunk, not the slam
                    }
                }

                return;
            }

            _feed.OpenLid();   // the box stays; the tip lever dumps it (weapon arm Task 5)
        }

        /// <summary>The chain tab pulled the whole way: the chain is laid in the cradle.</summary>
        public void OnChainPulled()
        {
            Init();
            if (_feed.LayChain())
            {
                sfx.PlayOneShot(_rattle);
                if (haptics != null) haptics.Pulse(chainTab != null ? chainTab.PulledBy : Hand.Right, 0.3f, 0.05f);
            }
        }

        /// <summary>The prime lever pulled: the gun is ready if the ritual was done; a timed reload ends.</summary>
        public void OnPrimed()
        {
            Init();
            if (!_feed.Prime())
            {
                sfx.PlayOneShot(_rattle, 0.35f);
                return;
            }

            sfx.PlayOneShot(_clack);
            if (haptics != null) haptics.Pulse(primeLever != null ? primeLever.PulledBy : Hand.Right, 0.9f, 0.12f);
            if (chain != null) chain.Advance();
            float seconds = _clock.Finished();
            if (seconds >= 0f)
            {
                Reloaded?.Invoke(seconds);
            }
        }

        /// <summary>A shot left (the cannon took the round from the feed): the box and the chain follow.</summary>
        public void OnFired()
        {
            Init();
            if (Mounted != null)
            {
                Mounted.Rounds = _feed.Rounds;
            }

            if (chain != null) chain.Advance();
        }

        /// <summary>A full box from the rack, mounted, chain laid, lid shut and primed; no reload timed. Plan 4 hook.</summary>
        public void LoadReady(AmmoRack rack)
        {
            Init();
            ClearFeed();
            AmmoBox box = rack != null ? rack.TakeFull() : null;
            if (box == null)
            {
                return;
            }

            Mounted = box;
            box.Item.Grab.interactionLayers = _lockedLayers;
            _feed.LoadReady(box.Rounds);
            if (mount != null && mount.isActiveAndEnabled && mount.interactionManager != null)
            {
                mount.interactionManager.SelectEnter((IXRSelectInteractor)mount, (IXRSelectInteractable)box.Item.Grab);
            }

            if (lid != null) lid.Set(true, false);
        }

        /// <summary>
        /// No box, lid shut, no reload being timed. The mounted box goes back to its rack slot; an
        /// empty one goes to reserve (a pad replaces it); one the rack already put in reserve stays
        /// there. Plan 4 hook.
        /// </summary>
        public void ClearFeed()
        {
            Init();
            CancelDump();
            _clock.Cancel();
            if (Mounted != null)
            {
                AmmoBox box = Mounted;
                Mounted = null;
                box.Item.Grab.interactionLayers = InteractionLayerMask.GetMask("Default", "AmmoBox");
                _releasing = true;
                try
                {
                    if (!box.Item.IsDiscarded)
                    {
                        if (box.Rounds <= 0) box.Item.Stash();
                        else box.Item.GoHome();
                    }
                }
                finally
                {
                    _releasing = false;
                }
            }

            _feed.Clear();
            if (lid != null) lid.Set(true, false);
        }
    }
}
