using System;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The mech's main power. In the mech it runs on the cockpit's five-step start-up (<see cref="CockpitStartup"/>):
    /// <see cref="Powered"/> is the start-up's, its PoweredOn and PoweredOff are relayed, <see cref="ColdStart"/> and
    /// <see cref="PowerUp"/> go to it, and <c>startPowered</c> is handed to it before its Start. With no start-up (a bare
    /// mech built by a test) it is a plain switch: <see cref="PowerUp"/> turns it on, <see cref="ColdStart"/> off, each
    /// raising its event once on a change. While powered the reactor hums, in-head.
    /// </summary>
    public class MechPower : MonoBehaviour
    {
        [Tooltip("Skip the start-up: powered from the first frame (restarts, testing).")]
        [SerializeField] bool startPowered;
        [Tooltip("The reactor idle hum, in-head, while powered.")]
        [SerializeField] float humVolume = 0.08f;
        [Tooltip("The new cockpit's start-up: power is its Powered and its PoweredOn/Off are relayed; Cold Start and startPowered go to it.")]
        [SerializeField] CockpitStartup startup;

        bool _on;   // with no start-up
        AudioSource _hum;
        bool _ready;

        public bool Powered
        {
            get
            {
                Init();
                return startup != null ? startup.Powered : _on;
            }
        }

        public bool StartPowered => startPowered;

        /// <summary>The new cockpit's start-up, when this power runs on it.</summary>
        public CockpitStartup Startup => startup;

        public event Action PoweredOn;
        public event Action PoweredOff;

        void Awake() => Init();

        // With no start-up, startPowered is on from Init and announced on the first frame (the hum, PoweredOn).
        void Start()
        {
            if (startup == null && _on) OnPoweredOn();
        }

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            _hum = gameObject.AddComponent<AudioSource>();
            _hum.playOnAwake = false;
            _hum.loop = true;
            _hum.spatialBlend = 0f;   // the pilot sits inside the reactor: in-head
            _hum.volume = humVolume;
            _hum.clip = MechSounds.ReactorIdle();
            if (startup == null) _on = startPowered;
            if (startup != null)
            {
                if (startPowered) startup.StartPowered = true;   // before its Start, which powers it up
                startup.PoweredOn += OnPoweredOn;
                startup.PoweredOff += OnPoweredOff;
            }
        }

        void OnDestroy()
        {
            if (startup == null) return;
            startup.PoweredOn -= OnPoweredOn;
            startup.PoweredOff -= OnPoweredOff;
        }

        /// <summary>Straight to powered: the start-up's power-up (every control to its powered place), or on.</summary>
        public void PowerUp()
        {
            Init();
            if (startup != null)
            {
                startup.PowerUp();   // raises PoweredOn (relayed) if it wasn't powered
                return;
            }

            if (_on) return;
            _on = true;
            OnPoweredOn();
        }

        /// <summary>Everything cold: the start-up's cold start, or off. Raises <see cref="PoweredOff"/> if it was powered.</summary>
        public void ColdStart()
        {
            Init();
            if (startup != null)
            {
                startup.ColdStart();   // raises PoweredOff (relayed) if it was powered
                return;
            }

            if (!_on) return;
            _on = false;
            OnPoweredOff();
        }

        void OnPoweredOn()
        {
            if (Application.isPlaying && _hum != null) _hum.Play();
            PoweredOn?.Invoke();
        }

        void OnPoweredOff()
        {
            if (_hum != null) _hum.Stop();
            PoweredOff?.Invoke();
        }
    }
}
