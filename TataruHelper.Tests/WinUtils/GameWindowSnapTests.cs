using FFXIVTataruHelper.WinUtils;

using NUnit.Framework;

namespace TataruHelper.Tests.WinUtils
{
    /// <summary>
    /// Custom build: which game windows are put back in the screen's corner.
    /// </summary>
    [TestFixture]
    public class GameWindowSnapTests
    {
        private const long Borderless = 0x90000000L;      // WS_POPUP | WS_VISIBLE
        private const long Framed = 0x10CF0000L;          // WS_OVERLAPPEDWINDOW | WS_VISIBLE
        private static readonly GameWindowSnap.Rect Screen = new GameWindowSnap.Rect(0, 0, 1920, 1080);

        [Test]
        public void TheShiftedBorderlessWindow_IsMoved()
        {
            // As seen on 23 Dec 2026: full size, placed where a centred 1312x824 window would be.
            var window = new GameWindowSnap.Rect(304, 128, 304 + 1920, 128 + 1080);

            Assert.That(GameWindowSnap.NeedsMove(Borderless, window, Screen), Is.True);
        }

        [Test]
        public void ABorderlessWindowInPlace_IsLeftAlone()
        {
            Assert.That(GameWindowSnap.NeedsMove(Borderless, Screen, Screen), Is.False);
        }

        [Test]
        public void ANormalWindow_IsLeftAlone_WhereverItIs()
        {
            var window = new GameWindowSnap.Rect(304, 128, 304 + 1920, 128 + 1080);

            Assert.That(GameWindowSnap.NeedsMove(Framed, window, Screen), Is.False);
        }

        [Test]
        public void ABorderlessWindowOfAnotherSize_IsLeftAlone()
        {
            var window = new GameWindowSnap.Rect(304, 128, 304 + 1312, 128 + 824);

            Assert.That(GameWindowSnap.NeedsMove(Borderless, window, Screen), Is.False);
        }

        [Test]
        public void ASecondScreen_UsesThatScreensCorner()
        {
            var second = new GameWindowSnap.Rect(1920, 0, 3840, 1080);

            Assert.That(GameWindowSnap.NeedsMove(Borderless, second, second), Is.False);
            Assert.That(
                GameWindowSnap.NeedsMove(Borderless, new GameWindowSnap.Rect(2224, 128, 4144, 1208), second),
                Is.True);
        }
    }
}
