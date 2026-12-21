using System;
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

        public static bool ContainsJapanese(string text)
        {
            return !string.IsNullOrEmpty(text) && JapaneseCharacter.IsMatch(text);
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
