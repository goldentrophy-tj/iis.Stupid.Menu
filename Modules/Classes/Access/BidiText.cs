/*
 * ii's Stupid Menu  Modules/Classes/Access/BidiText.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.Text;

namespace iiMenu.Modules.Classes.Access
{
    /// <summary>Joins Arabic letters and puts mixed text in the order it is drawn, without breaking rich text tags. The main parts of the Unicode bidirectional algorithm.</summary>
    public static class BidiText
    {
        private sealed class Style
        {
            public Style outer;
            public string open, name;
            public int depth;
        }

        private struct Piece
        {
            public string text; // a letter, or a tag that stands for something visible
            public char letter; // 0 for a tag or a letter outside the basic plane
            public Style style;
            public Kind kind;
            public int level;
        }

        private enum Kind { Left, Right, Number, ArabicNumber, Separator, Sign, Neutral }

        private static readonly HashSet<string> wrapping = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "color", "b", "i", "u", "s", "size", "sup", "sub", "alpha", "mark", "font", "font-weight", "cspace", "mspace", "voffset", "align", "indent", "line-indent",
            "line-height", "margin", "margin-left", "margin-right", "link", "a", "style", "gradient", "nobr", "noparse", "rotate", "width", "allcaps", "smallcaps", "lowercase", "uppercase", "strikethrough", "underline"
        };
        private static readonly HashSet<string> standing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "sprite", "space", "pos", "br", "page", "zwsp", "nbsp", "cr" };

        // How many forms each letter from 0621 on has in the block that starts at FE80. 0 is not a letter of it
        private const string FormCounts = "12222424244444222244444444" + "000000" + "4444444224";
        private static readonly Dictionary<char, (char first, int count)> forms = MakeForms();

        private static Dictionary<char, (char, int)> MakeForms()
        {
            Dictionary<char, (char, int)> made = new Dictionary<char, (char, int)>
            {
                ['\u067E'] = ('\uFB56', 4), ['\u0679'] = ('\uFB66', 4), ['\u0686'] = ('\uFB7A', 4), ['\u0688'] = ('\uFB88', 2), ['\u0691'] = ('\uFB8C', 2), ['\u0698'] = ('\uFB8A', 2),
                ['\u06A9'] = ('\uFB8E', 4), ['\u06AF'] = ('\uFB92', 4), ['\u06BE'] = ('\uFBAA', 4), ['\u06CC'] = ('\uFBFC', 4)
            };
            char form = '\uFE80';
            for (int i = 0; i < FormCounts.Length; i++)
            {
                int count = FormCounts[i] - '0';
                if (count == 0)
                    continue;
                made[(char)(0x0621 + i)] = (form, count);
                form = (char)(form + count);
            }
            return made;
        }

        private static bool IsRight(char c) => c >= '\u0590' && c <= '\u08FF' && !IsArabicDigit(c) || c >= '\uFB1D' && c <= '\uFDFF' || c >= '\uFE70' && c <= '\uFEFC';
        private static bool IsArabicDigit(char c) => c >= '\u0660' && c <= '\u0669' || c >= '\u06F0' && c <= '\u06F9' || c == '\u066B' || c == '\u066C';

        // Vowel marks and direction marks. The marks are not needed to read and the game's text can't place them over a letter
        private static bool IsDropped(char c) => c >= '\u0591' && c <= '\u05BD' || c == '\u05BF' || c == '\u05C1' || c == '\u05C2' || c == '\u05C4' || c == '\u05C5' || c == '\u05C7' ||
            c >= '\u0610' && c <= '\u061A' || c >= '\u064B' && c <= '\u065F' || c == '\u0670' || c >= '\u06D6' && c <= '\u06ED' && c != '\u06DD' && c != '\u06DE' && c != '\u06E9' ||
            c == '\u061C' || c == '\u200E' || c == '\u200F' || c >= '\u202A' && c <= '\u202E' || c >= '\u2066' && c <= '\u2069';

        public static bool Contains(string text)
        {
            if (text != null)
                foreach (char c in text)
                    if (c >= '\u0590' && IsRight(c))
                        return true;
            return false;
        }

        private static Kind KindOf(char c)
        {
            if (c >= '0' && c <= '9') return Kind.Number;
            if (IsArabicDigit(c)) return Kind.ArabicNumber;
            if (IsRight(c)) return c == '\u060C' ? Kind.Neutral : Kind.Right;
            if (c == '.' || c == ',' || c == ':' || c == '/' || c == '\u00A0') return Kind.Separator;
            if (c == '+' || c == '-' || c == '%' || c == '$' || c == '#' || c == '\u20AC' || c == '\u00A3' || c == '\u20AA' || c == '\u00B0') return Kind.Sign;
            return char.IsLetter(c) || char.IsSurrogate(c) ? Kind.Left : Kind.Neutral;
        }

        /// <summary>If more letters are read from right to left than the other way.</summary>
        public static bool MostlyRight(string text, bool richText)
        {
            int balance = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (richText && text[i] == '<' && TryTag(text, i, out int end, out _, out _))
                    i = end;
                else if (IsRight(text[i]))
                    balance++;
                else if (char.IsLetter(text[i]))
                    balance--;
            }
            return balance >= 0;
        }

        private static bool TryTag(string text, int start, out int end, out string name, out bool closing)
        {
            (end, name, closing) = (text.IndexOf('>', start), null, false);
            if (end < 0 || end - start > 128 || end - start < 2)
                return false;
            int from = start + 1;
            if (text[from] == '/')
            {
                closing = true;
                from++;
            }
            if (text[from] == '#')
            {
                name = "color";
                return true;
            }
            int to = from;
            while (to < end && (char.IsLetter(text[to]) || text[to] == '-'))
                to++;
            if (to < end && text[to] != '=' && text[to] != ' ')
                return false;
            name = text.Substring(from, to - from);
            return wrapping.Contains(name) || standing.Contains(name) && !closing;
        }

        /// <summary>The text in the order TextMeshPro needs. With right it is for a text with isRightToLeftText on, which draws the first letter on the right, so lines still break where they should.</summary>
        public static string Arrange(string text, bool right, bool richText)
        {
            List<Piece> line = new List<Piece>();
            StringBuilder made = new StringBuilder(text.Length + 32);
            Style style = null, written = null;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (richText && c == '<' && TryTag(text, i, out int end, out string name, out bool closing))
                {
                    string tag = text.Substring(i, end - i + 1);
                    i = end;
                    if (closing)
                        style = Close(style, name);
                    else if (wrapping.Contains(name))
                        style = new Style { outer = style, open = tag, name = name, depth = style == null ? 1 : style.depth + 1 };
                    else if (string.Equals(name, "br", StringComparison.OrdinalIgnoreCase))
                        EndLine(tag);
                    else
                        line.Add(new Piece { text = tag, style = style, kind = Kind.Neutral });
                    continue;
                }
                if (c == '\n' || c == '\r')
                {
                    EndLine(c.ToString());
                    continue;
                }
                if (IsDropped(c))
                    continue;
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    line.Add(new Piece { text = text.Substring(i++, 2), style = style, kind = Kind.Neutral });
                    continue;
                }
                line.Add(new Piece { letter = c, style = style, kind = KindOf(c) });
            }
            EndLine("");
            Switch(made, ref written, null);
            return made.ToString();

            void EndLine(string ending)
            {
                Join(line);
                Order(line, right);
                foreach (Piece piece in line)
                {
                    Switch(made, ref written, piece.style);
                    if (piece.letter != 0)
                        made.Append((piece.level & 1) == 1 ? Mirror(piece.letter) : piece.letter);
                    else
                        made.Append(piece.text);
                }
                line.Clear();
                if (ending.Length == 0)
                    return;
                Switch(made, ref written, style);
                made.Append(ending);
            }
        }

        // Takes away the newest open tag with this name, and keeps what was opened after it
        private static Style Close(Style style, string name)
        {
            if (style == null)
                return null;
            if (string.Equals(style.name, name, StringComparison.OrdinalIgnoreCase))
                return style.outer;
            Style outer = Close(style.outer, name);
            return outer == style.outer ? style : new Style { outer = outer, open = style.open, name = style.name, depth = outer == null ? 1 : outer.depth + 1 };
        }

        private static void Switch(StringBuilder made, ref Style from, Style to)
        {
            if (from == to)
                return;
            Style shared = to;
            while (from != null && (shared == null || from.depth > shared.depth))
            {
                made.Append("</").Append(from.name).Append('>');
                from = from.outer;
            }
            while (shared != null && shared.depth > (from == null ? 0 : from.depth))
                shared = shared.outer;
            while (from != shared)
            {
                made.Append("</").Append(from.name).Append('>');
                (from, shared) = (from.outer, shared.outer);
            }
            Open(made, shared, to);
            from = to;
        }

        private static void Open(StringBuilder made, Style shared, Style to)
        {
            if (to == shared || to == null)
                return;
            Open(made, shared, to.outer);
            made.Append(to.open);
        }

        private static bool JoinsNext(char c) => c == '\u0640' || c == '\u200D' || forms.TryGetValue(c, out (char first, int count) form) && form.count == 4;
        private static bool JoinsBefore(char c) => c == '\u0640' || c == '\u200D' || forms.TryGetValue(c, out (char first, int count) form) && form.count > 1;

        private static void Join(List<Piece> line)
        {
            bool before = false;
            int kept = 0;
            for (int i = 0; i < line.Count; i++)
            {
                Piece piece = line[i];
                char c = piece.letter;
                if (c == '\u200C' || c == '\u200D')
                {
                    before = c == '\u200D';
                    continue;
                }
                bool joinsNext = JoinsNext(c), fromBefore = before && JoinsBefore(c);
                char next = i + 1 < line.Count ? line[i + 1].letter : '\0';
                before = joinsNext;
                if (c == '\u0644' && (next == '\u0622' || next == '\u0623' || next == '\u0625' || next == '\u0627'))
                {
                    piece.letter = (char)((next == '\u0622' ? 0xFEF5 : next == '\u0623' ? 0xFEF7 : next == '\u0625' ? 0xFEF9 : 0xFEFB) + (fromBefore ? 1 : 0));
                    before = false;
                    i++;
                }
                else if (forms.TryGetValue(c, out (char first, int count) form))
                    piece.letter = (char)(form.first + (fromBefore ? 1 : 0) + (joinsNext && JoinsBefore(next) ? 2 : 0));
                line[kept++] = piece;
            }
            line.RemoveRange(kept, line.Count - kept);
        }

        private static void Order(List<Piece> line, bool right)
        {
            int count = line.Count;
            if (count == 0)
                return;
            bool any = false;
            for (int i = 0; i < count && !any; i++)
                any = line[i].kind == Kind.Right || line[i].kind == Kind.ArabicNumber;
            // A line without such letters in a text that runs from the right is only turned around, so it reads as before
            if (!any)
            {
                if (right)
                    line.Reverse();
                return;
            }

            Kind[] kinds = new Kind[count];
            bool arabic = false;
            for (int i = 0; i < count; i++)
            {
                kinds[i] = line[i].kind;
                if (kinds[i] == Kind.Left || kinds[i] == Kind.Right)
                    arabic = kinds[i] == Kind.Right && line[i].letter >= '\u0600' && (line[i].letter < '\uFB1D' || line[i].letter > '\uFB4F');
                else if (kinds[i] == Kind.Number && arabic)
                    kinds[i] = Kind.ArabicNumber;
            }
            for (int i = 1; i + 1 < count; i++)
                if (kinds[i - 1] == kinds[i + 1] && (kinds[i] == Kind.Separator && (kinds[i - 1] == Kind.Number || kinds[i - 1] == Kind.ArabicNumber) ||
                    kinds[i - 1] == Kind.Number && (line[i].letter == '-' || line[i].letter == '+')))
                    kinds[i] = kinds[i - 1];
            // Signs like % belong to a European number, a plus or minus is on its own
            bool Belongs(int i) => kinds[i] == Kind.Sign && line[i].letter != '-' && line[i].letter != '+';
            for (int i = 1; i < count; i++)
                if (Belongs(i) && kinds[i - 1] == Kind.Number)
                    kinds[i] = Kind.Number;
            for (int i = count - 2; i >= 0; i--)
                if (Belongs(i) && kinds[i + 1] == Kind.Number)
                    kinds[i] = Kind.Number;
            Kind strong = right ? Kind.Right : Kind.Left;
            for (int i = 0; i < count; i++)
            {
                if (kinds[i] == Kind.Left || kinds[i] == Kind.Right)
                    strong = kinds[i];
                else if (kinds[i] == Kind.Number && strong == Kind.Left)
                    kinds[i] = Kind.Left;
                else if (kinds[i] == Kind.Separator || kinds[i] == Kind.Sign)
                    kinds[i] = Kind.Neutral;
            }

            SettleBrackets(line, kinds, right ? Kind.Right : Kind.Left);

            Kind Side(int i) => i < 0 || i >= count ? right ? Kind.Right : Kind.Left : kinds[i] == Kind.Left ? Kind.Left : Kind.Right;
            for (int i = 0; i < count; i++)
            {
                if (kinds[i] != Kind.Neutral)
                    continue;
                int end = i;
                while (end < count && kinds[end] == Kind.Neutral)
                    end++;
                Kind side = Side(i - 1) == Side(end) ? Side(end) : Side(-1);
                for (; i < end; i++)
                    kinds[i] = side;
                i--;
            }

            int highest = 0;
            for (int i = 0; i < count; i++)
            {
                Piece piece = line[i];
                piece.level = kinds[i] == Kind.Right ? 1 : kinds[i] == Kind.Left ? right ? 2 : 0 : 2;
                highest = Math.Max(highest, piece.level);
                line[i] = piece;
            }
            for (int level = highest; level > 0; level--)
                for (int i = 0; i < count; i++)
                {
                    int end = i;
                    while (end < count && line[end].level >= level)
                        end++;
                    if (end > i)
                    {
                        line.Reverse(i, end - i);
                        i = end;
                    }
                }
            // Drawn from the right the first letter is the last of the usual order
            if (right)
                line.Reverse();
        }

        // Both brackets of a pair go the way of what is between them
        private static void SettleBrackets(List<Piece> line, Kind[] kinds, Kind main)
        {
            List<(int open, int close)> pairs = null;
            List<int> open = null;
            for (int i = 0; i < kinds.Length; i++)
            {
                char c = line[i].letter;
                if (kinds[i] != Kind.Neutral)
                    continue;
                if (c == '(' || c == '[' || c == '{')
                    (open ??= new List<int>()).Add(i);
                else if (c == ')' || c == ']' || c == '}')
                {
                    int found = open == null ? -1 : open.FindLastIndex(start => Mirror(line[start].letter) == c);
                    if (found < 0)
                        continue;
                    (pairs ??= new List<(int, int)>()).Add((open[found], i));
                    open.RemoveRange(found, open.Count - found);
                }
            }
            if (pairs == null)
                return;

            pairs.Sort((a, b) => a.open.CompareTo(b.open));
            Kind Strong(int i) => kinds[i] == Kind.Neutral || kinds[i] == Kind.Left ? kinds[i] : Kind.Right;
            foreach ((int start, int close) in pairs)
            {
                bool same = false, other = false;
                for (int i = start + 1; i < close && !same; i++)
                {
                    same = Strong(i) == main;
                    other |= Strong(i) != Kind.Neutral;
                }
                if (!same && !other)
                    continue;
                Kind side = main;
                if (!same)
                {
                    int before = start - 1;
                    while (before >= 0 && Strong(before) == Kind.Neutral)
                        before--;
                    if (before >= 0)
                        side = Strong(before);
                }
                kinds[start] = kinds[close] = side;
            }
        }

        private static char Mirror(char c) => c switch
        {
            '(' => ')',
            ')' => '(',
            '[' => ']',
            ']' => '[',
            '{' => '}',
            '}' => '{',
            '\u00AB' => '\u00BB',
            '\u00BB' => '\u00AB',
            _ => c
        };
    }
}
