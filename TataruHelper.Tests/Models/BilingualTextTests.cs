using System;
using System.Collections.Generic;
using System.Linq;

using FFXIVTataruHelper;
using FFXIVTataruHelper.Services.GameMemory;

using NUnit.Framework;

namespace TataruHelper.Tests
{
    /// <summary>
    /// Custom build. Every page here was read off the game on 22 December 2026,
    /// with XivAlexander showing the Japanese and the official English together.
    /// The line breaks are the game's own wrapping.
    /// </summary>
    [TestFixture]
    public class BilingualTextTests
    {
        [Test]
        public void WrappedJapanese_IsJoined_AndTheEnglishIsCut()
        {
            BilingualText.Split(
                "単なる癒し手でも、破壊者でもない。魔法を駆使して友を補佐し、その力を最大限に引き出\n" +
                "す、これぞ幻術士の神髄といえましょう。More than simply healers, yet not true dealers of destruction, conjurers \n" +
                "realize their full potential when they employ their powers in support of",
                out var japanese, out var english);

            Assert.That(japanese, Is.EqualTo(
                "単なる癒し手でも、破壊者でもない。魔法を駆使して友を補佐し、その力を最大限に引き出す、これぞ幻術士の神髄といえましょう。"));
            Assert.That(english, Is.EqualTo(
                "More than simply healers, yet not true dealers of destruction, conjurers realize their full potential when they employ their powers in support of"));
        }

        [Test]
        public void ANameInBrackets_StaysInTheJapanese_HoweverLong()
        {
            // 23 Dec 2026: the name came out of the Japanese and was shown as
            // the line's official English.
            BilingualText.Split(
                "檻の鍵は「Blazehorn Monabb Chah」が持っている。奴は炎牙衆でも一、ニを争う実力者……強敵だ！",
                out var japanese, out var english);

            Assert.That(japanese, Is.EqualTo(
                "檻の鍵は「Blazehorn Monabb Chah」が持っている。奴は炎牙衆でも一、ニを争う実力者……強敵だ！"));
            Assert.That(english, Is.Empty);
        }

        [Test]
        public void ANameInBrackets_StaysInTheJapanese_WhenTheEnglishFollows()
        {
            BilingualText.Split(
                "これが「Sacred Flame of the Flame God」の力っ！Behold the power of the Sacred Flame!",
                out var japanese, out var english);

            Assert.That(japanese, Is.EqualTo("これが「Sacred Flame of the Flame God」の力っ！"));
            Assert.That(english, Is.EqualTo("Behold the power of the Sacred Flame!"));
        }

        [Test]
        public void ThePlayersName_StaysInTheJapanese()
        {
            BilingualText.Split(
                "私エ・スミ・ヤンは、今この時をもって、冒険者Grimnirに、「幻術士」の名を許し、「幻術\n" +
                "士ギルド」へお迎えします。By the power vested in me, I hereby name you a member of the Conjurers' \n Guild.",
                out var japanese, out var english);

            Assert.That(japanese, Is.EqualTo(
                "私エ・スミ・ヤンは、今この時をもって、冒険者Grimnirに、「幻術士」の名を許し、「幻術士ギルド」へお迎えします。"));
            Assert.That(english, Is.EqualTo(
                "By the power vested in me, I hereby name you a member of the Conjurers' Guild."));
        }

        [Test]
        public void AnEllipsis_StaysWithTheJapanese()
        {
            BilingualText.Split(
                "……少々、難しかったかもしれませんね。今すべてを理解できずとも構いません。幻術士なら\n" +
                "ば必ず、知る時が来る……。...Hm, mayhap that was too much to grasp upon a single hearing.",
                out var japanese, out var english);

            Assert.That(japanese, Does.EndWith("知る時が来る……。"));
            Assert.That(english, Is.EqualTo("...Hm, mayhap that was too much to grasp upon a single hearing."));
        }

        [Test]
        public void EnglishWithoutPunctuationBeforeIt_IsStillFound()
        {
            BilingualText.Split("御言葉は絶対でございますSuch is the will of the forest.",
                out var japanese, out var english);

            Assert.That(japanese, Is.EqualTo("御言葉は絶対でございます"));
            Assert.That(english, Is.EqualTo("Such is the will of the forest."));
        }

        [Test]
        public void JapaneseThatRunsOn_HasNoEnglish()
        {
            BilingualText.Split("熟達した幻術士は、治癒と浄化の力を極め、毒などでもがき苦しむ者を救うことはもちろん\n、",
                out var japanese, out var english);

            Assert.That(japanese, Is.EqualTo("熟達した幻術士は、治癒と浄化の力を極め、毒などでもがき苦しむ者を救うことはもちろん、"));
            Assert.That(english, Is.Empty);
        }

