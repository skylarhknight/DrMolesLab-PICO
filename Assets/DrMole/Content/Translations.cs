using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DrMole.Content
{
    // Interface languages besides English. Code and content keep their English text; a language is a table of
    // { en, translation } pairs keyed by that English text, split into an interface file and a content file:
    // Resources/DrMoleContent/Translations/{language}-interface.json and {language}-content.json.
    // A key may hold placeholders: {0} matches any text without tags (looked up in turn, so a compound name inside
    // a sentence is translated too), {0:n} matches only a number, {0:s} is shown as typed (a search query) and
    // {0:t} matches only a single word that has its own entry (an element name or a prefix, for built names such
    // as "di{0:t}" in "dinitrogen"). The translation uses each placeholder once, without the kind.
    [Serializable]
    public sealed class TranslationEntry
    {
        public string en;
        public string translation;
    }

    [Serializable]
    sealed class TranslationFile
    {
        public string language;
        public TranslationEntry[] entries;
    }

    public static class TranslationTable
    {
        public const string Folder = "DrMoleContent/Translations/";
        public static readonly string[] Parts = { "interface", "content" };
        static readonly Regex Placeholder = new Regex(@"\{(\d+)(:[nst])?\}", RegexOptions.CultureInvariant);

        public static string ResourcePath(string language, string part) => Folder + language + "-" + part;

        // Every part of a language, merged. A missing or malformed file is a ContentException.
        public static List<TranslationEntry> LoadBundled(string language)
        {
            var all = new List<TranslationEntry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var part in Parts)
            {
                var path = ResourcePath(language, part);
                var asset = Resources.Load<TextAsset>(path);
                if (asset == null) throw new ContentException($"Missing translation resource '{path}'.");
                foreach (var entry in Parse(asset.text, language, path))
                {
                    if (!seen.Add(entry.en)) throw new ContentException($"{path}: '{entry.en}' is also translated in another part.");
                    all.Add(entry);
                }
            }
            return all;
        }

        public static List<TranslationEntry> Parse(string json, string language, string source = "translation")
        {
            TranslationFile file;
            try { file = JsonUtility.FromJson<TranslationFile>(json); }
            catch (Exception e) { throw new ContentException($"{source}: not valid JSON ({e.Message})."); }
            if (file == null || file.entries == null) throw new ContentException($"{source}: no entries.");
            if (file.language != language) throw new ContentException($"{source}: language '{file.language}', expected '{language}'.");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<TranslationEntry>(file.entries.Length);
            foreach (var e in file.entries)
            {
                if (e == null || string.IsNullOrEmpty(e.en) || string.IsNullOrEmpty(e.translation))
                    throw new ContentException($"{source}: an entry has no English or no translation.");
                if (!seen.Add(e.en)) throw new ContentException($"{source}: '{e.en}' is translated twice.");
                CheckPlaceholders(e, source);
                list.Add(e);
            }
            return list;
        }

        static void CheckPlaceholders(TranslationEntry e, string source)
        {
            var keys = new List<int>();
            foreach (Match m in Placeholder.Matches(e.en))
            {
                int index = int.Parse(m.Groups[1].Value);
                if (keys.Contains(index)) throw new ContentException($"{source}: '{e.en}' repeats {{{index}}}.");
                keys.Add(index);
            }
            for (int i = 0; i < keys.Count; i++)
                if (!keys.Contains(i)) throw new ContentException($"{source}: '{e.en}' skips {{{i}}}.");
            if (keys.Count > 0 && Placeholder.Replace(e.en, "").Trim().Length == 0)
                throw new ContentException($"{source}: '{e.en}' has no text besides placeholders.");
            var used = new List<int>();
            foreach (Match m in Placeholder.Matches(e.translation))
            {
                if (m.Groups[2].Success) throw new ContentException($"{source}: the translation of '{e.en}' gives a placeholder a kind; only the English key does.");
                used.Add(int.Parse(m.Groups[1].Value));
            }
            used.Sort();
            keys.Sort();
            if (string.Join(",", used) != string.Join(",", keys))
                throw new ContentException($"{source}: the translation of '{e.en}' must use each of its placeholders once.");
        }

        internal static MatchCollection Placeholders(string text) => Placeholder.Matches(text);
    }

    // Translates label text with a table. Whole text first, then each line, then the runs between rich-text tags
    // and " · " separators, then the longest known runs of sentences; anything unknown stays English. Element
    // symbols and formulas are never translated. Results are cached, so a label that re-renders costs a lookup.
    public sealed class Translator
    {
        const int MaxDepth = 3;
        const int CacheLimit = 4096;
        const string Separator = " · ";
        // Placeholder text never spans a tag, a line or a sentence end; longer text is split into sentences instead.
        const string AnyText = @"(?:(?![.!?][""')]?\s)[^<>\n])+?";
        const string Number = @"[-+−]?\d+(?:[.,]\d+)*";

        // The 118 element symbols, which some labels show alone ("No", "In", "As", "At" are not English here).
        public static readonly string[] ElementSymbols =
        {
            "H", "He", "Li", "Be", "B", "C", "N", "O", "F", "Ne", "Na", "Mg", "Al", "Si", "P", "S", "Cl", "Ar", "K", "Ca",
            "Sc", "Ti", "V", "Cr", "Mn", "Fe", "Co", "Ni", "Cu", "Zn", "Ga", "Ge", "As", "Se", "Br", "Kr", "Rb", "Sr", "Y",
            "Zr", "Nb", "Mo", "Tc", "Ru", "Rh", "Pd", "Ag", "Cd", "In", "Sn", "Sb", "Te", "I", "Xe", "Cs", "Ba", "La", "Ce",
            "Pr", "Nd", "Pm", "Sm", "Eu", "Gd", "Tb", "Dy", "Ho", "Er", "Tm", "Yb", "Lu", "Hf", "Ta", "W", "Re", "Os", "Ir",
            "Pt", "Au", "Hg", "Tl", "Pb", "Bi", "Po", "At", "Rn", "Fr", "Ra", "Ac", "Th", "Pa", "U", "Np", "Pu", "Am", "Cm",
            "Bk", "Cf", "Es", "Fm", "Md", "No", "Lr", "Rf", "Db", "Sg", "Bh", "Hs", "Mt", "Ds", "Rg", "Cn", "Nh", "Fl", "Mc",
            "Lv", "Ts", "Og",
        };

        // Lines split at layout tags (<b>, <size>, <color>...); <sub> and <sup> stay inside the text they format
        // ("H<sub>2</sub>O", "Na<sup>+</sup>"), and split it only when nothing else matched.
        static readonly Regex Tag = new Regex(@"<(?!/?su[bp]>)[^<>\n]*>", RegexOptions.CultureInvariant);
        static readonly Regex Inline = new Regex(@"</?su[bp]>", RegexOptions.CultureInvariant);
        static readonly Regex SentenceEnd = new Regex(@"(?<!\bDr\.)(?<!\be\.g\.)(?<!\bi\.e\.)(?<!\best\.)(?<!\bref\.)(?<!\bvs\.)(?<=[.!?][""')]?)\s+",
            RegexOptions.CultureInvariant);
        static readonly Regex Formula = new Regex(@"^(?:[A-Z][a-z]?\d*|[()\[\]·])+[+\-−]?$", RegexOptions.CultureInvariant);

        sealed class Pattern
        {
            public Regex Regex;
            public string Anchor;
            public int LiteralLength;
            public char[] Kinds; // ' ' text, 'n' number, 's' as typed, 't' a word with its own entry
            public string Translation;
        }

        readonly Dictionary<string, string> _exact = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> _folded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly List<Pattern> _patterns = new List<Pattern>();
        readonly HashSet<string> _keep = new HashSet<string>(ElementSymbols, StringComparer.Ordinal);
        readonly Dictionary<string, string> _cache = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

        public string Language { get; }

        // Text the table did not cover (each once), for development logs.
        public event Action<string> Missing;

        public int Count => _exact.Count + _patterns.Count;

        public Translator(string language, IEnumerable<TranslationEntry> entries)
        {
            Language = language;
            var templates = new List<TranslationEntry>();
            var words = new List<string>();
            foreach (var e in entries)
            {
                if (TranslationTable.Placeholders(e.en).Count > 0)
                {
                    templates.Add(e);
                    continue;
                }
                _exact[e.en] = e.translation;
                if (!_folded.ContainsKey(e.en)) _folded[e.en] = e.translation;
                if (Word.IsMatch(e.en)) words.Add(Regex.Escape(e.en));
            }
            // Longest first, so "tetra" is not read as "tetr" + "a".
            words.Sort((a, b) => b.Length != a.Length ? b.Length.CompareTo(a.Length) : string.CompareOrdinal(a, b));
            string term = words.Count > 0 ? "(?i:" + string.Join("|", words) + ")" : "(?!)";
            foreach (var e in templates) _patterns.Add(Compile(e, TranslationTable.Placeholders(e.en), term));
            _patterns.Sort((a, b) => b.LiteralLength != a.LiteralLength
                ? b.LiteralLength.CompareTo(a.LiteralLength)
                : a.Kinds.Length.CompareTo(b.Kinds.Length));
        }

        static readonly Regex Word = new Regex(@"^[A-Za-z]+$", RegexOptions.CultureInvariant);

        static Pattern Compile(TranslationEntry e, MatchCollection matches, string term)
        {
            var regex = new StringBuilder("^");
            var kinds = new char[matches.Count];
            string anchor = "";
            int literal = 0, at = 0;
            void Literal(string text)
            {
                regex.Append(Regex.Escape(text));
                literal += text.Length;
                if (text.Length > anchor.Length) anchor = text;
            }
            foreach (Match m in matches)
            {
                Literal(e.en.Substring(at, m.Index - at));
                int index = int.Parse(m.Groups[1].Value);
                kinds[index] = m.Groups[2].Success ? m.Groups[2].Value[1] : ' ';
                regex.Append("(?<a").Append(index).Append('>')
                    .Append(kinds[index] == 'n' ? Number : kinds[index] == 't' ? term : AnyText).Append(')');
                at = m.Index + m.Length;
            }
            Literal(e.en.Substring(at));
            regex.Append('$');
            return new Pattern
            {
                Regex = new Regex(regex.ToString(), RegexOptions.CultureInvariant),
                Anchor = anchor,
                LiteralLength = literal,
                Kinds = kinds,
                Translation = e.translation,
            };
        }

        public string Translate(string text)
        {
            if (string.IsNullOrEmpty(text) || !HasLetter(text)) return text;
            if (_cache.TryGetValue(text, out var hit)) return hit;
            var result = Block(text, 0);
            if (_cache.Count >= CacheLimit) _cache.Clear();
            _cache[text] = result;
            return result;
        }

        // True when the table has this exact text (no placeholders, no splitting).
        public bool Has(string english) => english != null && _exact.ContainsKey(english);

        // Every translated text, exact and pattern (to prepare a font's glyphs).
        public IEnumerable<string> AllTranslations()
        {
            foreach (var text in _exact.Values) yield return text;
            foreach (var p in _patterns) yield return p.Translation;
        }

        string Block(string text, int depth)
        {
            if (Unit(text, depth, out var whole)) return whole;
            if (text.IndexOf('\n') < 0) return Line(text, depth);
            var lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = Line(lines[i], depth);
            return string.Join("\n", lines);
        }

        string Line(string line, int depth)
        {
            if (!HasLetter(line)) return line;
            if (Unit(line, depth, out var whole)) return whole;
            var tags = Tag.Matches(line);
            if (tags.Count == 0) return Run(line, depth);
            var text = new StringBuilder(line.Length * 2);
            char last = '\0';
            void Append(string run)
            {
                var translated = Run(run, depth);
                // "<b>H</b> 氢" keeps its space after Latin text; "<b>连接：</b>拿住" drops it after Chinese.
                if (run.Length > 0 && run[0] == ' ' && translated.Length > 0 && translated[0] != ' '
                    && last < 128 && char.IsLetterOrDigit(last))
                    text.Append(' ');
                text.Append(translated);
                var visible = translated.TrimEnd();
                if (visible.Length > 0) last = visible[visible.Length - 1];
            }
            int at = 0;
            foreach (Match tag in tags)
            {
                Append(line.Substring(at, tag.Index - at));
                text.Append(tag.Value);
                at = tag.Index + tag.Length;
            }
            Append(line.Substring(at));
            return text.ToString();
        }

        string Run(string run, int depth)
        {
            if (!HasLetter(run)) return run;
            if (Unit(run, depth, out var whole)) return whole;
            if (run.Contains(Separator))
            {
                var parts = run.Split(new[] { Separator }, StringSplitOptions.None);
                for (int i = 0; i < parts.Length; i++) parts[i] = Run(parts[i], depth);
                return string.Join(Separator, parts);
            }
            if (!Inline.IsMatch(run)) return Sentences(run, depth, true, out _);
            var sentences = Sentences(run, depth, false, out int found);
            return found > 0 ? sentences : SplitInline(run, depth);
        }

        // Last resort for text with <sub>/<sup>: each piece between them on its own.
        string SplitInline(string run, int depth)
        {
            var text = new StringBuilder(run.Length * 2);
            int at = 0;
            foreach (Match tag in Inline.Matches(run))
            {
                text.Append(Run(run.Substring(at, tag.Index - at), depth));
                text.Append(tag.Value);
                at = tag.Index + tag.Length;
            }
            text.Append(Run(run.Substring(at), depth));
            return text.ToString();
        }

        // Greedy: from each sentence, the longest run of whole sentences the table knows.
        string Sentences(string run, int depth, bool report, out int found)
        {
            found = 0;
            int start = 0, end = run.Length;
            while (start < end && char.IsWhiteSpace(run[start])) start++;
            while (end > start && char.IsWhiteSpace(run[end - 1])) end--;
            var core = run.Substring(start, end - start);
            var bounds = new List<int> { 0 };
            foreach (Match m in SentenceEnd.Matches(core))
            {
                bounds.Add(m.Index);
                bounds.Add(m.Index + m.Length);
            }
            bounds.Add(core.Length);
            int count = bounds.Count / 2;
            if (count <= 1)
            {
                if (report) Report(core);
                return run;
            }
            var pieces = new List<(string text, bool translated)>();
            for (int i = 0; i < count;)
            {
                bool matched = false;
                for (int j = count - 1; j >= i; j--)
                {
                    int from = bounds[i * 2], to = bounds[j * 2 + 1];
                    if (i == 0 && j == count - 1) continue; // the whole run was already tried
                    if (!Unit(core.Substring(from, to - from), depth, out var translated)) continue;
                    pieces.Add((translated, true));
                    i = j + 1;
                    matched = true;
                    found++;
                    break;
                }
                if (matched) continue;
                var sentence = core.Substring(bounds[i * 2], bounds[i * 2 + 1] - bounds[i * 2]);
                if (Inline.IsMatch(sentence))
                {
                    var split = SplitInline(sentence, depth);
                    pieces.Add((split, split != sentence));
                }
                else
                {
                    if (report) Report(sentence);
                    pieces.Add((sentence, false));
                }
                i++;
            }
            var text = new StringBuilder();
            for (int i = 0; i < pieces.Count; i++)
            {
                if (i > 0 && !(pieces[i - 1].translated && pieces[i].translated)) text.Append(' ');
                text.Append(pieces[i].text);
            }
            return Rewrap(run, start, end, text.ToString());
        }

        bool Unit(string text, int depth, out string result, bool patterns = true)
        {
            result = null;
            int start = 0, end = text.Length;
            while (start < end && char.IsWhiteSpace(text[start])) start++;
            while (end > start && char.IsWhiteSpace(text[end - 1])) end--;
            if (start == end) return false;
            var core = start == 0 && end == text.Length ? text : text.Substring(start, end - start);
            if (!HasLetter(core) || _keep.Contains(core)) return false;
            // A placeholder never spans a " · " separator: each part is translated on its own (Run).
            patterns &= core.IndexOf(Separator, StringComparison.Ordinal) < 0;
            if (!_exact.TryGetValue(core, out var translated) && !_folded.TryGetValue(core, out translated)
                && !(patterns && MatchPattern(core, depth, out translated)))
                return false;
            result = Rewrap(text, start, end, translated);
            return true;
        }

        bool MatchPattern(string core, int depth, out string translated)
        {
            translated = null;
            if (depth >= MaxDepth) return false;
            foreach (var p in _patterns)
            {
                if (core.Length < p.LiteralLength || core.IndexOf(p.Anchor, StringComparison.Ordinal) < 0) continue;
                var m = p.Regex.Match(core);
                if (!m.Success) continue;
                var text = p.Translation;
                for (int i = 0; i < p.Kinds.Length; i++)
                {
                    var value = m.Groups["a" + i].Value;
                    var kind = p.Kinds[i];
                    text = text.Replace("{" + i + "}", kind == ' ' || kind == 't' ? Argument(value, depth + 1) : value);
                }
                translated = text;
                return true;
            }
            return false;
        }

        // A placeholder's text: a name or phrase on its own, or a "; " or ", " list of them.
        static readonly (string english, string wide)[] Lists = { ("; ", "；"), (", ", "、") };

        // Exact entries first, then the list's items, then patterns over the whole text (so "{0:n} more {1}" does
        // not swallow "1 more hydrogen, 1 more oxygen").
        string Argument(string value, int depth)
        {
            if (!HasLetter(value)) return value;
            if (Unit(value, depth, out var whole, patterns: false)) return whole;
            string partial = null;
            foreach (var (english, wide) in Lists)
            {
                if (!value.Contains(english)) continue;
                var items = value.Split(new[] { english }, StringSplitOptions.None);
                bool all = true;
                for (int i = 0; i < items.Length; i++)
                {
                    var item = Argument(items[i], depth);
                    if (item == items[i] && HasLetter(item)) all = false;
                    items[i] = item;
                }
                if (all) return string.Join(wide, items);
                partial = string.Join(english, items);
                break;
            }
            if (Unit(value, depth, out whole)) return whole;
            if (partial != null) return partial;
            if (depth >= MaxDepth) return value;
            return Run(value, depth);
        }

        // Whitespace around translated text is kept except a single space next to Chinese characters, which take
        // no spaces; wider gaps are layout (columns in a ledger, a symbol and its name) and stay.
        static string Rewrap(string original, int start, int end, string translated)
        {
            if (translated.Length == 0) return translated;
            bool lead = start > 1 || (start == 1 && !IsWide(translated[0]));
            bool trail = end < original.Length - 1 || (end == original.Length - 1 && !IsWide(translated[translated.Length - 1]));
            if (!lead && !trail) return translated;
            return (lead ? original.Substring(0, start) : "") + translated + (trail ? original.Substring(end) : "");
        }

        public static bool IsWide(char c) =>
            (c >= '⺀' && c <= '鿿') || (c >= '豈' && c <= '﫿') || (c >= '＀' && c <= '￯')
            || char.IsSurrogate(c);

        static bool HasLetter(string text)
        {
            foreach (char c in text)
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) return true;
            return false;
        }

        void Report(string text)
        {
            if (Missing == null || text.Length < 3 || !HasLetter(text) || _keep.Contains(text) || Formula.IsMatch(text)) return;
            if (_reported.Count < 500 && _reported.Add(text)) Missing(text);
        }
    }
}
