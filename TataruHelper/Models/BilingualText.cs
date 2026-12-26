using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

using Translation.Models;

namespace FFXIVTataruHelper
{
    /// <summary>
    /// Custom build: dialogue shown by XivAlexander as the Japanese line, a line
    /// break, then the official English line.
    ///
    /// The Japanese is what gets translated. The official English is a
    /// localization that often changes or cuts content, so it is never sent to
    /// a translator: it travels under its own chat code so a separate window
    /// can show it, or hide it, for comparison only.
    /// </summary>
    public static class BilingualText
    {
        /// <summary>Chat code the official English line travels under.</summary>
        public const string OfficialEnglishCode = "F0EN";

        // Kana, kanji and full-width Japanese punctuation. Hangul and plain
        // ASCII are deliberately absent.
        private static readonly Regex JapaneseCharacter = new Regex(
            "[\u3000-\u303F\u3040-\u309F\u30A0-\u30FF\u31F0-\u31FF\u3400-\u4DBF\u4E00-\u9FFF\uF900-\uFAFF\uFF01-\uFF60\uFF61-\uFF9F]",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static volatile string _playerName = string.Empty;

        /// <summary>
        /// The player character's name as the game shows it ("First Last"),
        /// set once Tataru has read it from the game. The game writes it in
        /// Latin letters inside Japanese lines, and often straight after a
        /// sentence end and a line break (お名前は……⏎Grimnirさん), where it
        /// would otherwise be taken for the start of the official English.
        /// </summary>
        public static string PlayerName
        {
            get => _playerName;
            set => _playerName = (value ?? string.Empty).Trim();
        }

        /// <summary>
        /// Part of the player's name: 0 for the whole name, 1 for the first
        /// name, 2 for the last name. Empty when not known.
        /// </summary>
        public static string PlayerNamePart(int part)
        {
            var name = PlayerName;
            if (part <= 0 || name.Length == 0)
            {
                return name;
            }

            var parts = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return part <= parts.Length ? parts[part - 1] : string.Empty;
        }

        private static bool IsPlayerName(string run)
        {
            var name = PlayerName;
            if (name.Length == 0)
            {
                return false;
            }

            var text = Regex.Replace(run.Replace('\r', ' ').Replace('\n', ' '), " {2,}", " ").Trim();
            if (text.Length == 0)
            {
                return false;
            }

            if (string.Equals(text, name, StringComparison.Ordinal))
            {
                return true;
            }

            foreach (var part in name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (string.Equals(text, part, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool ContainsJapanese(string text)
        {
            return !string.IsNullOrEmpty(text) && JapaneseCharacter.IsMatch(text);
        }

        /// <summary>
        /// Splits a line shown by XivAlexander into the Japanese and the
        /// official English.
        ///
        /// XivAlexander puts the English straight after the Japanese, with
        /// nothing between them. The line breaks inside the text are the
        /// game's own wrapping, in either language, and say nothing about
        /// where one ends and the other starts.
        ///
        /// A stretch of Latin text is English when it comes straight after the
        /// end of a Japanese sentence (。！？」 and the like), or when it is at
        /// least three words long. Anything shorter in the middle of the
        /// Japanese - the player's name, an ID - stays with the Japanese, and
        /// so does Latin text inside Japanese brackets, whatever its length:
        /// names the game shows in English inside a Japanese line
        /// (「Blazehorn Monabb Chah」が…). The player's own name (see
        /// <see cref="PlayerName"/>) also stays, wherever it stands.
        /// The Japanese comes back with the game's wrapping removed; the
        /// English with its wrapping turned into single spaces. Either can be
        /// empty.
        /// </summary>
        public static void Split(string text, out string japanese, out string english)
        {
            var jp = new StringBuilder();
            var en = new List<string>();
            text = text ?? string.Empty;

            var i = 0;
            var lastJapanese = '\0';
            while (i < text.Length)
            {
                if (IsJapaneseCharacter(text[i]))
                {
                    lastJapanese = text[i];
                    jp.Append(text[i]);
                    i++;
                    continue;
                }

                var start = i;
                while (i < text.Length && !IsJapaneseCharacter(text[i]))
                {
                    i++;
                }

                var run = text.Substring(start, i - start);

                // Ellipses and dashes that close the Japanese sentence belong
                // to it, even though they are not Japanese characters.
                // The game's wrapping can put a line break or space before
                // them ("。\n……Grimnir、"), so those are skipped first.
                var lead = 0;
                while (lead < run.Length && char.IsWhiteSpace(run[lead]))
                {
                    lead++;
                }

                var blank = lead;
                while (lead < run.Length && IsJapaneseSentenceTail(run[lead]))
                {
                    lead++;
                }

                if (lead == blank)
                {
                    lead = 0;
                }

                var rest = run.Substring(lead);
                var afterSentence = lead > 0 || IsSentenceEnd(lastJapanese);
                var insideBrackets = lead == 0 &&
                                     (IsOpeningBracket(lastJapanese) ||
                                      (i < text.Length && IsClosingBracket(text[i])));
                var isEnglish = lastJapanese != '\0' && !insideBrackets && !IsPlayerName(rest) &&
                                (WordCount(rest) >= 3 || (afterSentence && WordCount(rest) >= 1));

                if (isEnglish)
                {
                    jp.Append(run, 0, lead);
                    en.Add(rest);
                }
                else
                {
                    jp.Append(run);
                }
            }

            japanese = jp.ToString().Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
            english = NormalizeEnglish(string.Join(" ", en));
        }

        /// <summary>The Japanese of a line, with any official English taken off.</summary>
        public static string JapanesePart(string text)
        {
            Split(text, out var japanese, out _);
            return japanese;
        }

        /// <summary>The game's wrapping turned into single spaces.</summary>
        public static string NormalizeEnglish(string text)
        {
            var value = (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            return Regex.Replace(value, " {2,}", " ").Trim();
        }

        private static bool IsJapaneseCharacter(char c)
        {
            return (c >= '\u3000' && c <= '\u30FF') || (c >= '\u31F0' && c <= '\u31FF') ||
                   (c >= '\u3400' && c <= '\u4DBF') || (c >= '\u4E00' && c <= '\u9FFF') ||
                   (c >= '\uF900' && c <= '\uFAFF') || (c >= '\uFF01' && c <= '\uFF9F');
        }

        private static bool IsSentenceEnd(char c)
        {
            return "。！？」』）】〉》．…‥".IndexOf(c) >= 0;
        }

        private static bool IsOpeningBracket(char c)
        {
            return "「『（【〈《［".IndexOf(c) >= 0;
        }

        private static bool IsClosingBracket(char c)
        {
            return "」』）】〉》］".IndexOf(c) >= 0;
        }

        private static bool IsJapaneseSentenceTail(char c)
        {
            return c == '\u2026' || c == '\u2025' || c == '\u2015' || c == '\u2500' || c == '\u2014';
        }

        private static int WordCount(string run)
        {
            var words = 0;
            var inWord = false;
            foreach (var c in run)
            {
                if (char.IsLetter(c))
                {
                    if (!inWord)
                    {
                        words++;
                    }

                    inWord = true;
                }
                else if (c != '\'' && c != '\u2019' && c != '-')
                {
                    inWord = false;
                }
            }

            return words;
        }

        /// <summary>
        /// Story dialogue: shown without the speaker's name, which the game's
        /// dialogue box already shows.
        /// </summary>
        public static bool HidesSpeaker(string chatCode)
        {
            return string.Equals(chatCode, "003D", StringComparison.OrdinalIgnoreCase) || IsOfficialEnglishCode(chatCode);
        }

        public static bool IsOfficialEnglishCode(string chatCode)
        {
            return string.Equals(chatCode, OfficialEnglishCode, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Engines that take written instructions. They get the faithful
        /// translation instructions, the earlier lines as context and the
        /// matching terms. Every other engine gets the line with safe terms
        /// swapped in instead.
        /// </summary>
        public static bool IsInstructableEngine(TranslationEngineName? engine)
        {
            switch (engine)
            {
                case TranslationEngineName.OpenAI:
                case TranslationEngineName.DeepSeek:
                case TranslationEngineName.YandexGPT:
                case TranslationEngineName.Gemini:
                case TranslationEngineName.OpenRouter:
                case TranslationEngineName.Ollama:
                case TranslationEngineName.LmStudio:
                case TranslationEngineName.Claude:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// "Speaker:text" as it travels, shown as "Speaker: text". A line with
        /// no speaker (a continuation of the previous page) is shown as it is.
        /// </summary>
        public static string FormatOfficial(string line)
        {
            var value = (line ?? string.Empty).Trim();
            var colon = value.IndexOf(':');
            if (colon <= 0 || colon >= value.Length - 1)
            {
                return value;
            }

            return value.Substring(0, colon).Trim() + ": " + value.Substring(colon + 1).Trim();
        }
    }
}