        [Test]
        public void Assembler_SendsTheWholeJapanese_AndTheEnglishSeparately()
        {
            var assembler = new BilingualLineAssembler();
            var now = new DateTime(2026, 12, 22, 6, 20, 21);

            assembler.Accept("003D", "E-Sumi-Yan",
                "単なる癒し手でも、破壊者でもない。魔法を駆使して友を補佐し、その力を最大限に引き出\n" +
                "す、これぞ幻術士の神髄といえましょう。More than simply healers, yet not true dealers of destruction, conjurers \n" +
                "realize their full potential when they employ their powers in support of", now);
            assembler.Accept("003D", "E-Sumi-Yan",
                "others. This, my dear adventurer, is what it means to be one of us.", now.AddSeconds(5));

            var lines = assembler.TakeReady(now.AddSeconds(5));

            Assert.That(lines.Select(l => l.Code), Is.EqualTo(new[] { "003D", "F0EN", "F0EN" }));
            Assert.That(lines[0].Line, Does.EndWith("その力を最大限に引き出す、これぞ幻術士の神髄といえましょう。"));
            Assert.That(lines[1].Line, Does.Not.Contain("\n"));
            Assert.That(lines[2].Line, Is.EqualTo("others. This, my dear adventurer, is what it means to be one of us."));
        }

        [Test]
        public void TheScreenCopyAndTheChatLogCopy_AreOneLine()
        {
            var screen = "E-Sumi-Yan:単なる癒し手でも、その力を最大限に引き出\nす、これぞ。More than simply healers, conjurers \nrealize it";
            var chatLog = "E-Sumi-Yan:単なる癒し手でも、その力を最大限に引き出す、これぞ。More than simply healers, conjurers realize it";

            Assert.That(SharlayanGameMemoryGateway.BuildDuplicateKey(screen),
                Is.EqualTo(SharlayanGameMemoryGateway.BuildDuplicateKey(chatLog)));
        }

        [Test]
        public void Furigana_KeepsTheKanji_AndDropsTheReading()
        {
            // 「古樫の高堂」 as the game stores it, read off the Oak Atrium on 22 Dec.
            var data = new byte[]
            {
                0xE3, 0x80, 0x8C,
                0x02, 0x4A, 0x14, 0xFF, 0x07, 0xE5, 0x8F, 0xA4, 0xE6, 0xA8, 0xAB,
                0xFF, 0x0A, 0xE3, 0x81, 0x93, 0xE3, 0x81, 0x8C, 0xE3, 0x81, 0x97, 0x03,
                0xE3, 0x81, 0xAE,
                0x02, 0x4A, 0x17, 0xFF, 0x07, 0xE9, 0xAB, 0x98, 0xE5, 0xA0, 0x82,
                0xFF, 0x0D, 0xE3, 0x81, 0x93, 0xE3, 0x81, 0x86, 0xE3, 0x81, 0xA9, 0xE3, 0x81, 0x86, 0x03,
                0xE3, 0x80, 0x8D
            };

            Assert.That(TalkAddonRealtimeReader.DecodeGameString(data, 0, data.Length), Is.EqualTo("「古樫の高堂」"));
        }

        private static BilingualDialogue Table()
        {
            return new BilingualDialogue(new[]
            {
                new KeyValuePair<string, string>(
                    BilingualDialogue.KeyOf("単なる癒し手でも、破壊者でもない。その力を最大限に引き出す、これぞ幻術士の神髄といえましょう。"),
                    "More than simply healers, yet not true dealers of destruction, conjurers realize their full potential."),
                new KeyValuePair<string, string>(
                    BilingualDialogue.KeyOf("おかえりなさい、。試練は無事に終えられたようですね。"),
                    "Welcome back, {m2C}. It would seem you have successfully completed the trial."),
                new KeyValuePair<string, string>(
                    BilingualDialogue.KeyOf("我々は何が起きても動じぬよう、備えておかねばならない。"),
                    "We must be prepared for anything, {m08} friend."),
            });
        }

        [Test]
        public void TheTable_FindsALine_WhateverThePunctuationAndWrapping()
        {
            Assert.That(Table().TryFind("単なる癒し手でも破壊者でもない その力を最大限に引き出す これぞ幻術士の神髄といえましょう",
                out var english), Is.True);
            Assert.That(english, Does.StartWith("More than simply healers"));
        }

        [Test]
        public void TheTable_PutsThePlayersName_WhereTheEnglishHasIt()
        {
            Assert.That(Table().TryFind("おかえりなさい、Grimnir。試練は無事に終えられたようですね。", out var english), Is.True);
            Assert.That(english, Is.EqualTo("Welcome back, Grimnir. It would seem you have successfully completed the trial."));
        }

        [Test]
        public void TheTable_AcceptsANearLine_AndMarksWordsItCannotKnow()
        {
            // On screen the game has filled in a word the table leaves out.
            Assert.That(Table().TryFind("我々は何が起きても彼女と動じぬよう、備えておかねばならない。", out var english), Is.True);
            Assert.That(english, Is.EqualTo("We must be prepared for anything, … friend."));
        }

