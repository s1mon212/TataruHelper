using System;
using System.Collections.Generic;
using System.Text;

using Sharlayan.Core;
using Sharlayan.Models;
using Sharlayan.Models.ReadResults;

namespace FFXIVTataruHelper.Services.GameMemory
{
    /// <summary>
    /// Custom build: puts dialogue back together from the pages the dialogue
    /// window shows, and splits it into the Japanese line and the official
    /// English line.
    ///
    /// XivAlexander shows each line as the Japanese followed straight away by
    /// the English (see <see cref="BilingualText.Split"/>). A long line is
    /// shown over several pages, and each page is read separately. So:
    /// - a page with Japanese and no English is the start of a Japanese line
    ///   that continues on the next page, and is held;
    /// - English after the Japanese means the Japanese is complete: it goes
    ///   out for translation at once, and the English goes out under the
    ///   official-English code;
    /// - a page with no Japanese, straight after that, is the rest of the
    ///   official English, and goes out under the official-English code too,
    ///   instead of being sent to a translator as if it were Japanese.
    /// Text with no Japanese at all, from someone not just speaking Japanese,
    /// passes through exactly as before.
    /// </summary>
    internal sealed class BilingualLineAssembler
    {
        /// <summary>
        /// How long held Japanese waits for its next page before it is sent
        /// as it is. Long, because the next page only comes when the player
        /// clicks; this is only a safety net.
        /// </summary>
        private static readonly TimeSpan HeldJapaneseLimit = TimeSpan.FromSeconds(20);

        /// <summary>
        /// How long the window must stay gone before it counts as closed. It
        /// can vanish for a moment between pages of the same line.
        /// </summary>
        private static readonly TimeSpan ClosedAfter = TimeSpan.FromMilliseconds(1500);

        private DateTime? _goneSince;

        // The last page taken, so the same page read again is ignored.
        private string _lastPageKey = string.Empty;

        private readonly StringBuilder _heldJapanese = new StringBuilder();
        private readonly List<ChatLogItem> _ready = new List<ChatLogItem>();
        private string _heldSpeaker = string.Empty;
        private string _heldCode = string.Empty;
        private DateTime _heldSince;

        // The speaker whose official English may still continue on the next page.
        private string _englishSpeaker;

        // The English for _englishSpeaker's line came from the table, whole:
        // English shown on a later page of the same line is not shown again.
        private bool _englishFromTable;

        // Custom build: the official English of quest and cutscene lines, which
        // the dialogue box shows in Japanese only.
        private readonly BilingualDialogue _dialogue;

        public BilingualLineAssembler()
            : this(BilingualDialogue.Shared)
        {
        }

        public BilingualLineAssembler(BilingualDialogue dialogue)
        {
            _dialogue = dialogue;
            _dialogue?.Preload();
        }

        /// <summary>
        /// Takes one page as read from the dialogue window.
        /// </summary>
        public void Accept(string chatCode, string speaker, string pageText, DateTime now)
        {
            _goneSince = null;
            speaker = speaker ?? string.Empty;
            pageText = (pageText ?? string.Empty).Trim();
            if (pageText.Length == 0)
            {
                return;
            }

            // The window is read many times a second; a page already taken is
            // not taken again (it would be appended twice to held Japanese).
            var pageKey = speaker + "\u0001" + pageText;
            if (string.Equals(pageKey, _lastPageKey, StringComparison.Ordinal))
            {
                return;
            }

            _lastPageKey = pageKey;

            if (_heldJapanese.Length > 0 && !string.Equals(_heldSpeaker, speaker, StringComparison.Ordinal))
            {
                ReleaseHeld(now);
            }

            if (BilingualText.ContainsJapanese(pageText))
            {
                _englishSpeaker = null;
                _englishFromTable = false;

                // The English follows the Japanese with nothing between them;
                // the line breaks in the page are only the game's wrapping.
                BilingualText.Split(pageText, out var pageJapanese, out var english);
                if (english.Length == 0)
                {
                    // Quest and cutscene lines are shown without English: the
                    // table has it. A line is complete when the table knows
                    // it, joined with what is held or on its own.
                    var joined = _heldJapanese.ToString() + pageJapanese;
                    if (_dialogue != null && _dialogue.TryFind(joined, out var fromTable))
                    {
                        var heldCode = _heldCode.Length > 0 ? _heldCode : chatCode;
                        ClearHeld();
                        AddStoryWithTableEnglish(heldCode, speaker, joined, fromTable, now);
                        return;
                    }

                    if (_heldJapanese.Length > 0 && _dialogue != null && _dialogue.TryFind(pageJapanese, out fromTable))
                    {
                        ReleaseHeld(now);
                        AddStoryWithTableEnglish(chatCode, speaker, pageJapanese, fromTable, now);
                        return;
                    }

                    if (_heldJapanese.Length == 0)
                    {
                        _heldSpeaker = speaker;
                        _heldCode = chatCode;
                        _heldSince = now;
                    }

                    _heldJapanese.Append(pageJapanese);
                    return;
                }

                _heldJapanese.Append(pageJapanese);
                var japanese = _heldJapanese.ToString();
                var code = _heldCode.Length > 0 ? _heldCode : chatCode;
                ClearHeld();

                AddStory(code, speaker, japanese, now);
                if (english.Length > 0)
                {
                    AddOfficial(speaker, english, now);
                    _englishSpeaker = speaker;
                }

                return;
            }

            if (_englishSpeaker != null && string.Equals(_englishSpeaker, speaker, StringComparison.Ordinal))
            {
                if (_englishFromTable)
                {
                    // Already shown whole, from the table.
                    return;
                }

                // The rest of the official English, carried over from the last page.
                AddOfficial(string.Empty, BilingualText.NormalizeEnglish(pageText), now);
                return;
            }

            ReleaseHeld(now);
            _englishSpeaker = null;
            _ready.Add(new ChatLogItem
            {
                Code = chatCode,
                // Line breaks used to be dropped by the reader; text with no
                // Japanese keeps reading as it always did.
                Line = SharlayanGameMemoryGateway.BuildRealtimeDialogLine(speaker, BilingualText.NormalizeEnglish(pageText)),
                TimeStamp = now
            });
        }

