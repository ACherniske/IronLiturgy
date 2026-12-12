namespace IronLiturgy.Core
{
    /// <summary>
    /// The cockpit readout text (speed, gear notch in Classic, heat, purge, start-up prompt, aim debug)
    /// written into one reused character buffer, so a change makes no garbage. It reads exactly as
    /// the interpolated string the HUD used to build:
    /// <code>
    /// SPD   {speed,5:0.0} m/s
    /// THR   {notch}                       (Classic only)
    /// HEAT  {heat,3}%
    /// PURGE {seconds}s | READY
    /// SET GEAR - HOLD LEFT STICK          (Modern, until the mech first moves)
    /// AIM  {x,5:+0.00;-0.00} {y,5:+0.00;-0.00}   (aim debug)
    /// </code>
    /// Values come in as whole tenths or hundredths, so no float formatting is needed.
    /// </summary>
    public sealed class CockpitReadout
    {
        /// <summary>The characters written by the last <see cref="Write"/>; valid up to <see cref="Length"/>.</summary>
        public char[] Buffer { get; } = new char[256];

        /// <summary>How many characters of <see cref="Buffer"/> the last <see cref="Write"/> filled.</summary>
        public int Length { get; private set; }

        readonly char[] _digits = new char[24];

        /// <summary>Writes the readout; returns its length.</summary>
        public int Write(int speedTenths, bool modern, ThrottleStep step, int heatPercent, int purgeSeconds,
            bool prompt, bool showAim, int tiltXHundredths, int tiltYHundredths)
        {
            Length = 0;
            Append("SPD   ");
            AppendFixed(speedTenths, 1, 5, false);
            Append(" m/s\n");
            if (!modern)
            {
                Append("THR   ");
                Append(HudText.Notch(step));
                Append('\n');
            }

            Append("HEAT  ");
            AppendFixed(heatPercent, 0, 3, false);
            Append("%\nPURGE ");
            if (purgeSeconds > 0)
            {
                AppendFixed(purgeSeconds, 0, 0, false);
                Append('s');
            }
            else
            {
                Append("READY");
            }

            if (prompt)
            {
                Append("\nSET GEAR - HOLD LEFT STICK");
            }

            if (showAim)
            {
                Append("\nAIM  ");
                AppendFixed(tiltXHundredths, 2, 5, true);
                Append(' ');
                AppendFixed(tiltYHundredths, 2, 5, true);
            }

            return Length;
        }

        /// <summary>The last readout as a string (allocates: tests and debugging only).</summary>
        public override string ToString() => new string(Buffer, 0, Length);

        void Append(char c)
        {
            if (Length < Buffer.Length)
            {
                Buffer[Length++] = c;
            }
        }

        void Append(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                Append(s[i]);
            }
        }

        // value / 10^decimals, right-aligned in width: a '-' when negative, a '+' otherwise if plus.
        void AppendFixed(int value, int decimals, int width, bool plus)
        {
            bool negative = value < 0;
            long v = negative ? -(long)value : value;
            int n = 0;
            for (int d = 0; d < decimals; d++)
            {
                _digits[n++] = (char)('0' + (int)(v % 10));
                v /= 10;
            }

            if (decimals > 0)
            {
                _digits[n++] = '.';
            }

            do
            {
                _digits[n++] = (char)('0' + (int)(v % 10));
                v /= 10;
            }
            while (v > 0);

            if (negative)
            {
                _digits[n++] = '-';
            }
            else if (plus)
            {
                _digits[n++] = '+';
            }

            for (int pad = n; pad < width; pad++)
            {
                Append(' ');
            }

            while (n > 0)
            {
                Append(_digits[--n]);
            }
        }
    }
}
