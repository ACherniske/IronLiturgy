using System;
using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The right-arm cannon. The right trigger (pressed this frame, with the aim stick in hand)
    /// pulls through <see cref="FireControl"/> with the Master Arm state:
    /// <list type="bullet">
    /// <item>Fired: a pooled <see cref="Shell"/> leaves along the bore, with the muzzle flash, the
    /// boom, a strong right-hand pulse (and a light left one), the barrel kicking back and a casing
    /// thrown out to the right.</item>
    /// <item>Safe, NoChain or Empty: a dry click and a light tick; the HUD flashes the arm or feed box.</item>
    /// <item>Cycling: nothing.</item>
    /// </list>
    /// A shell starts at the breech (the arm pivot), not the muzzle, so its first step covers the
    /// barrel: with the muzzle pushed through a wall the shell hits the wall instead of starting
    /// beyond it. It flies along the muzzle's forward and does not take on the mech's own speed.
    /// The rounds come from the chain (<see cref="FeedMechanism"/>): each shot takes one from its
    /// <see cref="ChainFeed"/> and tells the mechanism, which moves the visible chain. With no feed
    /// wired the gun never fires.
    /// Runs after <see cref="AimController"/>, so it reads this frame's trigger and arm pose.
    /// No per-frame allocation.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class Cannon : MonoBehaviour
    {
        const int ShellPoolSize = 8;
        const int CasingPoolSize = 6;

        [SerializeField] AimController aim;
        [Tooltip("ARMAMENT's guarded MASTER ARM: on, the cannon is armed.")]
        [SerializeField] GuardedToggle armSwitch;
        [Tooltip("The electrical hub (cockpit finish Task 8): this system's power is its circuit there; none, as before.")]
        [SerializeField] CockpitElectrics electrics;
        [Tooltip("Main power: unpowered, the trigger does nothing. Empty = always powered.")]
        [SerializeField] MechPower power;

        [Header("Bore")]
        [Tooltip("Where a shell starts: the arm pivot, inside the mech, on the bore line.")]
        [SerializeField] Transform breech;
        [Tooltip("The barrel's end. Shells fly along its forward.")]
        [SerializeField] Transform muzzle;
        [Tooltip("The barrel mesh, kicked back along its local Z on each shot.")]
        [SerializeField] Transform barrel;
        [SerializeField] Shell shellPrefab;

        [Header("Gun")]
        [Tooltip("The chain feed on the right console: the gun's only source of rounds.")]
        [SerializeField] FeedMechanism feed;
        [SerializeField] float cycleSeconds = 0.8f;
        [SerializeField] float shellSpeed = 200f;
        [SerializeField] float maxRange = 300f;
        [SerializeField] float recoilDistance = 0.12f;
        [SerializeField] float recoilSeconds = 0.3f;

        [Header("Feedback")]
        [SerializeField] MechHaptics haptics;
        [Tooltip("Muzzle flash, played on each shot.")]
        [SerializeField] ParticleSystem flash;
        [Tooltip("Impact puff, world space: particles are emitted where a shell strikes.")]
        [SerializeField] ParticleSystem impact;
        [SerializeField] int impactParticles = 16;
        [Tooltip("3D source at the muzzle: the boom and the dry click.")]
        [SerializeField] AudioSource boom;
        [SerializeField] float boomVolume = 1f;

        [Header("Casings")]
        [SerializeField] Material casingMaterial;
        [Tooltip("Casing size: diameter and length (m).")]
        [SerializeField] Vector2 casingSize = new Vector2(0.1f, 0.3f);
        [Tooltip("Where a casing appears, in the breech's space (m).")]
        [SerializeField] Vector3 casingPort = new Vector3(0.25f, 0.1f, 0.2f);
        [Tooltip("Throw speed in the breech's space (m/s): out to the right, up and a little back.")]
        [SerializeField] Vector3 casingThrow = new Vector3(3f, 2.5f, -0.5f);

        Shell[] _shells;
        Rigidbody[] _casings;
        int _nextShell;
        int _nextCasing;
        RecoilKick _recoil;
        Vector3 _barrelRest;
        AudioClip _boomClip;
        AudioClip _dryClip;
        Action<Shell> _onShellDone;
        FireControl _fire;
        ChainFeed _chain;

        /// <summary>The chain the gun feeds from (the feed mechanism's, or an empty one if none is wired).</summary>
        public ChainFeed Chain
        {
            get
            {
                Init();
                return _chain;
            }
        }

        /// <summary>The trigger rules and the ammo count.</summary>
        public FireControl Fire
        {
            get
            {
                Init();
                return _fire;
            }
        }

        /// <summary>Raised on every trigger pull with what it did.</summary>
        public event Action<FireOutcome> TriggerPulled;

        /// <summary>MASTER ARM on.</summary>
        public bool Armed => armSwitch != null && armSwitch.IsOn;
        /// <summary>The ARM circuit live (or no hub): with it dead the trigger is safe, whatever MASTER ARM says.</summary>
        public bool ArmPowered => electrics == null || electrics.Has(Circuit.Arm);
        /// <summary>The FEED circuit live (or no hub): with it dead, no round comes up.</summary>
        public bool Fed => electrics == null || electrics.Has(Circuit.Feed);

        void Awake() => Init();

        // Builds the gun once: from Awake in play, or on first use in an EditMode test (no Awake there).
        void Init()
        {
            if (_fire != null)
            {
                return;
            }

            _chain = feed != null ? feed.Feed : new ChainFeed();
            _fire = new FireControl(_chain, cycleSeconds);
            _recoil = new RecoilKick(recoilDistance, recoilSeconds);
            if (barrel != null)
            {
                _barrelRest = barrel.localPosition;
            }

            if (boom == null)
            {
                boom = (muzzle != null ? muzzle.gameObject : gameObject).AddComponent<AudioSource>();
                boom.spatialBlend = 1f;
                boom.minDistance = 2f;
            }

            boom.playOnAwake = false;
            _boomClip = MechSounds.CannonBoom();
            _dryClip = MechSounds.DryClick();
            _onShellDone = OnShellDone;

            _shells = new Shell[shellPrefab != null ? ShellPoolSize : 0];
            for (int i = 0; i < _shells.Length; i++)
            {
                _shells[i] = Instantiate(shellPrefab);
                _shells[i].name = $"{shellPrefab.name}_{i}";
                _shells[i].gameObject.SetActive(false);
            }

            AudioClip clink = MechSounds.CasingClink();
            int debris = LayerMask.NameToLayer("Debris");
            _casings = new Rigidbody[CasingPoolSize];
            for (int i = 0; i < _casings.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);   // 2 units tall: scale y is half the length
                go.name = $"Casing_{i}";
                go.layer = debris;
                go.transform.localScale = new Vector3(casingSize.x, casingSize.y * 0.5f, casingSize.x);
                if (casingMaterial != null)
                {
                    go.GetComponent<Renderer>().sharedMaterial = casingMaterial;
                }

                var body = go.AddComponent<Rigidbody>();
                body.mass = 4f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                go.AddComponent<Casing>().Init(clink);
                go.SetActive(false);
                _casings[i] = body;
            }
        }

        void OnDestroy()
        {
            if (_shells != null)
            {
                foreach (var s in _shells) if (s != null) Destroy(s.gameObject);
            }

            if (_casings != null)
            {
                foreach (var c in _casings) if (c != null) Destroy(c.gameObject);
            }
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Advances the cycle and recoil by <paramref name="dt"/> seconds and reads the trigger (Update calls it each frame).</summary>
        public void Tick(float dt)
        {
            if (!(dt > 0f))
            {
                return;
            }

            Init();
            _fire.Tick(dt);
            _recoil.Tick(dt);
            if (barrel != null)
            {
                barrel.localPosition = _barrelRest - new Vector3(0f, 0f, _recoil.Offset);
            }

            // A disabled controller's last input is not read (P2E-1); unpowered, the trigger does nothing.
            bool powered = power == null || power.Powered;
            if (powered && aim != null && aim.enabled && aim.gameObject.activeInHierarchy && aim.Input.Fire)
            {
                PullTrigger();
            }
        }

        /// <summary>One trigger pull (Update calls it on the right trigger); returns what it did.</summary>
        public FireOutcome PullTrigger()
        {
            Init();
            // Cockpit finish Task 8: ARM's breaker out, safe; FEED's out, no round comes up (the chain stays as it is).
            bool armed = Armed && ArmPowered;
            FireOutcome outcome = Fed ? _fire.TryFire(armed) : armed ? FireOutcome.NoChain : FireOutcome.Safe;
            switch (outcome)
            {
                case FireOutcome.Fired:
                    Shoot();
                    if (feed != null) feed.OnFired();
                    break;
                case FireOutcome.Safe:
                case FireOutcome.NoChain:
                case FireOutcome.Empty:
                    boom.PlayOneShot(_dryClip, 0.8f);
                    if (haptics != null) haptics.Pulse(Hand.Right, 0.15f, 0.03f);
                    break;
            }

            TriggerPulled?.Invoke(outcome);
            return outcome;
        }

        void Shoot()
        {
            if (breech != null && muzzle != null && _shells.Length > 0)
            {
                NextShell().Launch(breech.position, muzzle.forward, shellSpeed, maxRange, aim.RangeMask, _onShellDone);
            }

            if (flash != null) flash.Play(true);
            boom.PlayOneShot(_boomClip, boomVolume);
            if (haptics != null)
            {
                haptics.Pulse(Hand.Right, 0.9f, 0.15f);
                haptics.Pulse(Hand.Left, 0.3f, 0.1f);
            }

            _recoil.Kick();
            EjectCasing();
        }

        Shell NextShell()
        {
            // A free shell if there is one (at 200 m/s and 300 m a shell lives 1.5 s, two cycles);
            // else the oldest is taken back mid-flight.
            for (int i = 0; i < _shells.Length; i++)
            {
                int k = (_nextShell + i) % _shells.Length;
                if (!_shells[k].gameObject.activeSelf)
                {
                    _nextShell = (k + 1) % _shells.Length;
                    return _shells[k];
                }
            }

            Shell oldest = _shells[_nextShell];
            _nextShell = (_nextShell + 1) % _shells.Length;
            return oldest;
        }

        void OnShellDone(Shell shell)
        {
            if (shell.Hit && impact != null)
            {
                var emit = new ParticleSystem.EmitParams { position = shell.HitPoint, applyShapeToPosition = true };
                impact.Emit(emit, impactParticles);
            }
        }

        void EjectCasing()
        {
            if (breech == null)
            {
                return;
            }

            Rigidbody casing = _casings[_nextCasing];
            _nextCasing = (_nextCasing + 1) % _casings.Length;
            casing.gameObject.SetActive(false);   // taken back if it is still lying about

            // Lying across the bore, thrown out of the breech's right side with a tumble.
            Quaternion rotation = breech.rotation * Quaternion.Euler(0f, 0f, 90f);
            casing.transform.SetPositionAndRotation(breech.TransformPoint(casingPort), rotation);
            casing.gameObject.SetActive(true);
            casing.position = casing.transform.position;
            casing.rotation = rotation;
            casing.linearVelocity = breech.TransformDirection(casingThrow);
            casing.angularVelocity = breech.TransformDirection(new Vector3(0f, 6f, 9f));
        }
    }
}
