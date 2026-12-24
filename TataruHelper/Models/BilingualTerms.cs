using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace FFXIVTataruHelper
{
    /// <summary>
    /// Custom build: the Japanese → official English term list
    /// (%APPDATA%\TataruHelper\ffxiv_terms.tsv).
    ///
    /// Tab-separated, UTF-8, with the header
    /// japanese, english, category, safe, notes, source.
    /// - Engines that take instructions are told the terms that appear in the line.
    /// - Other engines get the English swapped into the Japanese before
    ///   translating, for terms marked safe=yes only.
    /// No file, no terms: everything else works without it.
    /// </summary>
    public sealed class BilingualTerms
    {
        public static readonly BilingualTerms Shared = new BilingualTerms(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "TataruHelper", "ffxiv_terms.tsv"));

        /// <summary>At most this many terms are given to an engine per line.</summary>
        private const int MaxTermsPerLine = 40;

        private static readonly TimeSpan RecheckInterval = TimeSpan.FromSeconds(10);

        private readonly string _path;
        private readonly object _sync = new object();
        private List<Term> _terms = new List<Term>();
        private DateTime _loadedWriteTimeUtc = DateTime.MinValue;
        private DateTime _lastCheckUtc = DateTime.MinValue;

        public BilingualTerms(string path)
        {
            _path = path;
        }

        public sealed class Term
        {
            public string Japanese { get; set; }
            public string English { get; set; }
            public bool Safe { get; set; }

            /// <summary>The list's note when the term is marked AMBIGUOUS, else empty.</summary>
            public string Ambiguity { get; set; } = string.Empty;
        }

        /// <summary>Terms whose Japanese appears in the line, longest first, without overlaps.</summary>
        public IReadOnlyList<Term> FindIn(string japaneseLine, bool safeOnly)
        {
            var terms = Current();
            var found = new List<Term>();
            if (string.IsNullOrEmpty(japaneseLine) || terms.Count == 0)
            {
                return found;
            }

            var taken = new bool[japaneseLine.Length];
            foreach (var term in terms)
            {
                if (safeOnly && !term.Safe)
                {
                    continue;
                }

                var at = japaneseLine.IndexOf(term.Japanese, StringComparison.Ordinal);
                var used = false;
                while (at >= 0)
                {
                    if (!Overlaps(taken, at, term.Japanese.Length) &&
                        !InsideLongerKatakanaWord(japaneseLine, at, term.Japanese.Length))
                    {
                        for (var i = at; i < at + term.Japanese.Length; i++)
                        {
                            taken[i] = true;
                        }

                        used = true;
                    }

                    at = japaneseLine.IndexOf(term.Japanese, at + term.Japanese.Length, StringComparison.Ordinal);
                }

                if (used)
                {
                    found.Add(term);
                    if (found.Count >= MaxTermsPerLine)
                    {
                        break;
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// The line with every safe term replaced by its official English, for
        /// engines that cannot be given instructions.
        /// </summary>
        public string SwapSafeTerms(string japaneseLine)
        {
            var found = FindIn(japaneseLine, safeOnly: true);
            if (found.Count == 0)
            {
                return japaneseLine;
            }

            // Longest first, so a long name is never broken up by a shorter
            // one inside it; each piece of the line is replaced at most once.
            var builder = new StringBuilder();
            var i = 0;
            while (i < japaneseLine.Length)
            {
                Term match = null;
                foreach (var term in found)
                {
                    if (string.CompareOrdinal(japaneseLine, i, term.Japanese, 0, term.Japanese.Length) == 0 &&
                        !InsideLongerKatakanaWord(japaneseLine, i, term.Japanese.Length))
                    {
                        match = term;
                        break;
                    }
                }

                if (match == null)
                {
                    builder.Append(japaneseLine[i]);
                    i++;
                    continue;
                }

                // Spaces keep the English from fusing with the Japanese around it.
                if (builder.Length > 0 && builder[builder.Length - 1] != ' ')
                {
                    builder.Append(' ');
                }

                builder.Append(match.English).Append(' ');
                i += match.Japanese.Length;
            }

            return builder.ToString().Trim();
        }

        /// <summary>
        /// True when a match that starts or ends with katakana has katakana right
        /// next to it: then it is part of a longer word (ギルド inside
        /// ギルドリーヴ, ゴーグ inside ゴーグル) and must not be swapped.
        /// </summary>
        private static bool InsideLongerKatakanaWord(string line, int start, int length)
        {
            var end = start + length;
            if (IsKatakana(line[start]) && start > 0 && IsKatakana(line[start - 1]))
            {
                return true;
            }

            return IsKatakana(line[end - 1]) && end < line.Length && IsKatakana(line[end]);
        }

        // ァ-ヺ and the long-vowel mark ー; not the middle dot ・, which
        // separates the parts of a name.
        private static bool IsKatakana(char c)
        {
            return (c >= '\u30A1' && c <= '\u30FA') || c == '\u30FC';
        }

        private static bool Overlaps(bool[] taken, int start, int length)
        {
            for (var i = start; i < start + length; i++)
            {
                if (taken[i])
                {
                    return true;
                }
            }

            return false;
        }

        private List<Term> Current()
        {
            lock (_sync)
            {
                var now = DateTime.UtcNow;
                if (now - _lastCheckUtc < RecheckInterval)
                {
                    return _terms;
                }

                _lastCheckUtc = now;

                try
                {
                    if (!File.Exists(_path))
                    {
                        _terms = new List<Term>();
                        _loadedWriteTimeUtc = DateTime.MinValue;
                        return _terms;
                    }

                    var writeTime = File.GetLastWriteTimeUtc(_path);
                    if (writeTime == _loadedWriteTimeUtc)
                    {
                        return _terms;
                    }

                    _terms = Load(_path);
                    _loadedWriteTimeUtc = writeTime;
                }
                catch (Exception)
                {
                    // A file being written to, or locked, is tried again later.
                }

                return _terms;
            }
        }

        private static List<Term> Load(string path)
        {
            var terms = new List<Term>();
            var first = true;
            int japaneseColumn = 0, englishColumn = 1, safeColumn = 3, notesColumn = 4;

            foreach (var raw in File.ReadLines(path, Encoding.UTF8))
            {
                var columns = raw.Split('\t');
                if (first)
                {
                    first = false;
                    var header = columns.Select(c => c.Trim().ToLowerInvariant()).ToList();
                    if (header.Contains("japanese"))
                    {
                        japaneseColumn = header.IndexOf("japanese");
                        englishColumn = header.IndexOf("english");
                        safeColumn = header.IndexOf("safe");
                        notesColumn = header.IndexOf("notes");
                        continue;
                    }
                }

                if (columns.Length <= Math.Max(japaneseColumn, englishColumn))
                {
                    continue;
                }

                var japanese = columns[japaneseColumn].Trim();
                var english = columns[englishColumn].Trim();
                if (japanese.Length == 0 || english.Length == 0)
                {
                    continue;
                }

                var safe = safeColumn >= 0 && safeColumn < columns.Length &&
                           string.Equals(columns[safeColumn].Trim(), "yes", StringComparison.OrdinalIgnoreCase);

                var notes = notesColumn >= 0 && notesColumn < columns.Length ? columns[notesColumn] : string.Empty;
                var ambiguity = notes.Split(';')
                    .Select(n => n.Trim())
                    .FirstOrDefault(n => n.StartsWith("AMBIGUOUS", StringComparison.Ordinal)) ?? string.Empty;

                terms.Add(new Term { Japanese = japanese, English = english, Safe = safe, Ambiguity = ambiguity });
            }

            return terms
                .GroupBy(t => t.Japanese, StringComparer.Ordinal)
                .Select(g => g.First())
                .OrderByDescending(t => t.Japanese.Length)
                .ToList();
        }
    }

    /// <summary>
    /// Custom build: the last few Japanese lines of the scene, and the request
    /// an instruction-taking engine is sent.
    /// </summary>
    public sealed class BilingualContext
    {
        private const int LinesKept = 4;

        private readonly object _sync = new object();
        private readonly Queue<string> _recent = new Queue<string>();
        private readonly Queue<DateTime> _recentTimes = new Queue<DateTime>();

        public string BuildRequest(string speaker, string japaneseLine, BilingualTerms terms)
        {
            var name = (speaker ?? string.Empty).Trim().TrimEnd(':', '\uFF1A').Trim();
            var builder = new StringBuilder();

            string[] earlier;
            lock (_sync)
            {
                earlier = _recent.ToArray();
            }

            if (earlier.Length > 0)
            {
                builder.AppendLine("[Earlier lines - context only, do not translate]");
                foreach (var line in earlier)
                {
                    builder.AppendLine(line);
                }

                builder.AppendLine();
            }

            var found = terms?.FindIn(japaneseLine, safeOnly: false) ?? Array.Empty<BilingualTerms.Term>();
            if (found.Count > 0)
            {
                builder.AppendLine("[Terms - use these official English renderings]");
                foreach (var term in found)
                {
                    builder.Append(term.Japanese).Append(" = ").Append(term.English);
                    if (term.Ambiguity.Length > 0)
                    {
                        // Let the engine pick the sense that fits the line.
                        builder.Append(" (").Append(term.Ambiguity).Append(')');
                    }

                    builder.AppendLine();
                }

                builder.AppendLine();
            }

            builder.AppendLine("[Line to translate]");
            builder.Append(name.Length > 0 ? name + ": " : string.Empty).Append(japaneseLine);
            return builder.ToString();
        }

        public void Remember(string speaker, string japaneseLine) => Remember(speaker, japaneseLine, DateTime.UtcNow);

        internal void Remember(string speaker, string japaneseLine, DateTime now)
        {
            var name = (speaker ?? string.Empty).Trim().TrimEnd(':', '\uFF1A').Trim();
            var entry = (name.Length > 0 ? name + ": " : string.Empty) + (japaneseLine ?? string.Empty).Trim();

            lock (_sync)
            {
                _recent.Enqueue(entry);
                _recentTimes.Enqueue(now);
                while (_recent.Count > LinesKept)
                {
                    _recent.Dequeue();
                    _recentTimes.Dequeue();
                }
            }
        }

        /// <summary>
        /// Custom build: the scene's earlier lines as plain text, one per line
        /// ("Name: line"), for the DeepL API's context field. Lines older than
        /// <see cref="SceneGap"/> belong to another conversation and are left out.
        /// </summary>
        public string RecentText() => RecentText(DateTime.UtcNow);

        internal static readonly TimeSpan SceneGap = TimeSpan.FromMinutes(3);

        internal string RecentText(DateTime now)
        {
            lock (_sync)
            {
                var lines = _recent.ToArray();
                var times = _recentTimes.ToArray();
                var kept = new List<string>();
                for (var i = 0; i < lines.Length; i++)
                {
                    if (now - times[i] <= SceneGap)
                    {
                        kept.Add(lines[i]);
                    }
                }

                return string.Join("\n", kept);
            }
        }
    }
}
