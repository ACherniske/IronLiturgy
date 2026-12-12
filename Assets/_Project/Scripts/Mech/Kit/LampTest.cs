using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// ANN LT on MASTER (look gate 2, owner 2026-12-09): at TEST (down, springs back) every lamp lights full; at DIM
    /// (up) every lamp is turned down to <see cref="Dim"/>; at BRT (centre) the lamps are as their owners set them.
    /// TEST also sweeps every needle (<see cref="NeedleGauge.Test"/>) to full scale, as the layout names (deferred
    /// clean-up, owner 2026-12-09); let go, each goes back to its reading.
    /// </summary>
    public class LampTest : MonoBehaviour
    {
        /// <summary>The lamps' brightness at DIM.</summary>
        public const float Dim = 0.35f;

        [SerializeField] ThreeWaySwitch annLt;
        [Tooltip("Every lamp under here is tested (the cockpit): found when it starts, so rebuilding a panel never leaves it stale.")]
        [SerializeField] Transform scope;
        KitLamp[] lamps;
        NeedleGauge[] gauges;
        ThreeWay _written = (ThreeWay)99;

        /// <summary>Sets the switch and the lamps' parent from code (builders).</summary>
        public void Bind(ThreeWaySwitch sw, Transform under)
        {
            annLt = sw;
            scope = under;
            lamps = null;
            gauges = null;
            _written = (ThreeWay)99;
        }

        /// <summary>Sets the switch and lamps from code (tests).</summary>
        public void Bind(ThreeWaySwitch sw, KitLamp[] all)
        {
            annLt = sw;
            lamps = all;
            _written = (ThreeWay)99;
        }

        void Update() => Tick();

        /// <summary>Writes the switch's position to every lamp when it changed.</summary>
        public void Tick()
        {
            if (lamps == null && scope != null) lamps = scope.GetComponentsInChildren<KitLamp>(true);
            if (gauges == null && scope != null) gauges = scope.GetComponentsInChildren<NeedleGauge>(true);
            if (annLt == null || lamps == null || annLt.State == _written) return;
            _written = annLt.State;
            foreach (KitLamp l in lamps)
            {
                if (l == null) continue;
                l.Test = _written == ThreeWay.Down;
                l.Brightness = _written == ThreeWay.Up ? Dim : 1f;
            }

            if (gauges == null) return;
            foreach (NeedleGauge g in gauges)
                if (g != null) g.Test = _written == ThreeWay.Down;
        }
    }
}
