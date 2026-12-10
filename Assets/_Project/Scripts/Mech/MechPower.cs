using System;
using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The mech's main power: the start-up sequence (cell, then switches 1-2-3) and its events.
    /// <see cref="PoweredOn"/> is raised once, on the frame the third switch is accepted (or on the
    /// first frame with <c>startPowered</c>); <see cref="PoweredOff"/> once per <see cref="ColdStart"/>.
    /// Plan 4's Cold Start menu button calls <see cref="ColdStart"/>.
    /// </summary>
    public class MechPower : MonoBehaviour
    {
        [Tooltip("Skip the start-up: cell seated, switches on, powered from the first frame (restarts, testing).")]
        [SerializeField] bool startPowered;
        [Tooltip("The reactor idle hum, in-head, while powered.")]
        [SerializeField] float humVolume = 0.08f;
        [Tooltip("The new cockpit's start-up: when set, power is its Powered and its PoweredOn/Off are relayed; Cold Start and startPowered go to it.")]
        [SerializeField] CockpitStartup startup;

        StartupSequence _sequence;
        bool _announced;
        AudioSource _hum;
        bool _ready;

        public StartupSequence Sequence { get { Init(); return _sequence; } }
        public bool Powered
        {
            get
            {
                Init();
                return startup != null ? startup.Powered : _sequence.Powered;
            }
        }
        public bool StartPowered => startPowered;

        /// <summary>The new cockpit's start-up, when this power runs on it.</summary>
        public CockpitStartup Startup => startup;

        public event Action PoweredOn;
        public event Action PoweredOff;

        void Awake() => Init();

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            _sequence = new StartupSequence(startPowered);
            _hum = gameObject.AddComponent<AudioSource>();
            _hum.playOnAwake = false;
            _hum.loop = true;
            _hum.spatialBlend = 0f;   // the pilot sits inside the reactor: in-head
            _hum.volume = humVolume;
            _hum.clip = MechSounds.ReactorIdle();
            if (startup != null)
            {
                if (startPowered) startup.StartPowered = true;   // before its Start, which powers it up
                startup.PoweredOn += OnStartupOn;
                startup.PoweredOff += OnStartupOff;
            }
        }

        void OnDestroy()
        {
            if (startup == null) return;
            startup.PoweredOn -= OnStartupOn;
            startup.PoweredOff -= OnStartupOff;
        }

        void OnStartupOn()
        {
            if (Application.isPlaying && _hum != null) _hum.Play();
            PoweredOn?.Invoke();
        }

        void OnStartupOff()
        {
            if (_hum != null) _hum.Stop();
            PoweredOff?.Invoke();
        }

        void Update() => Refresh();

        /// <summary>Raises <see cref="PoweredOn"/> if power has just come on (the switch bank calls it at once).</summary>
        public void Refresh()
        {
            Init();
            if (startup != null) return;   // the start-up's events are relayed as they come
            if (_sequence.Powered && !_announced)
            {
                _announced = true;
                if (Application.isPlaying && _hum != null) _hum.Play();
                PoweredOn?.Invoke();
            }
        }

        /// <summary>No cell, every switch off; raises <see cref="PoweredOff"/>.</summary>
        public void ColdStart()
        {
            Init();
            if (startup != null)
            {
                startup.ColdStart();   // raises PoweredOff (relayed) if it was powered
                return;
            }

            _sequence.ColdStart();
            _announced = false;
            if (_hum != null) _hum.Stop();
            PoweredOff?.Invoke();
        }
    }
}