        [Test]
        public void TheTable_DoesNotGuess_ForAnUnknownLine()
        {
            Assert.That(Table().TryFind("まったく関係のない台詞がここにあります。", out _), Is.False);
        }

        [Test]
        public void Assembler_TakesTheEnglishFromTheTable_ForAJapaneseOnlyPage()
        {
            var assembler = new BilingualLineAssembler(Table());
            var now = new DateTime(2026, 12, 22, 18, 30, 0);

            assembler.Accept("003D", "E-Sumi-Yan", "おかえりなさい、Grimnir。試練は無事に\n終えられたようですね。", now);
            var lines = assembler.TakeReady(now);

            Assert.That(lines.Select(l => l.Code), Is.EqualTo(new[] { "003D", "F0EN" }));
            Assert.That(lines[0].Line, Does.EndWith("おかえりなさい、Grimnir。試練は無事に終えられたようですね。"));
            // No speaker name: the game's dialogue box already shows it.
            Assert.That(lines[1].Line, Is.EqualTo("Welcome back, Grimnir. It would seem you have successfully completed the trial."));
        }

        // Custom build, 24 Dec 2026: the player's name right after a sentence
        // end and a line break (Skaetswys, BanKob001) was taken for English.

        [Test]
        public void ThePlayersName_AfterASentenceEnd_StaysWithTheJapanese()
        {
            var before = BilingualText.PlayerName;
            try
            {
                BilingualText.PlayerName = "Grimnir Tempest";

                BilingualText.Split("冒険者さん……えーと、お名前は……\nGrimnirさんっていうんですね。", out var japanese, out var english);

                Assert.That(japanese, Is.EqualTo("冒険者さん……えーと、お名前は……Grimnirさんっていうんですね。"));
                Assert.That(english, Is.Empty);

                BilingualText.Split("……やっぱり。\nTempestさんも、そう思いますよね？", out japanese, out english);
                Assert.That(japanese, Does.Contain("Tempestさんも"));
                Assert.That(english, Is.Empty);
            }
            finally
            {
                BilingualText.PlayerName = before;
            }
        }

        [Test]
        public void OfficialEnglish_ThatStartsWithThePlayersName_IsStillEnglish()
        {
            var before = BilingualText.PlayerName;
            try
            {
                BilingualText.PlayerName = "Grimnir Tempest";

                BilingualText.Split("見事だ、Grimnir。Grimnir, that was well done.", out var japanese, out var english);

                Assert.That(japanese, Is.EqualTo("見事だ、Grimnir。"));
                Assert.That(english, Is.EqualTo("Grimnir, that was well done."));
            }
            finally
            {
                BilingualText.PlayerName = before;
            }
        }

        [Test]
        public void ThePlayersName_AfterAWrappedEllipsis_StaysInTheJapanese()
        {
            var before = BilingualText.PlayerName;
            try
            {
                BilingualText.PlayerName = "Grimnir Tempest";

                BilingualText.Split("突き止められるかもしれん。\n……Grimnir、力を貸してくれるか？", out var japanese, out var english);

                Assert.That(japanese, Is.EqualTo("突き止められるかもしれん。……Grimnir、力を貸してくれるか？"));
                Assert.That(english, Is.Empty);
            }
            finally
            {
                BilingualText.PlayerName = before;
            }
        }

        [Test]
        public void NameCodes_AreFilledFromThePlayersRealName()
        {
            var before = BilingualText.PlayerName;
            try
            {
                BilingualText.PlayerName = "Grimnir Tempest";

                Assert.That(BilingualDialogue.FillCodes("{name:1}, was it?", "お名前はさん"), Is.EqualTo("Grimnir, was it?"));
                Assert.That(BilingualDialogue.FillCodes("Well met, {name:2}.", "x"), Is.EqualTo("Well met, Tempest."));
                Assert.That(BilingualDialogue.FillCodes("You are {name}.", "x"), Is.EqualTo("You are Grimnir Tempest."));
                Assert.That(BilingualDialogue.FillCodes("Come along, {m2C}?", "さん"), Is.EqualTo("Come along, Grimnir?"));
            }
            finally
            {
                BilingualText.PlayerName = before;
            }
        }

        [Test]
        public void NameCodes_FallBackToTheNameOnScreen_WhenTheRealNameIsNotKnown()
        {
            var before = BilingualText.PlayerName;
            try
            {
                BilingualText.PlayerName = string.Empty;

                Assert.That(BilingualDialogue.FillCodes("{name:1}, was it?", "お名前はGrimnirさん"), Is.EqualTo("Grimnir, was it?"));
            }
            finally
            {
                BilingualText.PlayerName = before;
            }
        }

        [Test]
        public void Assembler_StillHoldsAPage_TheTableDoesNotKnow()
        {
            var assembler = new BilingualLineAssembler(Table());
            var now = new DateTime(2026, 12, 22, 18, 30, 0);

            assembler.Accept("003D", "Someone", "まったく関係のない台詞が", now);

            Assert.That(assembler.TakeReady(now), Is.Empty);
        }
    }
}