        /// <summary>
        /// The dialogue window is gone. If it stays gone, whatever is held is
        /// complete (see <see cref="TakeReady"/>).
        /// </summary>
        public void WindowClosed(DateTime now)
        {
            if (_goneSince == null)
            {
                _goneSince = now;
            }

            // Forgotten at once, exactly when the gateway forgets its own last
            // line: the same words after the window has gone (a greeting said
            // twice) are a new line, not the old one read again.
            _lastPageKey = string.Empty;
        }

        /// <summary>
        /// The window is still there but shows nothing. Like a closed window,
        /// it ends the last page; nothing held is released, as before.
        /// </summary>
        public void PageCleared()
        {
            _lastPageKey = string.Empty;
        }

        /// <summary>Everything ready to be shown, in order; empties the queue.</summary>
        public List<ChatLogItem> TakeReady(DateTime now)
        {
            if (_goneSince != null && now - _goneSince.Value > ClosedAfter)
            {
                ReleaseHeld(now);
                _englishSpeaker = null;
                _goneSince = null;
            }

            if (_heldJapanese.Length > 0 && now - _heldSince > HeldJapaneseLimit)
            {
                ReleaseHeld(now);
            }

            var taken = new List<ChatLogItem>(_ready);
            _ready.Clear();
            return taken;
        }

        private void ReleaseHeld(DateTime now)
        {
            if (_heldJapanese.Length == 0)
            {
                return;
            }

            var japanese = _heldJapanese.ToString();
            if (_dialogue != null && _dialogue.TryFind(japanese, out var fromTable))
            {
                var code = _heldCode;
                var speaker = _heldSpeaker;
                ClearHeld();
                AddStoryWithTableEnglish(code, speaker, japanese, fromTable, now);
                return;
            }

            AddStory(_heldCode, _heldSpeaker, japanese, now);
            ClearHeld();
        }

        private void AddStoryWithTableEnglish(string code, string speaker, string japanese, string english, DateTime now)
        {
            AddStory(code, speaker, japanese, now);
            AddOfficial(speaker, english, now);
            _englishSpeaker = speaker;
            _englishFromTable = true;
        }

        private void ClearHeld()
        {
            _heldJapanese.Clear();
            _heldSpeaker = string.Empty;
            _heldCode = string.Empty;
        }

        private void AddStory(string chatCode, string speaker, string japanese, DateTime now)
        {
            var line = SharlayanGameMemoryGateway.BuildRealtimeDialogLine(speaker, japanese);
            if (line.Length == 0)
            {
                return;
            }

            _ready.Add(new ChatLogItem { Code = chatCode, Line = line, TimeStamp = now });
        }

        // The official English goes without the speaker's name: the game's
        // dialogue box already shows it.
        private void AddOfficial(string speaker, string english, DateTime now)
        {
            var line = SharlayanGameMemoryGateway.BuildRealtimeDialogLine(string.Empty, english.Trim());
            if (line.Length == 0)
            {
                return;
            }

            _ready.Add(new ChatLogItem { Code = BilingualText.OfficialEnglishCode, Line = line, TimeStamp = now });
        }
    }
}
