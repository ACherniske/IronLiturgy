using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Every range box label ("RNG 074 AUTO", "RNG 050 MAN", "RNG 074 LASE") inside the range
    /// limits, built once from <see cref="HudText.Range"/>, so the box costs no garbage while the
    /// measured range moves (review R6). A range outside the limits is formatted on the spot.
    /// </summary>
    public sealed class RangeLabels
    {
        const int Tags = 3;   // AUTO, MAN, LASE

        readonly int _min;
        readonly int _max;
        readonly string[] _labels;

        /// <summary>Labels for every whole metre from <see cref="RangeSetting.Min"/> to <see cref="RangeSetting.Max"/>.</summary>
        public RangeLabels() : this((int)RangeSetting.Min, (int)RangeSetting.Max) { }

        public RangeLabels(int minMetres, int maxMetres)
        {
            _min = minMetres;
            _max = Math.Max(minMetres, maxMetres);
            _labels = new string[(_max - _min + 1) * Tags];
            for (int m = _min; m <= _max; m++)
            {
                int row = (m - _min) * Tags;
                _labels[row] = HudText.Range(m, RangeMode.Auto, false);
                _labels[row + 1] = HudText.Range(m, RangeMode.Manual, false);
                _labels[row + 2] = HudText.Range(m, RangeMode.Manual, true);
            }
        }

        /// <summary>The same text as <see cref="HudText.Range"/>; the same string object each time inside the limits.</summary>
        public string Get(float metres, RangeMode mode, bool lased)
        {
            int m = (int)Math.Round(metres, MidpointRounding.AwayFromZero);
            if (m < _min || m > _max)
            {
                return HudText.Range(metres, mode, lased);
            }

            int tag = mode == RangeMode.Auto ? 0 : lased ? 2 : 1;
            return _labels[(m - _min) * Tags + tag];
        }
    }
}
