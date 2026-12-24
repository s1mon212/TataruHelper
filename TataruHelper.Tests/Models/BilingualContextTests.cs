using System;
using FFXIVTataruHelper;
using NUnit.Framework;

namespace TataruHelper.Tests
{
    /// <summary>Custom build: the earlier lines the DeepL API is given as context.</summary>
    [TestFixture]
    public class BilingualContextTests
    {
        private static readonly DateTime Start = new DateTime(2026, 12, 24, 14, 0, 0, DateTimeKind.Utc);

        [Test]
        public void RecentText_IsTheLastFourLinesWithTheirSpeakers()
        {
            var context = new BilingualContext();
            for (var i = 1; i <= 5; i++)
            {
                context.Remember("Bo Zu:", "行" + i, Start.AddSeconds(i));
            }

            Assert.That(context.RecentText(Start.AddSeconds(10)),
                Is.EqualTo("Bo Zu: 行2\nBo Zu: 行3\nBo Zu: 行4\nBo Zu: 行5"));
        }

        [Test]
        public void LinesFromAnEarlierConversation_AreLeftOut()
        {
            var context = new BilingualContext();
            context.Remember("Gi Gu", "古い行", Start);
            context.Remember("Ba Go", "新しい行", Start.AddMinutes(5));

            Assert.That(context.RecentText(Start.AddMinutes(5).AddSeconds(5)), Is.EqualTo("Ba Go: 新しい行"));
        }
    }
}
