using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// The settings screen's text, written into a caller's char buffer so a redraw makes no garbage.
    /// A terminal look (owner, 2026-12-05): a row line is <see cref="Width"/> characters, the pick marker
    /// ('>' or ' '), a space, the label, dot leaders, and the value in brackets at the right edge
    /// ("  SWAY ........... [70 %]"). Where the gap is under three characters (CHECKLIST [CREW ASSIST])
    /// it is spaces. An action row shows no value and no leaders.
    /// The title bar is the page's title and its place among the pages of that title
    /// ("== SETTINGS ==  PG 2/3"), unpadded; the screen centres it.
    /// Stowed (design 12.2), a standby page: the unit's name in the title bar ("== SETTINGS =="), and
    /// PULL TO OPEN on the middle row; the other rows blank.
    /// The cursor (Task 12, owner 2026-12-06): the picked row's marker cell, where it blinks over the '>';
    /// on standby, one space after PULL TO OPEN, the words and the cursor centred together.
    /// </summary>
    public static class ScreenText
    {
        public const int Width = 26;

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

            int labelEnd = Math.Min(2 + row.Label.Length, Width);
            int v = menu.Model.Get(row.Id);
            int open;   // where the value's '[' lands
            switch (row.Kind)
            {
                case SettingKind.Choice:
                    string word = row.Choices[v];
                    open = Width - 2 - word.Length;
                    Copy(word, buf, open + 1);
                    break;
                case SettingKind.Percent:
                    // "[70 %]": the digits, a space, the sign, the bracket at the edge.
                    buf[Width - 2] = '%';
                    int at = Width - 4;
                    int n = v * 10;
                    do { buf[at--] = (char)('0' + n % 10); n /= 10; } while (n > 0);
                    open = at;
                    break;
                default:
                    return Width;   // an action: the label alone
            }
            buf[open] = '[';
            buf[Width - 1] = ']';
            // Leaders with a space either side, when the gap has room for " . ".
            if (open - labelEnd >= 3)
                for (int i = labelEnd + 1; i < open - 1; i++) buf[i] = '.';
            return Width;
        }

        /// <summary>Writes "== TITLE ==  PG n/m": this page's place among the pages sharing its title. Returns the length.</summary>
        public static int Title(ScreenMenu menu, char[] buf)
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

            const string Open = "== ", Close = " ==  PG ";
            int len = Copy(Open, buf, 0);
            len = Math.Min(Copy(title, buf, len), Width - Close.Length - 5);   // room for "nn/mm"
            len = Copy(Close, buf, len);
            len = WriteNumber(place, buf, len);
            buf[len++] = '/';
            return WriteNumber(count, buf, len);
        }

        /// <summary>The standby page's one line.</summary>
        public const string PullToOpen = "PULL TO OPEN";

        /// <summary>The row it is on: the middle of five.</summary>
        public const int StandbyRow = 2;

        /// <summary>Writes the standby page's line for row <paramref name="line"/>: <see cref="PullToOpen"/>
        /// on <see cref="StandbyRow"/>, centred with its cursor (returns <see cref="Width"/>), else 0 (blank,
        /// nothing written).</summary>
        public static int Standby(int line, char[] buf)
        {
            CheckBuffer(buf);
            if (line != StandbyRow) return 0;
            for (int i = 0; i < Width; i++) buf[i] = ' ';
            Copy(PullToOpen, buf, StandbyStart);
            return Width;
        }

        /// <summary>Writes the standby title bar, "== NAME ==" (a long name cut to keep the closing bar),
        /// unpadded. Returns the length.</summary>
        public static int StandbyTitle(string name, char[] buf)
        {
            CheckBuffer(buf);
            const string Open = "== ", Close = " ==";
            int len = Copy(Open, buf, 0);
            len = Math.Min(Copy(name ?? string.Empty, buf, len), Width - Close.Length);
            return Copy(Close, buf, len);
        }

        /// <summary>Where the standby page's cursor sits on <see cref="StandbyRow"/>: one space after the words.</summary>
        public const int StandbyCursorCol = StandbyStart + 12 + 1;   // 12 = PullToOpen.Length

        // The words, a space and the cursor, centred in the line.
        const int StandbyStart = (Width - (12 + 2)) / 2;

        /// <summary>The cursor's cell: on standby, after PULL TO OPEN; else the picked row's marker (column
        /// 0). False, and -1s, with nothing picked.</summary>
        public static bool CursorCell(ScreenMenu menu, bool standby, out int row, out int col)
        {
            if (standby)
            {
                row = StandbyRow;
                col = StandbyCursorCol;
                return true;
            }
            int picked = menu != null ? menu.Picked : -1;
            if (picked < 0 || picked >= menu.CurrentPage.Rows.Length)
            {
                row = col = -1;
                return false;
            }
            row = picked;
            col = 0;
            return true;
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
