using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The covered Master Arm switch on the front panel: a flip-up cover over the arm switch, both
    /// poked with a fingertip (<see cref="PokeSwitch"/>), with the rules in <see cref="MasterArm"/>.
    /// The arm switch is locked while the cover is down, and for <c>unlockDelay</c> after it opens so
    /// the push that opened the cover cannot carry on into the switch. Closing the cover snaps the
    /// switch back to SAFE. While the cover is down the switch cannot be poked at all, or it steals
    /// the poke meant for the cover. Master Arm blocks firing only: aiming, lock, lasing and toe-in work while SAFE.
    /// </summary>
    public class MasterArmPanel : MonoBehaviour
    {
        [SerializeField] PokeSwitch cover;
        [SerializeField] PokeSwitch armSwitch;
        [Tooltip("Main power: the cover is locked until power-on and closes on power-off. Empty = always powered.")]
        [SerializeField] MechPower power;
        [Tooltip("Start with the cover up and armed (testing).")]
        [SerializeField] bool startArmed;
        [Tooltip("Seconds the arm switch stays locked after the cover opens.")]
        [SerializeField] float unlockDelay = 0.5f;

        MasterArm _arm;
        float _unlockAt = float.PositiveInfinity;

        /// <summary>The gun can fire.</summary>
        public bool Armed => _arm != null && _arm.Armed;

        /// <summary>The cover is up.</summary>
        public bool CoverOpen => _arm != null && _arm.CoverOpen;

        void Awake()
        {
            _arm = new MasterArm(startArmed);
        }

        void OnEnable()
        {
            if (cover != null) cover.onChanged.AddListener(OnCover);
            if (armSwitch != null) armSwitch.onChanged.AddListener(OnSwitch);
            if (power != null)
            {
                power.PoweredOn += OnPoweredOn;
                power.PoweredOff += OnPoweredOff;
            }
        }

        void OnDisable()
        {
            if (cover != null) cover.onChanged.RemoveListener(OnCover);
            if (armSwitch != null) armSwitch.onChanged.RemoveListener(OnSwitch);
            if (power != null)
            {
                power.PoweredOn -= OnPoweredOn;
                power.PoweredOff -= OnPoweredOff;
            }
        }

        // Dead until start-up: the cover takes no pokes (a poke buzzes) until power-on.
        void OnPoweredOn()
        {
            if (cover != null) cover.Locked = false;
        }

        // Power-off closes the cover (which snaps the switch back to SAFE and locks it) and locks it.
        void OnPoweredOff()
        {
            if (cover == null) return;
            cover.Locked = false;
            cover.Set(false);
            cover.Locked = true;
        }

        void Start()
        {
            // After the switches' own Awake, which sets them to their start state.
            if (cover != null)
            {
                cover.Set(_arm.CoverOpen, false);
                cover.Locked = power != null && !power.Powered;
            }

            // The startArmed testing box on a dead mech: close the cover (SAFE) and keep it locked.
            if (power != null && !power.Powered && _arm.CoverOpen && cover != null)
            {
                cover.Locked = false;
                cover.Set(false);
                cover.Locked = true;
            }
            if (armSwitch != null)
            {
                armSwitch.Set(_arm.Armed, false);
                armSwitch.Locked = !_arm.CoverOpen;
                armSwitch.Pokeable = _arm.CoverOpen;
            }
        }

        void Update() => Tick(Time.time);

        /// <summary>Unlocks the arm switch once <c>unlockDelay</c> has passed since the cover opened (Update calls it with <see cref="Time.time"/>).</summary>
        public void Tick(float now)
        {
            if (armSwitch != null && armSwitch.Locked && _arm.CoverOpen && now >= _unlockAt)
            {
                armSwitch.Locked = false;
                _unlockAt = float.PositiveInfinity;
            }
        }

        void OnCover(bool open)
        {
            if (open == _arm.CoverOpen)
            {
                return;
            }

            _arm.ToggleCover();
            if (armSwitch == null)
            {
                return;
            }

            armSwitch.Locked = true;
            armSwitch.Pokeable = _arm.CoverOpen;
            if (_arm.CoverOpen)
            {
                _unlockAt = Time.time + unlockDelay;
            }
            else
            {
                _unlockAt = float.PositiveInfinity;
                armSwitch.Set(false, false);
            }
        }

        void OnSwitch(bool on)
        {
            if (on == _arm.Armed)
            {
                return;
            }

            if (!_arm.ToggleSwitch())
            {
                armSwitch.Set(_arm.Armed, false);
            }
        }
    }
}
