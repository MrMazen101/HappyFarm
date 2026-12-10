using System.Collections.Generic;
using System.Text;

namespace HappyFarm
{
    /// <summary>
    /// Minimal Arabic shaper for legacy UI Text (which has no RTL / contextual-form support).
    /// Converts Arabic letters to their presentation forms (isolated / final / initial / medial),
    /// applies the Lam-Alef ligature and reverses each Arabic run so it reads right-to-left.
    /// Latin text around the Arabic run is left untouched.
    /// </summary>
    public static class ArabicText
    {
        // letter -> (isolated form, number of forms: 2 = joins only to the previous letter, 4 = joins both ways, 1 = never joins)
        private static readonly Dictionary<char, (char iso, int forms)> Table = new Dictionary<char, (char, int)>
        {
            {'ء', ('ﺀ', 1)}, {'آ', ('ﺁ', 2)}, {'أ', ('ﺃ', 2)}, {'ؤ', ('ﺅ', 2)},
            {'إ', ('ﺇ', 2)}, {'ئ', ('ﺉ', 4)}, {'ا', ('ﺍ', 2)}, {'ب', ('ﺏ', 4)},
            {'ة', ('ﺓ', 2)}, {'ت', ('ﺕ', 4)}, {'ث', ('ﺙ', 4)}, {'ج', ('ﺝ', 4)},
            {'ح', ('ﺡ', 4)}, {'خ', ('ﺥ', 4)}, {'د', ('ﺩ', 2)}, {'ذ', ('ﺫ', 2)},
            {'ر', ('ﺭ', 2)}, {'ز', ('ﺯ', 2)}, {'س', ('ﺱ', 4)}, {'ش', ('ﺵ', 4)},
            {'ص', ('ﺹ', 4)}, {'ض', ('ﺽ', 4)}, {'ط', ('ﻁ', 4)}, {'ظ', ('ﻅ', 4)},
            {'ع', ('ﻉ', 4)}, {'غ', ('ﻍ', 4)}, {'ف', ('ﻑ', 4)}, {'ق', ('ﻕ', 4)},
            {'ك', ('ﻙ', 4)}, {'ل', ('ﻝ', 4)}, {'م', ('ﻡ', 4)}, {'ن', ('ﻥ', 4)},
            {'ه', ('ﻩ', 4)}, {'و', ('ﻭ', 2)}, {'ى', ('ﻯ', 2)}, {'ي', ('ﻱ', 4)},
        };

        // Lam + (alef variant) -> isolated ligature (final form = +1)
        private static readonly Dictionary<char, char> LamAlef = new Dictionary<char, char>
        {
            {'آ', 'ﻵ'}, {'أ', 'ﻷ'}, {'إ', 'ﻹ'}, {'ا', 'ﻻ'},
        };

        private static bool IsArabic(char c) => c >= '؀' && c <= 'ۿ';
        private static bool JoinsNext(char c) => Table.TryGetValue(c, out var t) && t.forms == 4;
        private static bool Joins(char c) => Table.TryGetValue(c, out var t) && t.forms > 1;

        /// <summary>Returns a string that displays correctly in legacy UI Text.</summary>
        public static string Fix(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            bool any = false;
            foreach (var ch in s) if (IsArabic(ch)) { any = true; break; }
            if (!any) return s;

            var outSb = new StringBuilder(s.Length);
            int i = 0;
            while (i < s.Length)
            {
                if (!IsArabic(s[i])) { outSb.Append(s[i]); i++; continue; }
                // an Arabic run: Arabic letters plus spaces between them, plus trailing ! ? . ،
                int start = i, end = i;
                while (end < s.Length && (IsArabic(s[end]) || (s[end] == ' ' && end + 1 < s.Length && IsArabic(s[end + 1])))) end++;
                int punctEnd = end;
                while (punctEnd < s.Length && "!?.؟،".IndexOf(s[punctEnd]) >= 0) punctEnd++;
                string run = s.Substring(start, end - start);
                string punct = s.Substring(end, punctEnd - end);
                string shaped = Shape(run);
                var rev = new StringBuilder(shaped.Length + punct.Length);
                // trailing punctuation of an RTL run is displayed on its left
                for (int p = punct.Length - 1; p >= 0; p--) rev.Append(punct[p] == '?' ? '؟' : punct[p]);
                for (int k = shaped.Length - 1; k >= 0; k--) rev.Append(shaped[k]);
                outSb.Append(rev);
                i = punctEnd;
            }
            return outSb.ToString();
        }

        private static string Shape(string run)
        {
            var sb = new StringBuilder(run.Length);
            for (int i = 0; i < run.Length; i++)
            {
                char c = run[i];
                if (!Table.TryGetValue(c, out var info)) { sb.Append(c); continue; }
                char prev = i > 0 ? run[i - 1] : '\0';
                bool joinPrev = JoinsNext(prev);

                // Lam-Alef ligature
                if (c == 'ل' && i + 1 < run.Length && LamAlef.TryGetValue(run[i + 1], out var lig))
                {
                    sb.Append(joinPrev ? (char)(lig + 1) : lig);
                    i++;
                    continue;
                }

                char next = i + 1 < run.Length ? run[i + 1] : '\0';
                bool joinNext = info.forms == 4 && Joins(next);
                int form; // 0 iso, 1 final, 2 initial, 3 medial
                if (info.forms == 1) form = 0;
                else if (joinPrev && joinNext) form = 3;
                else if (joinPrev) form = 1;
                else if (joinNext) form = 2;
                else form = 0;
                sb.Append((char)(info.iso + form));
            }
            return sb.ToString();
        }
    }
}
