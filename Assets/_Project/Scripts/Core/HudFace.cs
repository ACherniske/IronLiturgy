using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>The windscreen HUD's look (cockpit move plan Task 1b, the panels design's Zone 13): its phosphor
    /// colour and brightness from HUD COLOR and HUD BRT, the compass tape, the type-in boot when AVIONICS comes on,
    /// and CAUTION while the master caution is lit.</summary>
    public static class HudFace
    {
        public const float BootSeconds = 1.2f;
        public const float DimmestBrightness = 0.35f;
        static readonly Color Amber = new Color(1f, 0.62f, 0.16f);   // the settings screen's phosphor
        static readonly string[] Separators = { "  ", " [", "] ", "  " };   // between the five marks
        static readonly Color Green = new Color(0.40f, 1f, 0.48f);

        /// <summary>HUD BRT's position as a brightness: DIM (index 0) 0.35 up to BRT 1.</summary>
        public static float Brightness(int index, int positions)
        {
            if (positions <= 1) return 1f;
            float t = Mathf.Clamp01(index / (float)(positions - 1));
            return Mathf.Lerp(DimmestBrightness, 1f, t);
        }

        /// <summary>The phosphor colour, amber or green, scaled by brightness; alpha 1.</summary>
        public static Color Phosphor(bool amber, float brightness)
        {
            Color c = (amber ? Amber : Green) * brightness;
            c.a = 1f;
            return c;
        }

        /// <summary>Writes the heading tape: five marks ten degrees apart round the nearest ten, the middle one
        /// bracketed ("330  340 [350] 000  010"). Returns the length.</summary>
        public static int WriteCompass(float headingDeg, char[] buf)
        {
            int centre = Mathf.RoundToInt(Mathf.Repeat(headingDeg, 360f) / 10f) * 10 % 360;
            int n = 0;
            for (int k = -2; k <= 2; k++)
            {
                if (k > -2)
                {
                    string sep = Separators[k + 1];
                    buf[n++] = sep[0];
                    buf[n++] = sep[1];
                }
                int mark = ((centre + k * 10) % 360 + 360) % 360;
                buf[n++] = (char)('0' + mark / 100);
                buf[n++] = (char)('0' + mark / 10 % 10);
                buf[n++] = (char)('0' + mark % 10);
            }
            return n;
        }

        /// <summary>How many characters of a line show, seconds after AVIONICS came on.</summary>
        public static int BootCharacters(float sinceOn, int length)
        {
            if (sinceOn >= BootSeconds) return length;
            return Mathf.Clamp(Mathf.FloorToInt(length * sinceOn / BootSeconds), 0, length);
        }

        /// <summary>The range box's AUTO tag: shown only in AUTO, blinking once a second (lit the first half).</summary>
        public static bool AutoBoxShown(RangeMode mode, float time) => mode == RangeMode.Auto && Mathf.Repeat(time, 1f) < 0.5f;

        /// <summary>CAUTION on the HUD follows the master caution lamp: lit when on or dim, blinking with it.</summary>
        public static bool CautionShown(LampMode mode, float time)
        {
            switch (mode)
            {
                case LampMode.Off: return false;
                case LampMode.Blink: return Mathf.Repeat(time, 0.5f) < 0.25f;
                default: return true;
            }
        }
    }
}
