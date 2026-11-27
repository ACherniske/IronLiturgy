using System;
using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A pop-up range target: a plate on a hinge that rises from lying flat (fallen back, away from
    /// the firing pad) to upright, stays up, then drops, following <see cref="PopUpCycle"/>. The
    /// plate's <see cref="Lockable"/> can be locked only while it is rising or up. A shell that hits
    /// it then scores once: the plate is hidden and six chunks cut from it are shown at its pose and
    /// thrown from the hit. The next pop-up (or <see cref="ResetDown"/>) puts the chunks back, hidden
    /// and kinematic. Nothing is made or destroyed in play.
    /// <para><see cref="PopUp"/>, <see cref="ResetDown"/> and the three events are the hooks Plan 4's
    /// trial manager uses.</para>
    /// </summary>
    public class RangeTarget : MonoBehaviour, IShellTarget
    {
        [Tooltip("Lane index: 0..3 for 25 / 50 / 75 / 100 m.")]
        [SerializeField] int lane;
        [Tooltip("Distance from the firing pad (m).")]
        [SerializeField] float range;

        [Header("Parts")]
        [Tooltip("Turns about its local X: identity is upright, -90 is flat (fallen back).")]
        [SerializeField] Transform hinge;
        [Tooltip("The whole plate (Target layer, BoxCollider, Lockable).")]
        [SerializeField] GameObject plate;
        [Tooltip("The pieces the plate breaks into (Debris layer), hidden and kinematic until a hit.")]
        [SerializeField] Rigidbody[] chunks;
        [Tooltip("3D source for the hit crack. Created at runtime if empty.")]
        [SerializeField] AudioSource sound;

        [Header("Cycle")]
        [SerializeField] float riseSeconds = 0.4f;
        [SerializeField] float upSeconds = 6f;
        [SerializeField] float dropSeconds = 0.4f;

        [Header("Shatter")]
        [SerializeField] float chunkForce = 6f;
        [SerializeField] float chunkRadius = 1.5f;
        [SerializeField] float chunkUpwards = 0.2f;

        PopUpCycle _cycle;
        Lockable _lockable;
        Vector3[] _chunkPositions;
        Quaternion[] _chunkRotations;
        AudioClip _crack;
        float _shownRaise = float.NaN;

        /// <summary>Lane index, 0..3 for 25 / 50 / 75 / 100 m.</summary>
        public int Lane => lane;

        /// <summary>Distance from the firing pad (m).</summary>
        public float Range => range;

        /// <summary>Where the target is in its cycle.</summary>
        public TargetState State => Cycle.State;

        /// <summary>It started to rise.</summary>
        public event Action<RangeTarget> Popped;

        /// <summary>A shell broke it.</summary>
        public event Action<RangeTarget, TargetHit> HitScored;

        /// <summary>It went back down unhit.</summary>
        public event Action<RangeTarget> Expired;

        PopUpCycle Cycle
        {
            get
            {
                if (_cycle == null) Init();
                return _cycle;
            }
        }

        void Awake() => Init();

        // Also run on first use, so edit-mode tests can drive a target that never woke.
        void Init()
        {
            if (_cycle != null)
            {
                return;
            }

            _cycle = new PopUpCycle(riseSeconds, upSeconds, dropSeconds);
            _lockable = plate != null ? plate.GetComponent<Lockable>() : null;
            int n = chunks != null ? chunks.Length : 0;
            _chunkPositions = new Vector3[n];
            _chunkRotations = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                _chunkPositions[i] = chunks[i].transform.localPosition;
                _chunkRotations[i] = chunks[i].transform.localRotation;
            }

            if (Application.isPlaying)
            {
                if (sound == null)
                {
                    sound = gameObject.AddComponent<AudioSource>();
                    sound.spatialBlend = 1f;
                    sound.minDistance = 15f;
                    sound.maxDistance = 300f;
                }

                sound.playOnAwake = false;
                _crack = MechSounds.TargetHit();
            }

            Apply();
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Advances the cycle by <paramref name="dt"/> seconds (Update calls it each frame).</summary>
        public void Tick(float dt)
        {
            if (Cycle.Tick(dt))
            {
                Expired?.Invoke(this);
            }

            Apply();
        }

        /// <summary>Raises it from Down or Broken (a broken plate is whole again); false otherwise.</summary>
        public bool PopUp()
        {
            if (!Cycle.PopUp())
            {
                return false;
            }

            Mend();
            Apply();
            Popped?.Invoke(this);
            return true;
        }

        /// <summary>Puts it down at once, the plate whole, from any state. Raises no event.</summary>
        public void ResetDown()
        {
            Cycle.ResetDown();
            Mend();
            Apply();
        }

        /// <summary>A shell struck it: scores and shatters only while it can be hit.</summary>
        public void OnShellHit(Vector3 point, Vector3 direction)
        {
            float secondsUp = Cycle.SecondsUp;
            if (!Cycle.Hit())
            {
                return;
            }

            Transform face = plate.transform;
            var hit = TargetHit.At(point, face.position, face.forward, range, secondsUp);
            plate.SetActive(false);
            Vector3 blast = point - direction * 0.2f;
            for (int i = 0; i < chunks.Length; i++)
            {
                Rigidbody c = chunks[i];
                c.gameObject.SetActive(true);
                c.isKinematic = false;
                c.AddExplosionForce(chunkForce, blast, chunkRadius, chunkUpwards, ForceMode.Impulse);
            }

            if (sound != null && _crack != null)
            {
                sound.PlayOneShot(_crack);
            }

            Apply();
            HitScored?.Invoke(this, hit);
        }

        // The plate whole again, the chunks home, hidden and kinematic.
        void Mend()
        {
            for (int i = 0; i < chunks.Length; i++)
            {
                Rigidbody c = chunks[i];
                if (!c.isKinematic)
                {
                    c.linearVelocity = Vector3.zero;
                    c.angularVelocity = Vector3.zero;
                    c.isKinematic = true;
                }

                c.transform.SetLocalPositionAndRotation(_chunkPositions[i], _chunkRotations[i]);
                c.gameObject.SetActive(false);
            }

            plate.SetActive(true);
        }

        // Hinge angle and lockability from the cycle. The hinge is turned only when the angle changes:
        // touching it while broken would re-sync the flying chunks under it every frame.
        void Apply()
        {
            if (hinge != null && _cycle.Raise01 != _shownRaise)
            {
                _shownRaise = _cycle.Raise01;
                hinge.localRotation = Quaternion.Euler(-90f * (1f - _shownRaise), 0f, 0f);
            }

            if (_lockable != null)
            {
                _lockable.CanLock = _cycle.CanBeHit;
            }
        }
    }
}
