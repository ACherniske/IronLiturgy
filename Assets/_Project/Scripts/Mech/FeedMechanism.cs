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
    /// <see cref="ChainFeed"/> from those controls, kicks an empty box out through the chute when the
    /// lid opens, times each reload (<see cref="ReloadClock"/>, kick-out to prime) and keeps the
    /// visible chain and the mounted box's rounds in step with the feed. The handlers the XRI events
    /// call are public so EditMode tests can drive the ritual without sockets or Play.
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
        [Tooltip("An empty box leaves from here, along its forward.")]
        [SerializeField] Transform chuteExit;
        [SerializeField] float kickSpeed = 2f;
        [SerializeField] float fadeSeconds = 10f;
        [Tooltip("Its speed is added to a kicked-out box.")]
        [SerializeField] MechMover mover;
        [SerializeField] MechHaptics haptics;
        [Tooltip("3D source at the cradle. Created at runtime if empty.")]
        [SerializeField] AudioSource sfx;

        ChainFeed _feed;
        ReloadClock _clock;
        AudioClip _seat, _rattle, _slam, _kick, _clack;
        InteractionLayerMask _lockedLayers;
        bool _tabShown = true;
        bool _ready;

        /// <summary>The feed rules: mounted box, chain, lid, prime, rounds.</summary>
        public ChainFeed Feed { get { Init(); return _feed; } }
        /// <summary>Times each reload from the kick-out to the prime.</summary>
        public ReloadClock Clock { get { Init(); return _clock; } }
        /// <summary>The box in the mount, or null.</summary>
        public AmmoBox Mounted { get; private set; }

        public event Action BoxMounted;
        public event Action BoxKicked;
        /// <summary>A reload finished: seconds from the kick-out to the prime.</summary>
        public event Action<float> Reloaded;

        public bool canProcess => isActiveAndEnabled;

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

            if (mount != null) mount.selectEntered.AddListener(OnSocketSelected);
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
            if (mount != null) mount.selectEntered.RemoveListener(OnSocketSelected);
            if (lid != null) lid.onChanged.RemoveListener(OnLidChanged);
            if (chainTab != null)
            {
                chainTab.onPulled.RemoveListener(OnChainPulled);
                chainTab.selectFilters.Remove(this);
            }

            if (primeLever != null) primeLever.onPulled.RemoveListener(OnPrimed);
        }

        void OnSocketSelected(SelectEnterEventArgs args)
        {
            OnBoxSeated(args.interactableObject.transform.GetComponent<AmmoBox>());
        }

        /// <summary>The chain tab can be taken only when laying the chain is the next step and the lid is open.</summary>
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            return _feed != null && _feed.Status == FeedStatus.LayChain && _feed.LidOpen;
        }

        void Update()
        {
            Init();
            _clock.Tick(Time.deltaTime);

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
                    sfx.PlayOneShot(_slam);
                    if (haptics != null) haptics.Pulse(lid != null ? lid.LastPokedBy : Hand.Right, 0.8f, 0.1f);
                }

                return;
            }

            if (_feed.OpenLid())
            {
                KickOut();
            }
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

        /// <summary>The mounted box goes back to its rack slot; no box, lid shut. Plan 4 hook.</summary>
        public void ClearFeed()
        {
            Init();
            if (Mounted != null)
            {
                AmmoBox box = Mounted;
                Mounted = null;
                box.Item.Grab.interactionLayers = InteractionLayerMask.GetMask("Default", "AmmoBox");
                box.Item.GoHome();
            }

            _feed.Clear();
            if (lid != null) lid.Set(true, false);
        }

        void KickOut()
        {
            AmmoBox box = Mounted;
            Mounted = null;
            if (box != null)
            {
                box.Item.Grab.interactionLayers = InteractionLayerMask.GetMask("Default", "AmmoBox");
                Vector3 mechVelocity = mover != null && mover.Motion != null ? mover.transform.forward * mover.Motion.Speed : Vector3.zero;
                Vector3 direction = chuteExit != null ? chuteExit.forward : -transform.up;
                box.Item.Discard(direction * kickSpeed + mechVelocity, fadeSeconds);
                if (chuteExit != null)
                {
                    box.transform.SetPositionAndRotation(chuteExit.position, chuteExit.rotation);
                    var body = box.GetComponent<Rigidbody>();
                    if (body != null)
                    {
                        body.position = chuteExit.position;
                        body.rotation = chuteExit.rotation;
                    }
                }
            }

            sfx.PlayOneShot(_kick);
            if (haptics != null) haptics.Pulse(Hand.Right, 0.5f, 0.1f);
            _clock.Started();
            BoxKicked?.Invoke();
        }
    }
}
