using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// The settings screen's text, written into a caller's char buffer so a redraw makes no garbage.
    /// A row line is <see cref="Width"/> characters: the pick marker ('>' or ' '), a space, the label, and
    /// the value right-aligned to the edge ("  SWAY              70 %"). An action row shows no value.
    /// The footer is the page's title and its place among the pages of that title ("SETTINGS 2/3"),
    /// unpadded; the screen centres it.
    /// </summary>
    public static class ScreenText
    {
        public const int Width = 24;

        /// <summary>Writes the line for <paramref name="slot"/> on the shown page; returns its length,
        /// <see cref="Width"/>, or 0 for an empty slot (nothing written).</summary>
        public static int Line(ScreenMenu menu, int slot, char[] buf)
        {
            CheckBuffer(buf);
            var rows = menu.CurrentPage.Rows;
            if (slot < 0 || slot >= rows.Length) return 0;

            var row = menu.Model.Row(rows[slot]);
            for (int i = 0; i < Width; i++) buf[i] = ' ';
            buf[0] = slot == menu.Picked ? '>' : ' ';
            Copy(row.Label, buf, 2);

            int v = menu.Model.Get(row.Id);
            switch (row.Kind)
            {
                case SettingKind.Choice:
                    string word = row.Choices[v];
                    Copy(word, buf, Width - word.Length);
                    break;
                case SettingKind.Percent:
                    // "70 %": the digits, a space, the sign, ending at the edge.
                    buf[Width - 1] = '%';
                    int at = Width - 3;
                    int n = v * 10;
                    do { buf[at--] = (char)('0' + n % 10); n /= 10; } while (n > 0);
                    break;
            }
            return Width;
        }

        /// <summary>Writes "TITLE n/m": this page's place among the pages sharing its title. Returns the length.</summary>
        public static int Footer(ScreenMenu menu, char[] buf)
        {
            CheckBuffer(buf);
            string title = menu.CurrentPage.Title;
            int place = 0, count = 0;
            for (int p = 0; p < menu.Pages.Count; p++)
            {
                if (!string.Equals(menu.Pages[p].Title, title, StringComparison.Ordinal)) continue;
                count++;
                if (p == menu.Page) place = count;
            }

            int len = Math.Min(Copy(title, buf, 0), Width - 6);   // room for " nn/mm"
            buf[len++] = ' ';
            len = WriteNumber(place, buf, len);
            buf[len++] = '/';
            return WriteNumber(count, buf, len);
        }

        static void CheckBuffer(char[] buf)
        {
            if (buf == null || buf.Length < Width)
                throw new ArgumentException($"the buffer needs {Width} characters", nameof(buf));
        }

        /// <summary>Copies as much of <paramref name="s"/> as fits in the line; returns the end index.</summary>
        static int Copy(string s, char[] buf, int at)
        {
            for (int i = 0; i < s.Length && at < Width; i++) buf[at++] = s[i];
            return at;
        }

        static int WriteNumber(int n, char[] buf, int at)
        {
            int digits = 1;
            for (int d = n; d >= 10; d /= 10) digits++;
            if (at + digits > buf.Length) return at;
            for (int i = digits - 1; i >= 0; i--) { buf[at + i] = (char)('0' + n % 10); n /= 10; }
            return at + digits;
        }
    }
}
