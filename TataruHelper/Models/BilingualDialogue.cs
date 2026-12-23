using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace FFXIVTataruHelper
{
    /// <summary>
    /// Custom build: the official English of each quest and cutscene line, from
    /// %APPDATA%\TataruHelper\ffxiv_dialogue_en.tsv (made from the game's own
    /// files by build_dialogue_table.py).
    ///
    /// Quest and cutscene dialogue is shown in Japanese only, so the dialogue
    /// box doesn't overflow; this is where the official English comes from.
    /// A line is found by its kana and kanji alone, so punctuation, spacing and
    /// the player's name don't matter. Where the game picks words by gender or
    /// some other condition, the table has neither choice, so a near match is
    /// accepted too.
    /// No file, no lookups: everything else works without it.
    /// </summary>
    public sealed class BilingualDialogue
    {
        public static readonly BilingualDialogue Shared = new BilingualDialogue(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "TataruHelper", "ffxiv_dialogue_en.tsv"));

        private const int MinimumKeyLength = 2;
        private const int EdgeLength = 6;
        private const int MaxPerBucket = 64;

        // Codes the game fills in. 2C is the player's name; the rest (gender
        // choices, numbers, titles) can't be known here and are shown as "…".
        private static readonly Regex Code = new Regex(@"\{m([0-9A-F]{2})\}", RegexOptions.Compiled);

        // Custom build: the player's name as the table now records it -
        // {name} for the whole name, {name:1} for the first name, {name:2}
        // for the last name (the game's own Split index).
        private static readonly Regex NameCode = new Regex(@"\{name(?::(\d))?\}", RegexOptions.Compiled);
        private static readonly Regex LatinName = new Regex(@"[A-Za-z][A-Za-z'\-]*(?: [A-Za-z][A-Za-z'\-]*)?",
            RegexOptions.Compiled);

        private readonly string _path;
        private readonly object _sync = new object();
        private Task _loading;
        private Dictionary<string, string> _lines;
        private Dictionary<string, List<string>> _byStart;
        private Dictionary<string, List<string>> _byEnd;

        public BilingualDialogue(string path)
        {
            _path = path;
        }

        /// <summary>For tests: a table given directly instead of read from a file.</summary>
        public BilingualDialogue(IEnumerable<KeyValuePair<string, string>> lines)
        {
            Build(lines);
        }

        /// <summary>Starts reading the file in the background, if not done yet.</summary>
        public void Preload()
        {
            lock (_sync)
            {
                if (_lines != null || _loading != null || _path == null)
                {
                    return;
                }

                _loading = Task.Run(() =>
                {
                    try
                    {
                        if (File.Exists(_path))
                        {
                            Build(ReadFile(_path));
                        }
                    }
                    catch (Exception)
                    {
                        // A missing or unreadable table only means no lookups.
                    }
                });
            }
        }

        /// <summary>
        /// The official English for a Japanese line as shown on screen, or false
        /// when the table has no such line (or isn't loaded yet).
        /// </summary>
        public bool TryFind(string japanese, out string english)
        {
            english = string.Empty;
            Preload();

            Dictionary<string, string> lines;
            lock (_sync)
            {
                lines = _lines;
            }

            if (lines == null)
            {
                return false;
            }

            var key = KeyOf(japanese);
            if (key.Length < MinimumKeyLength)
            {
                return false;
            }

            if (!lines.TryGetValue(key, out var found) && !TryNear(key, out found))
            {
                return false;
            }

            english = FillCodes(found, japanese);
            return true;
        }

        /// <summary>The Japanese reduced to kana and kanji, as the table's keys are.</summary>
        public static string KeyOf(string japanese)
        {
            var builder = new StringBuilder();
            foreach (var c in japanese ?? string.Empty)
            {
                if ((c >= '\u3041' && c <= '\u309F') || (c >= '\u30A0' && c <= '\u30FA') || c == '\u30FC' ||
                    (c >= '\u3400' && c <= '\u4DBF') || (c >= '\u4E00' && c <= '\u9FFF') ||
                    (c >= '\uF900' && c <= '\uFAFF'))
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        /// <summary>
        /// The player's name goes where the English has it; it is the Latin
        /// text in the Japanese on screen. Other codes become "…".
        /// </summary>
        internal static string FillCodes(string english, string japanese)
        {
            if (english.IndexOf("{m", StringComparison.Ordinal) < 0 &&
                english.IndexOf("{name", StringComparison.Ordinal) < 0)
            {
                return english;
            }

            var name = LatinName.Match(japanese ?? string.Empty);
            var filled = NameCode.Replace(english, m =>
            {
                var part = m.Groups[1].Success ? m.Groups[1].Value[0] - '0' : 0;
                var real = BilingualText.PlayerNamePart(part);
                return real.Length > 0 ? real : name.Success ? name.Value : "…";
            });
            filled = Code.Replace(filled, m =>
                m.Groups[1].Value == "2C" && BilingualText.PlayerNamePart(1).Length > 0
                    ? BilingualText.PlayerNamePart(1)
                    : m.Groups[1].Value == "2C" && name.Success ? name.Value : "…");
            return Regex.Replace(filled, "(?:… ?){2,}", "… ").Trim();
        }

        private bool TryNear(string key, out string english)
        {
            english = null;
            if (key.Length < EdgeLength * 2)
            {
                return false;
            }

            var candidates = new HashSet<string>(StringComparer.Ordinal);
            if (_byStart.TryGetValue(key.Substring(0, EdgeLength), out var starts))
            {
                candidates.UnionWith(starts);
            }

            if (_byEnd.TryGetValue(key.Substring(key.Length - EdgeLength), out var ends))
            {
                candidates.UnionWith(ends);
            }

            var allowed = Math.Max(2, key.Length / 6);
            var best = int.MaxValue;
            string bestKey = null;
            foreach (var candidate in candidates)
            {
                if (Math.Abs(candidate.Length - key.Length) > allowed)
                {
                    continue;
                }

                var distance = Distance(key, candidate, allowed);
                if (distance < best)
                {
                    best = distance;
                    bestKey = candidate;
                }
            }

            if (bestKey == null || best > allowed)
            {
                return false;
            }

            english = _lines[bestKey];
            return true;
        }

        // Edit distance, giving up once it is certainly above the limit.
        private static int Distance(string a, string b, int limit)
        {
            var previous = new int[b.Length + 1];
            var current = new int[b.Length + 1];
            for (var j = 0; j <= b.Length; j++)
            {
                previous[j] = j;
            }

            for (var i = 1; i <= a.Length; i++)
            {
                current[0] = i;
                var rowBest = current[0];
                for (var j = 1; j <= b.Length; j++)
                {
                    var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
                    rowBest = Math.Min(rowBest, current[j]);
                }

                if (rowBest > limit)
                {
                    return int.MaxValue;
                }

                var swap = previous;
                previous = current;
                current = swap;
            }

            return previous[b.Length];
        }

        private static IEnumerable<KeyValuePair<string, string>> ReadFile(string path)
        {
            var first = true;
            foreach (var line in File.ReadLines(path, Encoding.UTF8))
            {
                if (first)
                {
                    first = false;
                    continue;
                }

                var tab = line.IndexOf('\t');
                if (tab > 0 && tab < line.Length - 1)
                {
                    yield return new KeyValuePair<string, string>(line.Substring(0, tab), line.Substring(tab + 1));
                }
            }
        }

        private void Build(IEnumerable<KeyValuePair<string, string>> source)
        {
            var lines = new Dictionary<string, string>(StringComparer.Ordinal);
            var byStart = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var byEnd = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            foreach (var pair in source)
            {
                if (pair.Key.Length < MinimumKeyLength || lines.ContainsKey(pair.Key))
                {
                    continue;
                }

                lines[pair.Key] = pair.Value;
                if (pair.Key.Length >= EdgeLength * 2)
                {
                    AddTo(byStart, pair.Key.Substring(0, EdgeLength), pair.Key);
                    AddTo(byEnd, pair.Key.Substring(pair.Key.Length - EdgeLength), pair.Key);
                }
            }

            lock (_sync)
            {
                _byStart = byStart;
                _byEnd = byEnd;
                _lines = lines;
            }
        }

        private static void AddTo(Dictionary<string, List<string>> index, string edge, string key)
        {
            if (!index.TryGetValue(edge, out var list))
            {
                list = new List<string>();
                index[edge] = list;
            }

            if (list.Count < MaxPerBucket)
            {
                list.Add(key);
            }
        }
    }
}
