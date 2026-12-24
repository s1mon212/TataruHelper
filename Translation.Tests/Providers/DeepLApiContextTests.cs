using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Translation.Providers.DeepL;

namespace Translation.Tests.Providers
{
    /// <summary>Custom build: the scene's earlier lines go to the DeepL API as context.</summary>
    [TestFixture]
    public class DeepLApiContextTests
    {
        [Test]
        public void Context_IsSent_WhenThereIsAny()
        {
            var fields = DeepLApiTranslator.BuildFields("もう帰った。", "EN", "JA", "Minfilia: 疲れたわ。");

            Assert.That(fields.Single(f => f.Key == "context").Value, Is.EqualTo("Minfilia: 疲れたわ。"));
            Assert.That(fields.Single(f => f.Key == "text").Value, Is.EqualTo("もう帰った。"));
        }

        [Test]
        public void NoContextField_WhenThereAreNoEarlierLines()
        {
            var fields = DeepLApiTranslator.BuildFields("もう帰った。", "EN", "JA", "  ");

            Assert.That(fields.Any(f => f.Key == "context"), Is.False);
        }

        [Test]
        public async Task Context_HoldsOnlyForTheTranslationItWasSetAround()
        {
            Assert.That(DeepLContext.Current, Is.Null);
            using (DeepLContext.Use("earlier"))
            {
                await Task.Yield();
                Assert.That(DeepLContext.Current, Is.EqualTo("earlier"));
            }

            Assert.That(DeepLContext.Current, Is.Null);
        }
    }
}
