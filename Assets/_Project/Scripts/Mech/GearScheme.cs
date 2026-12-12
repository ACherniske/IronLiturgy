using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The chair throttle follows the drive scheme (owner, 2026-12-08). Modern has no reverse gear (the
    /// move stick walks backward; the lever's Reverse reads as neutral), so the lever's gate stays shut
    /// even to a lift and the R lettering hides: the lever runs P 1 2. Classic keeps all four gears and
    /// shows the R. No mover reads as Modern, the default (the chair isn't in the mech yet). Writes only on
    /// a change; no allocations.
    /// </summary>
    public class GearScheme : MonoBehaviour
    {
        [Tooltip("The mech's mover, whose scheme this follows. Empty reads as Modern.")]
        [SerializeField] MechMover mover;
        [SerializeField] KitLever lever;
        [Tooltip("The painted R by the slot: hidden while there is no reverse gear.")]
        [SerializeField] GameObject reverseMark;

        void Update() => Tick();

        public void Tick()
        {
            bool noReverse = mover == null || mover.Scheme == DriveScheme.Modern;
            if (lever != null && lever.GateLocked != noReverse) lever.GateLocked = noReverse;
            if (reverseMark != null && reverseMark.activeSelf == noReverse) reverseMark.SetActive(!noReverse);
        }
    }
}
