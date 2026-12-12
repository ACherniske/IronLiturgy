using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Armour slabs over the canopy opening, outside. Shut while the mech is dead; on power-on they
    /// grind up out of view over <c>seconds</c> with a pulse in both hands; on power-off they slide
    /// back down. With <c>startPowered</c> they start open.
    /// </summary>
    public class Shutter : MonoBehaviour
    {
        [SerializeField] MechPower power;
        [Tooltip("The slabs: slid up along this object's up by travel.")]
        [SerializeField] Transform slabs;
        [SerializeField] float travel = 1.0f;
        [SerializeField] float seconds = 1.5f;
        [SerializeField] MechHaptics haptics;
        [Tooltip("3D source on the shutter. Created at runtime if empty.")]
        [SerializeField] AudioSource sfx;

        Vector3 _closed;
        float _open01;
        float _target;
        AudioClip _grind;
        bool _ready;
        bool _commanded;   // told where to be before Start (the cockpit's start-up): Start leaves it there

        /// <summary>0 shut, 1 fully open.</summary>
        public float Open01 => _open01;

        void Awake() => Init();

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            if (slabs != null) _closed = slabs.localPosition;
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.spatialBlend = 1f;
                sfx.minDistance = 1.5f;
            }

            sfx.playOnAwake = false;
            _grind = MechSounds.ShutterGrind();
        }

        void OnEnable()
        {
            if (power == null) return;
            power.PoweredOn += Open;
            power.PoweredOff += CloseSlowly;
        }

        void OnDisable()
        {
            if (power == null) return;
            power.PoweredOn -= Open;
            power.PoweredOff -= CloseSlowly;
        }

        void Start()
        {
            Init();
            if (_commanded) return;
            float at = power == null || power.Powered ? 1f : 0f;
            _target = at;
            Place(at);
        }

        /// <summary>Grinds up out of view.</summary>
        public void Open() => Open(false);

        /// <summary>Grinds up out of view, or is up at once (a power-up straight to powered: no grind).</summary>
        public void Open(bool instant)
        {
            Init();
            _commanded = true;
            if (instant)
            {
                _target = 1f;
                Place(1f);
                return;
            }

            if (_target >= 1f) return;
            _target = 1f;
            sfx.PlayOneShot(_grind);
            if (haptics != null)
            {
                haptics.Pulse(Hand.Left, 0.3f, 0.4f);
                haptics.Pulse(Hand.Right, 0.3f, 0.4f);
            }
        }

        /// <summary>Shuts: at once, or sliding down.</summary>
        public void Close(bool instant)
        {
            Init();
            _commanded = true;
            _target = 0f;
            if (instant)
            {
                Place(0f);
            }
            else if (_open01 > 0f)
            {
                sfx.PlayOneShot(_grind, 0.8f);
            }
        }

        void CloseSlowly() => Close(false);

        /// <summary>The drive dies (its breaker pulled): the plates stop where they are.</summary>
        public void Stop()
        {
            Init();
            _commanded = true;
            _target = _open01;
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Moves the slabs toward open or shut (Update calls it; EditMode tests call it with their own dt).</summary>
        public void Tick(float dt)
        {
            if (Mathf.Approximately(_open01, _target) || !(seconds > 0f) || !(dt > 0f)) return;
            Place(Mathf.MoveTowards(_open01, _target, dt / seconds));
        }

        void Place(float open01)
        {
            _open01 = open01;
            if (slabs == null) return;
            float eased = open01 * open01 * (3f - 2f * open01);
            slabs.localPosition = _closed + Vector3.up * (travel * eased);
            bool show = open01 < 0.999f;
            if (slabs.gameObject.activeSelf != show) slabs.gameObject.SetActive(show);
        }
    }
}
