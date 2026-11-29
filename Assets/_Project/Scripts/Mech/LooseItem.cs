using System;
using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A box or the cell that can be put down loose in the cockpit. At home, in a socket or in a
    /// hand it is kinematic; released anywhere else it becomes a real Rigidbody on the
    /// CockpitLoose layer, still a child of the cockpit so cockpit motion carries it, and the
    /// tidy-up rule sends it home after 8 s (at once if it leaves the cockpit).
    /// <see cref="Discard"/> throws it out of the cockpit for good: it falls through the mech on
    /// the Debris layer, rests on the ground and fades.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class LooseItem : MonoBehaviour
    {
        const int LooseLayer = 10;   // CockpitLoose
        const int DebrisLayer = 9;   // Debris
        const float ClatterSpeed = 0.5f;
        const float ClatterGap = 0.1f;

        [Tooltip("Where the item lives: a rack slot or bracket under Torso/Cockpit.")]
        [SerializeField] Transform home;
        [SerializeField] CockpitVolume cockpit;
        [SerializeField] Rigidbody body;
        [Tooltip("Seconds a loose item lies in the cockpit before it goes home.")]
        [SerializeField] float returnSeconds = 8f;

        XRGrabInteractable _grab;
        TidyRule _tidy;
        Transform[] _parts;
        AudioSource _sound;
        AudioClip _clatter;
        float _quietUntil;
        bool _loose;
        bool _selfCancel;
        bool _discarded;
        float _fadeLeft;
        bool _ready;

        /// <summary>Lying free in the cockpit: not at home, not held or socketed, not discarded.</summary>
        public bool IsLoose => _loose;
        /// <summary>Thrown out of the cockpit (falling, fading or gone).</summary>
        public bool IsDiscarded => _discarded;
        /// <summary>Discarded and faded out: free to be delivered again.</summary>
        public bool IsGone => _discarded && _fadeLeft <= 0f;
        public Transform Home => home;
        /// <summary>The hand that last held the item (a socket does not count): the box mount pulses it.</summary>
        public Hand LastHand { get; private set; } = Hand.Right;
        public XRGrabInteractable Grab { get { Init(); return _grab; } }
        /// <summary>A hand can take it (its Default interaction layer is on; the box mount takes it off).</summary>
        public bool HandsCanGrab => (Grab.interactionLayers.value & InteractionLayerMask.GetMask("Default")) != 0;

        public event Action ReturnedHome;
        public event Action Discarded;

        void Awake() => Init();

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            _grab = GetComponent<XRGrabInteractable>();
            if (body == null)
            {
                body = GetComponent<Rigidbody>();
            }

            _tidy = new TidyRule(returnSeconds);
            _parts = GetComponentsInChildren<Transform>(true);
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.playOnAwake = false;
            _sound.spatialBlend = 1f;
            _sound.minDistance = 1f;
            _clatter = MechSounds.BoxClatter();
            _grab.selectEntered.AddListener(OnSelectEntered);
            _grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDestroy()
        {
            if (_grab != null)
            {
                _grab.selectEntered.RemoveListener(OnSelectEntered);
                _grab.selectExited.RemoveListener(OnSelectExited);
            }
        }

        /// <summary>Sets where the item lives (the rack moves boxes between slots).</summary>
        public void SetHome(Transform newHome, CockpitVolume volume = null)
        {
            home = newHome;
            if (volume != null)
            {
                cockpit = volume;
            }
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (!(args.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor))
            {
                LastHand = args.interactorObject.handedness == UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left ? Hand.Left : Hand.Right;
            }

            _loose = false;
            _tidy.Tick(false, true, 0f);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            // Our own cancels (GoHome, Discard, Stash) set the item's state themselves. Any other exit,
            // a cancel included (XRI cancels a hold when a controller loses tracking), is a drop:
            // otherwise the box would hang where XRI's Drop left it, never tidied (phase review).
            // The item or the cockpit switching off (leaving Play, hidden) cancels the hold too: not a
            // drop, and re-parenting into or out of a deactivating object is an error in Unity.
            if (_discarded || _selfCancel || _grab.isSelected || !gameObject.activeInHierarchy)
            {
                return;
            }

            // Dropped: lie loose in the cockpit, carried by it.
            Transform parent = cockpit != null ? cockpit.transform : (home != null ? home.parent : null);
            if (parent != null && !parent.gameObject.activeInHierarchy)
            {
                return;
            }

            transform.SetParent(parent, true);
            SetLayer(LooseLayer);
            body.isKinematic = false;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            _loose = true;
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>One frame of the tidy-up and fade timers.</summary>
        public void Tick(float dt)
        {
            Init();
            if (_discarded)
            {
                if (_fadeLeft > 0f)
                {
                    _fadeLeft -= dt;
                    if (_fadeLeft <= 0f)
                    {
                        _fadeLeft = 0f;
                        gameObject.SetActive(false);
                        Discarded?.Invoke();
                    }
                }

                return;
            }

            bool inside = cockpit == null || cockpit.Contains(transform.position);
            if (_tidy.Tick(_loose, inside, dt))
            {
                GoHome();
            }
        }

        /// <summary>Back to its home at once: kinematic, snapped into place, grabbable.</summary>
        public void GoHome()
        {
            Init();
            if (_grab.isSelected && _grab.interactionManager != null)
            {
                CancelOwnSelection();
            }

            bool wasActive = gameObject.activeSelf;
            _loose = false;
            _discarded = false;
            _fadeLeft = 0f;
            _tidy.Tick(false, true, 0f);
            SetLayer(LooseLayer);
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.isKinematic = true;
            if (home != null)
            {
                transform.SetParent(home, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }

            _grab.enabled = true;
            if (!wasActive)
            {
                gameObject.SetActive(true);
            }

            ReturnedHome?.Invoke();
        }

        /// <summary>
        /// Throws the item out of the cockpit for good: unparented, on Debris (passes the mech,
        /// lands on the ground), dynamic with <paramref name="worldVelocity"/>, not grabbable; after
        /// <paramref name="fadeSeconds"/> it is hidden and raises <see cref="Discarded"/>.
        /// </summary>
        public void Discard(Vector3 worldVelocity, float fadeSeconds = 10f)
        {
            Init();
            if (_grab.isSelected && _grab.interactionManager != null)
            {
                CancelOwnSelection();
            }

            _loose = false;
            _discarded = true;
            _fadeLeft = Mathf.Max(fadeSeconds, 0.0001f);
            _grab.enabled = false;
            transform.SetParent(null, true);
            SetLayer(DebrisLayer);
            body.isKinematic = false;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearVelocity = worldVelocity;
            body.angularVelocity = Vector3.zero;
        }

        /// <summary>
        /// A footfall jolts the floor: a loose item lying in the cockpit gets
        /// <paramref name="upVelocity"/> (m/s) added upward. At home, held, socketed or discarded it
        /// is left alone.
        /// </summary>
        public void Hop(float upVelocity)
        {
            Init();
            if (!_loose || body == null || body.isKinematic)
            {
                return;
            }

            body.linearVelocity += Vector3.up * upVelocity;
        }

        /// <summary>Puts a discarded item straight into reserve: hidden, with no fade and no event.</summary>
        public void Stash()
        {
            Init();
            if (_grab.isSelected && _grab.interactionManager != null)
            {
                CancelOwnSelection();
            }

            _loose = false;
            _discarded = true;
            _fadeLeft = 0f;
            body.isKinematic = true;
            _grab.enabled = false;
            if (home != null)
            {
                transform.SetParent(home, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }

            gameObject.SetActive(false);
        }

        // Cancels the item's hold from inside GoHome / Discard / Stash, so OnSelectExited leaves it alone.
        void CancelOwnSelection()
        {
            _selfCancel = true;
            try
            {
                _grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_grab);
            }
            finally
            {
                _selfCancel = false;
            }
        }

        void SetLayer(int layer)
        {
            for (int i = 0; i < _parts.Length; i++)
            {
                _parts[i].gameObject.layer = layer;
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            if (body.isKinematic || _sound == null)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            if (speed < ClatterSpeed || Time.time < _quietUntil)
            {
                return;
            }

            _quietUntil = Time.time + ClatterGap;
            _sound.PlayOneShot(_clatter, Mathf.Clamp01(speed / 4f));
        }
    }
}
