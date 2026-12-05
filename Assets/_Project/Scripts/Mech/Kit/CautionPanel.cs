using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K13, a caution panel (control kit Task 10): a grid of lens tiles, each lit by its own
    /// <see cref="KitLamp"/> (dark glass off; on, dim or blinking in the lamp's colour), each with a
    /// stamped label. <see cref="Set"/> one tile at a time; out-of-range tiles are ignored. No garbage
    /// once running (the lamps write through cached property blocks). An output: nothing to grab.
    /// <see cref="Tick"/> drives every lamp (the tests' seam); in play each lamp ticks itself.
    /// </summary>
    public class CautionPanel : MonoBehaviour
    {
        [Tooltip("One per tile, row by row from the top left.")]
        [SerializeField] KitLamp[] lamps;

        public int Count => lamps != null ? lamps.Length : 0;

        /// <summary>Sets the panel from code (builders and tests).</summary>
        public void Bind(KitLamp[] tileLamps) => lamps = tileLamps;

        /// <summary>What tile <paramref name="tile"/> shows; anything else is ignored.</summary>
        public void Set(int tile, LampMode mode)
        {
            if (lamps == null || tile < 0 || tile >= lamps.Length || lamps[tile] == null) return;
            lamps[tile].Mode = mode;
        }

        /// <summary>What tile <paramref name="tile"/> shows (Off for no such tile).</summary>
        public LampMode Get(int tile) =>
            lamps == null || tile < 0 || tile >= lamps.Length || lamps[tile] == null ? LampMode.Off : lamps[tile].Mode;

        /// <summary>Lights every tile for <paramref name="time"/>.</summary>
        public void Tick(float time)
        {
            if (lamps == null) return;
            for (int i = 0; i < lamps.Length; i++)
                if (lamps[i] != null) lamps[i].Tick(time);
        }
    }
}
