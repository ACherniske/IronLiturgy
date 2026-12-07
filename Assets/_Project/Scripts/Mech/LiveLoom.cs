using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Steps a side's LiveWires as one WireLoom, so they touch without passing through each other (pilot
    /// chair plan 2026-12-06, Task 4c). Each frame: every wire's ports into the loom, the loom ticked with how
    /// far the ports moved against the chair (a fold moves them; the mech walking moves the whole chair, which
    /// costs no extra sub-steps), then each wire redrawn. The wires it owns skip their own tick.
    /// </summary>
    public class LiveLoom : MonoBehaviour
    {
        [Tooltip("The side's wires, in port order.")]
        [SerializeField] LiveWire[] wires = new LiveWire[0];
        [Tooltip("What the ports' travel is measured against (the chair's root).")]
        [SerializeField] Transform chair;

        Vector3[] _last;   // each wire's two ports, in the chair's space, last frame

        public LiveWire[] Wires => wires;
        public Transform Chair => chair;
        public WireLoom Loom { get; private set; }

        // After every Awake, as LiveWire's own Start (ChairFold poses the plates in its Awake).
        void Start() => Init();

        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>Takes the wires over (their ropes made where the ports are now) and makes the loom.</summary>
        public void Init()
        {
            if (Loom != null || wires == null || wires.Length == 0) return;
            var ropes = new WireRope[wires.Length];
            var radii = new float[wires.Length];
            _last = new Vector3[2 * wires.Length];
            for (int k = 0; k < wires.Length; k++)
            {
                LiveWire w = wires[k];
                w.Owned = true;
                w.Init();
                if (w.Rope == null) return;   // a wire without its ends: no loom
                ropes[k] = w.Rope;
                radii[k] = w.Radius;
                _last[2 * k] = Local(w.PlateEnd.position);
                _last[2 * k + 1] = Local(w.ChairEnd.position);
            }

            Loom = new WireLoom(ropes, radii);
        }

        /// <summary>Advances the side's wires by <paramref name="dt"/> with the ports where they are now, and redraws them.</summary>
        public void Tick(float dt)
        {
            Init();
            if (Loom == null || !(dt > 0f)) return;
            float travel = 0f;
            for (int k = 0; k < wires.Length; k++)
            {
                LiveWire w = wires[k];
                Vector3 a = w.PlateEnd.position, b = w.ChairEnd.position;
                Vector3 la = Local(a), lb = Local(b);
                travel = Mathf.Max(travel, Mathf.Max((la - _last[2 * k]).magnitude, (lb - _last[2 * k + 1]).magnitude));
                _last[2 * k] = la;
                _last[2 * k + 1] = lb;
                Loom.SetEnds(k, a, w.PlateAxisWorld, b, w.ChairAxisWorld);
            }

            Loom.Tick(dt, travel);
            for (int k = 0; k < wires.Length; k++) wires[k].Redraw();
        }

        Vector3 Local(Vector3 world) => chair != null ? chair.InverseTransformPoint(world) : world;
    }
}
