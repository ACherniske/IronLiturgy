using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IronLiturgy.Core
{
    /// <summary>How a load went. The model always ends up usable; anything but Ok/Missing is worth one warning.</summary>
    public enum LoadResult { Ok, Missing, Broken, OlderVersion, Partial }

    /// <summary>
    /// settings.json (Part B, Task 1): a flat object of <c>"key": value</c> pairs, choices as their screen
    /// words, percents as 0–100, plus <c>"version"</c>. Written by hand (a fixed set of keys) and read
    /// tolerantly: a missing or broken file gives the defaults; a bad or missing value gives that row's
    /// default (or the nearest legal value) and keeps the good ones; unknown keys are ignored.
    /// Loading uses <see cref="SettingsModel.Set"/>, so it raises no change events.
    /// </summary>
    public static class SettingsFile
    {
        public const int Version = 1;

        public static string Write(SettingsModel m)
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"version\": ").Append(Version);
            foreach (var row in m.Rows)
            {
                if (!row.Persisted) continue;
                sb.Append(",\n  \"").Append(row.Key).Append("\": ");
                int v = m.Get(row.Id);
                if (row.Kind == SettingKind.Choice) sb.Append('"').Append(row.Choices[v]).Append('"');
                else sb.Append((v * 10).ToString(CultureInfo.InvariantCulture));
            }
            sb.Append("\n}\n");
            return sb.ToString();
        }

        public static LoadResult Read(string json, SettingsModel m)
        {
            m.SetDefaults();
            if (string.IsNullOrWhiteSpace(json)) return LoadResult.Missing;

            Dictionary<string, object> pairs;
            if (!TryParse(json, out pairs)) return LoadResult.Broken;

            bool partial = false;
            foreach (var row in m.Rows)
            {
                if (!row.Persisted) continue;
                object raw;
                if (!pairs.TryGetValue(row.Key, out raw)) { partial = true; continue; }
                if (row.Kind == SettingKind.Choice)
                {
                    int index = raw is string word ? Array.IndexOf(row.Choices, word) : -1;
                    if (index < 0) partial = true;
                    else m.Set(row.Id, index);
                }
                else if (raw is double number && !double.IsNaN(number) && !double.IsInfinity(number))
                {
                    if (number < 0 || number > 100) partial = true;
                    double clamped = Math.Max(0, Math.Min(100, number));
                    m.Set(row.Id, (int)Math.Floor(clamped / 10.0 + 0.5));
                }
                else partial = true;
            }

            object version;
            if (!pairs.TryGetValue("version", out version) || !(version is double ver) || ver < Version)
                return LoadResult.OlderVersion;
            if (ver > Version) partial = true;
            return partial ? LoadResult.Partial : LoadResult.Ok;
        }

        // ---- a small parser for one flat JSON object: string keys, string / number / other values ----

        static bool TryParse(string s, out Dictionary<string, object> pairs)
        {
            pairs = new Dictionary<string, object>();
            int i = 0;
            Skip(s, ref i);
            if (i >= s.Length || s[i] != '{') return false;
            i++;
            Skip(s, ref i);
            if (i < s.Length && s[i] == '}') return End(s, i + 1);
            while (true)
            {
                Skip(s, ref i);
                string key;
                if (!TryString(s, ref i, out key)) return false;
                Skip(s, ref i);
                if (i >= s.Length || s[i] != ':') return false;
                i++;
                Skip(s, ref i);
                // A value this reader can't take (an object, an array, "70%", "70 %") is skipped alone and
                // kept as Unreadable, so its row takes the default and the good rows are kept.
                int valueStart = i;
                object value;
                bool read = TryValue(s, ref i, out value);
                if (read) Skip(s, ref i);
                if (!read || i >= s.Length || (s[i] != ',' && s[i] != '}'))
                {
                    i = valueStart;
                    if (!SkipValue(s, ref i)) return false;
                    value = Unreadable;
                }
                pairs[key] = value;
                if (s[i] == ',')
                {
                    i++;
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == '}') return End(s, i + 1);   // a trailing comma
                    continue;
                }
                return End(s, i + 1);   // s[i] is '}'
            }
        }

        /// <summary>The marker for a value that was there but couldn't be read.</summary>
        static readonly object Unreadable = new object();

        /// <summary>Moves past one value of any shape to the next top-level ',' or '}' (left at i). False if
        /// the brackets don't close or the file ends first.</summary>
        static bool SkipValue(string s, ref int i)
        {
            int depth = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '"')
                {
                    string ignored;
                    if (!TryString(s, ref i, out ignored)) return false;
                    continue;
                }
                if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']')
                {
                    if (depth == 0) return c == '}';
                    depth--;
                }
                else if (c == ',' && depth == 0) return true;
                i++;
            }
            return false;
        }

        static bool End(string s, int i)
        {
            Skip(s, ref i);
            return i == s.Length;
        }

        static void Skip(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static bool TryString(string s, ref int i, out string value)
        {
            value = null;
            if (i >= s.Length || s[i] != '"') return false;
            var sb = new StringBuilder();
            for (i++; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"') { i++; value = sb.ToString(); return true; }
                if (c == '\\')
                {
                    if (++i >= s.Length) return false;
                    c = s[i];
                }
                sb.Append(c);
            }
            return false;
        }

        // A string, a number (as double), or a bare word (true / false / null, kept as a marker).
        static bool TryValue(string s, ref int i, out object value)
        {
            value = null;
            if (i >= s.Length) return false;
            if (s[i] == '"')
            {
                string str;
                bool ok = TryString(s, ref i, out str);
                value = str;
                return ok;
            }
            int start = i;
            while (i < s.Length && s[i] != ',' && s[i] != '}' && !char.IsWhiteSpace(s[i])) i++;
            string token = s.Substring(start, i - start);
            if (token.Length == 0) return false;
            double number;
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) { value = number; return true; }
            if (token == "true" || token == "false" || token == "null") { value = token; return true; }
            return false;
        }
    }
}
