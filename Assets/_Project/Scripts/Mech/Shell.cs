using System;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>Something a cannon shell can hit (a range target). Looked up on the hit collider or a parent.</summary>
    public interface IShellTarget
    {
        /// <param name="point">Where the shell struck.</param>
        /// <param name="direction">The shell's flight direction (unit).</param>
        void OnShellHit(Vector3 point, Vector3 direction);
    }

    /// <summary>
    /// A cannon shell in flight: no collider and no Rigidbody. Each step it raycasts the whole
    /// distance it is about to move, then moves, so a long frame cannot carry it through a plate.
    /// On a hit it tells the <see cref="IShellTarget"/> (if any) and finishes; past its maximum
    /// range it finishes unspent. Finishing puts it away (inactive) and calls <c>done</c>, which
    /// can read <see cref="Hit"/> and <see cref="HitPoint"/>. The TrailRenderer is the tracer.
    /// Flies straight (no drop) and does not take on the mech's own speed.
    /// </summary>
    public class Shell : MonoBehaviour
    {
        TrailRenderer _trail;
        Vector3 _direction;
        float _speed;
        float _left;
        LayerMask _mask;
        Action<Shell> _done;
        bool _flying;

        /// <summary>The last flight ended on something.</summary>
        public bool Hit { get; private set; }

        /// <summary>Where the last flight ended on something.</summary>
        public Vector3 HitPoint { get; private set; }

        /// <summary>What the last flight ended on (null if it ran out of range).</summary>
        public Collider HitCollider { get; private set; }

        /// <summary>Sends the shell from <paramref name="origin"/> along <paramref name="direction"/>.</summary>
        public void Launch(Vector3 origin, Vector3 direction, float speed, float maxRange, LayerMask mask, Action<Shell> done)
        {
            if (_trail == null)
            {
                _trail = GetComponent<TrailRenderer>();
            }

            _direction = direction.normalized;
            _speed = speed;
            _left = maxRange;
            _mask = mask;
            _done = done;
            Hit = false;
            HitCollider = null;
            _flying = true;

            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(_direction));
            gameObject.SetActive(true);
            if (_trail != null)
            {
                _trail.Clear();   // no streak from where it last was
            }
        }

        void Update() => Step(Time.deltaTime);

        /// <summary>Flies for <paramref name="dt"/> seconds (Update calls it each frame).</summary>
        public void Step(float dt)
        {
            if (!_flying || !(dt > 0f))
            {
                return;
            }

            Vector3 from = transform.position;
            float step = Mathf.Min(_speed * dt, _left);
            if (Physics.Raycast(from, _direction, out RaycastHit hit, step, _mask, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point;
                Hit = true;
                HitPoint = hit.point;
                HitCollider = hit.collider;
                var target = hit.collider.GetComponentInParent<IShellTarget>();
                target?.OnShellHit(hit.point, _direction);
                Finish();
                return;
            }

            transform.position = from + _direction * step;
            _left -= step;
            if (_left <= 0f)
            {
                Finish();
            }
        }

        void Finish()
        {
            _flying = false;
            gameObject.SetActive(false);
            var done = _done;
            _done = null;
            done?.Invoke(this);
        }
    }
}
