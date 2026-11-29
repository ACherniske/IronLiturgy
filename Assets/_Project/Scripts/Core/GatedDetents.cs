using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// A lever's bands with a lift-over gate (control kit K8): bands from their lower edges along the
    /// lever's travel (0 full back, 1 full forward), e.g. CUTOFF [0, 0.3) and IDLE [0.3, 1]. A gate
    /// stands in the gated band at <c>gateEdge</c>: from behind it the lever can't go forward past it
    /// unless lifted; once over it (lifted), the gate is behind it and the lift can drop. Coming back
    /// is free, and the gate shuts again behind a lever that comes back behind it. A band changes once
    /// the lever is past an edge by <c>hysteresis</c>, so a lever resting on an edge can't chatter. Let go
    /// in the gated band, it settles to the nearest stop: behind the gate to the band's rest (its lower
    /// edge), over it on to the next band's lower edge (IDLE); in any other band it stays where it is.
    /// </summary>
    public sealed class GatedDetents
    {
        readonly float[] _edges;
        readonly float _hysteresis;
        readonly int _gated;
        readonly float _gate;
        bool _over;   // the lever is forward of the gate

        public GatedDetents(float[] lowerEdges, float hysteresis = 0.03f, int gatedBand = 0, float gateEdge = 0.15f)
        {
            if (lowerEdges == null || lowerEdges.Length < 2) throw new ArgumentException("two bands or more", nameof(lowerEdges));
            if (lowerEdges[0] != 0f) throw new ArgumentException("the first band starts at 0", nameof(lowerEdges));
            for (int i = 1; i < lowerEdges.Length; i++)
                if (!(lowerEdges[i] > lowerEdges[i - 1]) || lowerEdges[i] > 1f)
                    throw new ArgumentException("edges rise within 0..1", nameof(lowerEdges));
            if (gatedBand < 0 || gatedBand >= lowerEdges.Length - 1) throw new ArgumentException("a band with one after it", nameof(gatedBand));
            if (!(gateEdge > lowerEdges[gatedBand]) || !(gateEdge < lowerEdges[gatedBand + 1]))
                throw new ArgumentException("inside the gated band", nameof(gateEdge));
            float narrowest = 1f - lowerEdges[lowerEdges.Length - 1];
            for (int i = 1; i < lowerEdges.Length; i++) narrowest = Math.Min(narrowest, lowerEdges[i] - lowerEdges[i - 1]);
            if (hysteresis < 0f || hysteresis >= narrowest / 2f) throw new ArgumentException("under half the narrowest band", nameof(hysteresis));
            _edges = (float[])lowerEdges.Clone();
            _hysteresis = hysteresis;
            _gated = gatedBand;
            _gate = gateEdge;
            Current = gatedBand;
        }

        /// <summary>The band the lever reports.</summary>
        public int Current { get; private set; }

        /// <summary>Where the lever can be for a hand at <paramref name="normalized"/>: held at the gate
        /// from behind it unless <paramref name="lifted"/>.</summary>
        public float Clamp(float normalized, bool lifted)
        {
            float v = normalized < 0f ? 0f : normalized > 1f ? 1f : normalized;
            if (!_over && !lifted && v > _gate) v = _gate;
            return v;
        }

        /// <summary>The hand has the lever at <paramref name="normalized"/> (clamped at the gate here
        /// too). True when the band changed.</summary>
        public bool Update(float normalized, bool lifted)
        {
            float v = Clamp(normalized, lifted);
            _over = v > _gate;
            int before = Current;
            while (Current < _edges.Length - 1 && v >= _edges[Current + 1] + _hysteresis) Current++;
            while (Current > 0 && v < _edges[Current] - _hysteresis) Current--;
            return Current != before;
        }

        /// <summary>Let go at <paramref name="normalized"/>: the stop it settles to. It reports that
        /// stop's band at once.</summary>
        public float Release(float normalized)
        {
            float v = normalized < 0f ? 0f : normalized > 1f ? 1f : normalized;
            if (v >= _edges[_gated] && v < _edges[_gated + 1])
                v = v > _gate ? _edges[_gated + 1] : _edges[_gated];
            _over = v > _gate;
            Current = BandOf(v);
            return v;
        }

        int BandOf(float v)
        {
            int b = 0;
            while (b < _edges.Length - 1 && v >= _edges[b + 1]) b++;
            return b;
        }
    }
}
