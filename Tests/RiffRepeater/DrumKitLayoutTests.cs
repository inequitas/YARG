using System.Linq;
using NUnit.Framework;
using YARG.Gameplay.Visuals;
using static YARG.Gameplay.Visuals.KitLane;

namespace RiffRepeater.Tests
{
    public class DrumKitLayoutTests
    {
        private const float WIDTH = 2f;

        // Hi-hat, snare, crash, three toms and ride
        private static readonly KitLane[] Kit = { Cymbal, Snare, Cymbal, Tom, Tom, Tom, Cymbal };

        [Test]
        public void FillsTheTrackExactly()
        {
            var layout = new DrumKitLayout(Kit, WIDTH);
            Assert.That(layout.GetCenter(0) - layout.LaneWidth / 2f, Is.EqualTo(-1f).Within(1e-5f));
            Assert.That(layout.GetCenter(6) + layout.LaneWidth / 2f, Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void OnlyTomsAreNextToEachOther()
        {
            var layout = new DrumKitLayout(Kit, WIDTH);
            var gaps = Enumerable.Range(1, 6)
                .Select(i => layout.GetCenter(i) - layout.GetCenter(i - 1) - layout.LaneWidth > 0.01f);
            Assert.That(gaps, Is.EqualTo(new[] { true, true, true, false, false, true }));
        }

        [Test]
        public void MirrorsForLeftyFlip()
        {
            var layout = new DrumKitLayout(Kit, WIDTH);
            var mirrored = new DrumKitLayout(Kit.Reverse().ToArray(), WIDTH);
            for (int i = 0; i < 7; i++)
            {
                Assert.That(mirrored.GetCenter(6 - i), Is.EqualTo(-layout.GetCenter(i)).Within(1e-5f));
            }
        }

        [Test]
        public void WithoutGapsLanesKeepTheirNormalPlace()
        {
            var layout = new DrumKitLayout(new[] { Tom, Tom, Tom, Tom }, WIDTH);
            Assert.That(layout.LaneScale, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(layout.GetCenter(0), Is.EqualTo(-0.75f).Within(1e-5f));
            Assert.That(layout.GetCenter(3), Is.EqualTo(0.75f).Within(1e-5f));
        }
    }
}
