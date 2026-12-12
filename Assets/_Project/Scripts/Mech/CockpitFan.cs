using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The cockpit fan (deferred clean-up, owner 2026-12-09: "a mounted round fan, like a bus driver's"): FAN
    /// (OFF / LO / HI) runs it on the cockpit's electrics (<see cref="CockpitStartup.BusLive"/>: the key ON, BATT on).
    /// It spins up in <see cref="SpinUpSeconds"/> and coasts down in <see cref="CoastSeconds"/>, never jumping. Its
    /// speeds stay under what a 72 Hz frame shows of four blades (under 45 deg a frame), so they never seem to stand
    /// still or turn backwards. A quiet whirr from the fan follows its speed. No allocations per Tick.
    /// </summary>
    public class CockpitFan : MonoBehaviour
    {
        /// <summary>Revolutions a second at LO and HI.</summary>
        public const float LoRevs = 2.5f, HiRevs = 4.5f;
        public const float SpinUpSeconds = 1.5f, CoastSeconds = 4f;

        [SerializeField] ThreeWaySwitch fanSwitch;
        [SerializeField] CockpitStartup startup;
        [Tooltip("The electrical hub (cockpit finish Task 8): this system's power is its circuit there; none, as before.")]
        [SerializeField] CockpitElectrics electrics;
        [SerializeField] Transform blades;
        [Tooltip("The blades' spin axis in their own space (the hub's axis, toward the front guard).")]
        [SerializeField] Vector3 axis = Vector3.forward;
        [Tooltip("FAN's OFF position (its layout's start); centre is LO, the other end HI.")]
        [SerializeField] ThreeWay offAt = ThreeWay.Down;
        [Tooltip("The whirr. Made at runtime if empty.")]
        [SerializeField] AudioSource whirr;

        float _revs;
        float _angle;
        Quaternion _rest;
        bool _ready;

        /// <summary>Revolutions a second now.</summary>
        public float Revs => _revs;

        /// <summary>Sets the parts from code (builders); the blades at their rest.</summary>
        public void Bind(ThreeWaySwitch fan, CockpitStartup power, Transform bladeTransform, Vector3 spinAxis, ThreeWay off)
        {
            fanSwitch = fan;
            startup = power;
            blades = bladeTransform;
            axis = spinAxis.normalized;
            offAt = off;
            _ready = false;
        }

        void Init()
        {
            if (_ready || blades == null) return;
            _rest = blades.localRotation;
            _ready = true;
        }

        void Start()
        {
            if (whirr != null) return;
            whirr = gameObject.AddComponent<AudioSource>();
            whirr.clip = MechSounds.FanWhirr();
            whirr.loop = true;
            whirr.playOnAwake = false;
            whirr.spatialBlend = 1f;
            whirr.minDistance = 0.3f;
            whirr.maxDistance = 4f;
            whirr.volume = 0f;
        }

        void Update() => Tick(Time.deltaTime);

        float Want()
        {
            bool fed = electrics != null ? electrics.Has(Circuit.Fan) : startup != null && startup.BusLive;
            if (!fed || fanSwitch == null) return 0f;
            ThreeWay at = fanSwitch.State;
            return at == offAt ? 0f : at == ThreeWay.Centre ? LoRevs : HiRevs;
        }

        /// <summary>One frame: the speed toward FAN's, the blades turned by it. A paused frame (dt 0) changes nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!(dt > 0f)) return;
            float want = Want();
            _revs = want > _revs ? Mathf.Min(want, _revs + HiRevs / SpinUpSeconds * dt)
                                 : Mathf.Max(want, _revs - HiRevs / CoastSeconds * dt);
            if (_ready && _revs > 0f)
            {
                _angle = Mathf.Repeat(_angle + _revs * 360f * dt, 360f);
                blades.localRotation = _rest * Quaternion.AngleAxis(_angle, axis);
            }

            if (whirr == null) return;
            float k = _revs / HiRevs;
            whirr.volume = 0.12f * k;
            whirr.pitch = 0.6f + 0.4f * k;
            if (k > 0.01f && !whirr.isPlaying && whirr.isActiveAndEnabled) whirr.Play();
            else if (k <= 0.01f && whirr.isPlaying) whirr.Stop();
        }
    }
}
