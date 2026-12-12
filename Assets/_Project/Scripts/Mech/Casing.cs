using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A spent cannon casing (pooled by <see cref="Cannon"/>, on the Debris layer, which the mech's
    /// own colliders ignore): clinks when it lands or bounces hard enough.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Casing : MonoBehaviour
    {
        const float MinSpeed = 1f;
        const float MinGap = 0.08f;

        AudioSource _sound;
        AudioClip _clink;
        float _quietUntil;

        /// <summary>Sets the clink up (the Cannon calls this when it makes the casing).</summary>
        public void Init(AudioClip clink)
        {
            _clink = clink;
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.playOnAwake = false;
            _sound.spatialBlend = 1f;
            _sound.minDistance = 1f;
        }

        void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (_sound == null || speed < MinSpeed || Time.time < _quietUntil)
            {
                return;
            }

            _quietUntil = Time.time + MinGap;
            _sound.PlayOneShot(_clink, Mathf.Clamp01(speed / 6f));
        }
    }
}
