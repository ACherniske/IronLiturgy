using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The chair throttle's gear lamps (pilot chair plan 2026-12-06, Task 4f): lamp i is on while the
    /// chair has power (its <see cref="ChairFold"/>'s battery) and the lever is in gear i, every other
    /// lamp off; all dark without power. The lever's gear never depends on power. Writes a lamp's mode
    /// only when it changes; no allocations.
    /// </summary>
    public class ThrottleLamps : MonoBehaviour
    {
        [SerializeField] KitLever lever;
        [Tooltip("One per gear, Reverse to Fast.")]
        [SerializeField] KitLamp[] lamps;
        [Tooltip("The chair whose battery powers the lamps. Empty reads as no power.")]
        [SerializeField] ChairFold power;

        void Update() => Tick();

        public void Tick()
        {
            if (lamps == null) return;
            bool powered = power != null && power.BatteryOn;
            int gear = powered && lever != null ? lever.Band : -1;
            for (int i = 0; i < lamps.Length; i++)
            {
                KitLamp lamp = lamps[i];
                if (lamp == null) continue;
                LampMode want = i == gear ? LampMode.On : LampMode.Off;
                if (lamp.Mode != want) lamp.Mode = want;
            }
        }
    }
}
