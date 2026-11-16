using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The coolant purge: pulling the overhead ring dumps all dash heat at once, then the
    /// purge needs 20 s to recharge. A good purge hisses, vents steam and kicks the pulling
    /// hand; a pull during the recharge only clunks.
    /// </summary>
    public class CoolantPurge : MonoBehaviour
    {
        [SerializeField] PullHandle handle;
        [SerializeField] MechMover mover;
        [SerializeField] MechHaptics haptics;
        [Tooltip("Steam burst played on a successful purge.")]
        [SerializeField] ParticleSystem vent;
        [Tooltip("Plays the hiss and clunk. Created at runtime if empty.")]
        [SerializeField] AudioSource sfx;

        AudioClip _hiss;
        AudioClip _clunk;

        void Awake()
        {
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false;
                sfx.spatialBlend = 0f;
            }

            _hiss = MechSounds.SteamHiss();
            _clunk = MechSounds.PurgeClunk();
        }

        void OnEnable()
        {
            if (handle != null) handle.onPulled.AddListener(OnPulled);
        }

        void OnDisable()
        {
            if (handle != null) handle.onPulled.RemoveListener(OnPulled);
        }

        void OnPulled()
        {
            if (mover.Motion.Heat.TryPurge())
            {
                sfx.PlayOneShot(_hiss);
                if (vent != null) vent.Play();
                if (haptics != null) haptics.Pulse(handle.PulledBy, 0.7f, 0.25f);
            }
            else
            {
                sfx.PlayOneShot(_clunk);
            }
        }
    }
}
