using System.Windows;
using System.Windows.Media;

using FFXIVTataruHelper.Services.UI;

using NUnit.Framework;

namespace TataruHelper.Tests.Services.UI
{
    /// <summary>
    /// Custom build: the overlay's text style, read from overlay_style.json.
    /// </summary>
    [TestFixture]
    [Apartment(System.Threading.ApartmentState.STA)]
    public class DialogueOverlayStyleTests
    {
        [Test]
        public void AnEmptyFile_KeepsEveryDefault()
        {
            var style = DialogueOverlayStyle.Parse("{}");

            Assert.That(style.FontFamily, Is.EqualTo("Segoe UI"));
            Assert.That(style.TextSize, Is.EqualTo(0.080));
            Assert.That(style.LineSpacing, Is.EqualTo(1.25));
            Assert.That(style.MarginTop, Is.EqualTo(0.233));
            Assert.That(style.TextColor, Is.EqualTo(Color.FromRgb(0x2A, 0x24, 0x1C)));
            Assert.That(style.ShowSpeaker, Is.True);
        }

        [Test]
        public void ShowSpeaker_CanBeTurnedOff_AndOnlyByATrueOrFalse()
        {
            Assert.That(DialogueOverlayStyle.Parse("{\"showSpeaker\":false}").ShowSpeaker, Is.False);
            Assert.That(DialogueOverlayStyle.Parse("{\"showSpeaker\":\"no\"}").ShowSpeaker, Is.True);
        }

        [Test]
        public void GivenKeys_AreTaken()
        {
            var style = DialogueOverlayStyle.Parse(
                "{\"fontFamily\":\"Georgia\",\"fontWeight\":\"SemiBold\",\"textSize\":0.07,\"lineSpacing\":1.1," +
                "\"textColor\":\"#112233\",\"marginLeft\":0.05,\"speakerFontFamily\":\"Cambria\"}");

            Assert.That(style.FontFamily, Is.EqualTo("Georgia"));
            Assert.That(style.FontWeight, Is.EqualTo(FontWeights.SemiBold));
            Assert.That(style.TextSize, Is.EqualTo(0.07));
            Assert.That(style.LineSpacing, Is.EqualTo(1.1));
            Assert.That(style.TextColor, Is.EqualTo(Color.FromRgb(0x11, 0x22, 0x33)));
            Assert.That(style.MarginLeft, Is.EqualTo(0.05));
            Assert.That(style.SpeakerFontFamily, Is.EqualTo("Cambria"));
        }

        [Test]
        public void ValuesOutOfRangeOrUnreadable_AreHeldInBounds_OrIgnored()
        {
            var style = DialogueOverlayStyle.Parse(
                "{\"textSize\":5,\"lineSpacing\":0.1,\"textColor\":\"not a colour\",\"fontWeight\":\"heavyish\",\"marginTop\":\"x\"}");

            Assert.That(style.TextSize, Is.EqualTo(0.3), "held at the largest allowed");
            Assert.That(style.LineSpacing, Is.EqualTo(0.8), "held at the smallest allowed");
            Assert.That(style.TextColor, Is.EqualTo(Color.FromRgb(0x2A, 0x24, 0x1C)), "unreadable colour keeps the default");
            Assert.That(style.FontWeight, Is.EqualTo(FontWeights.Normal));
            Assert.That(style.MarginTop, Is.EqualTo(0.233), "a string where a number belongs is ignored");
        }

        [Test]
        public void WiderLineSpacing_NeverFitsLargerText()
        {
            var room = new Size(800, 120);
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            const string words = "A long translated line that has to wrap over several lines inside the box, more than once, to test it.";

            var tight = DialogueOverlayFit.LargestThatFits(words, room, face, 1.0, 30, 1.0, 9);
            var wide = DialogueOverlayFit.LargestThatFits(words, room, face, 1.0, 30, 2.0, 9);

            Assert.That(wide, Is.LessThanOrEqualTo(tight));
        }

        [Test]
        public void TheSmallestSize_IsRespected()
        {
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            // Many short words, so the text wraps onto far more lines than fit;
            // one long unbroken word stays on a single line and always fits.
            var words = string.Join(" ", System.Linq.Enumerable.Repeat("word", 400));

            var size = DialogueOverlayFit.LargestThatFits(words, new Size(200, 40), face, 1.0, 30, 1.25, 14);

            Assert.That(size, Is.EqualTo(14).Within(1e-9));
        }
    }
}
