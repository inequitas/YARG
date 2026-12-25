using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using YARG.Gameplay.Practice;

namespace RiffRepeater.Tests
{
    public static class Make
    {
        public const int KICK = 0;
        public const int SNARE = 1;

        // Three sections of 10 notes each, 10 ticks apart, alternating kick and snare
        public static readonly ChartSection[] Sections =
        {
            new("Intro", 0, 100), new("Verse", 100, 200), new("Chorus", 200, 300),
        };

        public static readonly ChartNote[] Notes =
            Enumerable.Range(0, 30).Select(i => new ChartNote((uint) i * 10, i % 2)).ToArray();

        public static PracticeLoop Loop(uint start, uint end) => new(Sections, Notes, start, end);

        /// <summary>Plays the loop, missing the notes at the given positions.</summary>
        public static PassResult Play(PracticeStatsTracker tracker, uint start, uint end, params int[] missed)
        {
            int i = 0;
            foreach (var note in Notes.Where(n => n.Tick >= start && n.Tick < end))
            {
                if (missed.Contains(i++)) tracker.RecordMiss();
                else tracker.RecordHit(note.Tick, note.Lane, 0);
            }

            return tracker.EndPass()!;
        }

        public static PassResult Pass(int percent, int speed, bool singleSpeed = true) =>
            new(1, speed, new HitCount(percent, 100), 0, 0, Array.Empty<SectionResult>(),
                Array.Empty<LaneResult>(), singleSpeed);
    }

    public class MissedNotesTests
    {
        [Test]
        public void HittingANoteDoesntMarkIt()
        {
            var missed = new MissedNotes();
            missed.RecordHit(10, Make.SNARE);
            Assert.That(missed.Contains(10, Make.SNARE), Is.False);
        }

        [Test]
        public void OnlyMarksTheMissedNoteOfAChord()
        {
            var missed = new MissedNotes();
            missed.RecordMiss(10, Make.SNARE);
            missed.RecordHit(10, Make.KICK);
            Assert.That(missed.Contains(10, Make.SNARE), Is.True);
            Assert.That(missed.Contains(10, Make.KICK), Is.False);
            Assert.That(missed.Contains(20, Make.SNARE), Is.False);
        }

        [Test]
        public void ClearsAfterTwoHitsInARow()
        {
            var missed = new MissedNotes();
            missed.RecordMiss(10, Make.SNARE);
            missed.RecordHit(10, Make.SNARE);
            Assert.That(missed.Contains(10, Make.SNARE), Is.True);
            missed.RecordHit(10, Make.SNARE);
            Assert.That(missed.Contains(10, Make.SNARE), Is.False);
        }

        [Test]
        public void AnotherMissStartsOver()
        {
            var missed = new MissedNotes();
            missed.RecordMiss(10, Make.SNARE);
            missed.RecordHit(10, Make.SNARE);
            missed.RecordMiss(10, Make.SNARE);
            missed.RecordHit(10, Make.SNARE);
            Assert.That(missed.Contains(10, Make.SNARE), Is.True);
        }
    }

    public class PracticeStatsTrackerTests
    {
        [Test]
        public void NoNotesHit()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(0, 100), 60);
            var pass = Make.Play(tracker, 0, 100, Enumerable.Range(0, 10).ToArray());
            Assert.That((pass.Percent, pass.Misses, pass.LongestStreak), Is.EqualTo((0, 10, 0)));
        }

        [Test]
        public void SomeNotesHit()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(0, 100), 60);
            var pass = Make.Play(tracker, 0, 100, 2);
            Assert.That((pass.Percent, pass.Misses, pass.LongestStreak), Is.EqualTo((90, 1, 7)));
        }

        [Test]
        public void AllNotesHit()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(0, 100), 60);
            var pass = Make.Play(tracker, 0, 100);
            Assert.That((pass.Percent, pass.Misses, pass.LongestStreak), Is.EqualTo((100, 0, 10)));
            Assert.That(pass.GetWeakestLane(), Is.Null);
        }

        [Test]
        public void PercentRoundsDownSoOneMissIsNever100()
        {
            Assert.That(new HitCount(999, 1000).Percent, Is.EqualTo(99));
            Assert.That(new HitCount(0, 0).Percent, Is.Zero);
        }

        [Test]
        public void OverhitsBreakTheStreakButDontRaiseThePercentage()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(0, 100), 60);
            tracker.RecordHit(0, Make.KICK, 0);
            tracker.RecordOverhit();
            tracker.RecordOverhit();
            tracker.RecordHit(10, Make.SNARE, 0);
            var pass = tracker.EndPass()!;
            Assert.That((pass.Percent, pass.Overhits, pass.LongestStreak), Is.EqualTo((20, 2, 1)));
        }

        [Test]
        public void SplitsPerSectionWhenTheLoopCutsThroughSections()
        {
            // The last half of the intro, and the first three notes of the verse
            var tracker = new PracticeStatsTracker(Make.Loop(50, 130), 60);
            var pass = Make.Play(tracker, 50, 130, 0, 7);

            Assert.That(pass.Notes.Total, Is.EqualTo(8));
            Assert.That(pass.Sections.Select(s => (s.Section.Name, s.Notes.Hit, s.Notes.Total, s.Section.IsWhole)),
                Is.EqualTo(new[] { ("Intro", 4, 5, false), ("Verse", 2, 3, false) }));
        }

        [Test]
        public void KnowsWhichSectionsAreWhole()
        {
            var loop = Make.Loop(100, 250);
            Assert.That(loop.Sections.Select(s => (s.Index, s.IsWhole)), Is.EqualTo(new[] { (1, true), (2, false) }));
        }

        [Test]
        public void NotesBeforeTheFirstSectionStillCount()
        {
            var sections = new[] { new ChartSection("Verse", 100, 200) };
            var loop = new PracticeLoop(sections, Make.Notes, 0, 200);
            Assert.That(loop.NoteCount, Is.EqualTo(20));
            Assert.That(loop.Sections.Single().NoteCount, Is.EqualTo(10));

            var tracker = new PracticeStatsTracker(loop, 60);
            Assert.That(Make.Play(tracker, 0, 200).Percent, Is.EqualTo(100));
        }

        [Test]
        public void EmptyLoopHasNoResult()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(5, 6), 60);
            Assert.That(tracker.EndPass(), Is.Null);
            Assert.That(tracker.History, Is.Empty);
        }

        [Test]
        public void MeasuresTimingPerLane()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(0, 100), 60);
            tracker.RecordHit(0, Make.KICK, 10);
            tracker.RecordHit(20, Make.KICK, 20);
            tracker.RecordHit(40, Make.KICK, null);
            tracker.RecordHit(10, Make.SNARE, -4);
            var lanes = tracker.EndPass()!.Lanes;

            Assert.That(lanes[Make.KICK].Notes.Hit, Is.EqualTo(3));
            Assert.That(lanes[Make.KICK].AverageOffsetMs, Is.EqualTo(15).Within(1e-9));
            Assert.That(lanes[Make.KICK].SpreadMs, Is.EqualTo(5).Within(1e-9));
            Assert.That(lanes[Make.SNARE].AverageOffsetMs, Is.EqualTo(-4).Within(1e-9));
        }

        [Test]
        public void FindsTheWeakestLane()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(0, 100), 60);
            Assert.That(Make.Play(tracker, 0, 100, 0, 2, 3).GetWeakestLane()!.Lane, Is.EqualTo(Make.KICK));
        }

        [Test]
        public void SpeedChangeInTheMiddleOfAPassIsMarked()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(0, 100), 60);
            tracker.RecordSpeedChange(70);
            Assert.That(Make.Play(tracker, 0, 100).IsSingleSpeed, Is.True, "changed before the first note");

            tracker.BeginPass(70);
            tracker.RecordHit(0, Make.KICK, 0);
            tracker.RecordSpeedChange(75);
            Assert.That(tracker.EndPass()!.IsSingleSpeed, Is.False);
        }

        [Test]
        public void KeepsHistoryAndBestPerSpeedUntilTheLoopChanges()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(0, 100), 60);
            Make.Play(tracker, 0, 100, 1);
            tracker.BeginPass(60);
            Make.Play(tracker, 0, 100, 1, 2);
            tracker.BeginPass(65);
            Make.Play(tracker, 0, 100, 1, 2, 3);

            Assert.That(tracker.History.Select(p => p.Number), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(tracker.GetBestPercent(60), Is.EqualTo(90));
            Assert.That(tracker.GetBestPercent(65), Is.EqualTo(70));
            Assert.That(tracker.GetBestPercent(100), Is.Null);

            tracker.SetLoop(Make.Loop(100, 200), 60);
            Assert.That(tracker.History, Is.Empty);
        }
    }

    public class AutoSpeedControllerTests
    {
        private static AutoSpeedController Controller(int inARow = 1, int fails = 0, int step = 5) =>
            new(new AutoSpeedOptions(60, step, 100, 90, inARow, fails));

        [TestCase(89, null)]
        [TestCase(90, 65)]
        [TestCase(100, 65)]
        public void SpeedsUpAtTheThreshold(int percent, int? expected)
        {
            Assert.That(Controller().OnPassFinished(Make.Pass(percent, 60)), Is.EqualTo(expected));
        }

        [Test]
        public void StopsAtTheTarget()
        {
            var controller = Controller(step: 15);
            Assert.That(controller.OnPassFinished(Make.Pass(100, 90)), Is.EqualTo(100));
            Assert.That(controller.OnPassFinished(Make.Pass(100, 100)), Is.Null);
        }

        [Test]
        public void NeverSlowsDownAPlayerWhoIsPastTheTarget()
        {
            Assert.That(Controller().OnPassFinished(Make.Pass(100, 120)), Is.Null);
        }

        [Test]
        public void NeedsTheConfiguredNumberOfPassesInARow()
        {
            var controller = Controller(inARow: 2);
            Assert.That(controller.OnPassFinished(Make.Pass(95, 60)), Is.Null);
            Assert.That(controller.OnPassFinished(Make.Pass(50, 60)), Is.Null);
            Assert.That(controller.OnPassFinished(Make.Pass(95, 60)), Is.Null);
            Assert.That(controller.OnPassFinished(Make.Pass(95, 60)), Is.EqualTo(65));
            Assert.That(controller.OnPassFinished(Make.Pass(95, 65)), Is.Null, "starts counting again");
        }

        [Test]
        public void SlowsDownAfterEnoughFailsButNotBelowTheStart()
        {
            var controller = Controller(fails: 2);
            Assert.That(controller.OnPassFinished(Make.Pass(10, 63)), Is.Null);
            Assert.That(controller.OnPassFinished(Make.Pass(10, 63)), Is.EqualTo(60));
            Assert.That(controller.OnPassFinished(Make.Pass(10, 60)), Is.Null);
            Assert.That(controller.OnPassFinished(Make.Pass(10, 60)), Is.Null);
        }

        [Test]
        public void NeverSlowsDownByDefault()
        {
            var controller = Controller();
            for (int i = 0; i < 20; i++)
            {
                Assert.That(controller.OnPassFinished(Make.Pass(0, 80)), Is.Null);
            }
        }

        [Test]
        public void IgnoresPassesWithASpeedChange()
        {
            Assert.That(Controller().OnPassFinished(Make.Pass(100, 60, singleSpeed: false)), Is.Null);
        }
    }

    public class CountInPlanTests
    {
        private static readonly double[] None = Array.Empty<double>();

        // The acceptance criterion: exactly 1 bar before A at 60% and at 100%
        [TestCase(0.6)]
        [TestCase(1.0)]
        public void OneBarEndsExactlyAtTheLoop(double speed)
        {
            var plan = new CountInPlan(10, 1, 4, 0.5, speed, 0, None);
            Assert.That(plan.HighClicks, Is.EqualTo(new[] { 8.0 }).Within(1e-9));
            Assert.That(plan.LowClicks, Is.EqualTo(new[] { 8.5, 9.0, 9.5 }).Within(1e-9));
            Assert.That(plan.LeadInSeconds, Is.EqualTo(2 / speed + CountInPlan.PADDING).Within(1e-9));
        }

        [Test]
        public void TwoBarsOfThree()
        {
            var plan = new CountInPlan(6, 2, 3, 1, 1, 0, None);
            Assert.That(plan.HighClicks, Is.EqualTo(new[] { 0.0, 3.0 }));
            Assert.That(plan.LowClicks, Is.EqualTo(new[] { 1.0, 2.0, 4.0, 5.0 }));
        }

        [Test]
        public void KeepsALongerLeadIn()
        {
            Assert.That(new CountInPlan(10, 1, 4, 0.5, 1, 4, None).LeadInSeconds, Is.EqualTo(4));
        }

        [Test]
        public void OffKeepsTheNormalLeadIn()
        {
            var plan = new CountInPlan(10, 0, 4, 0.5, 1, 1.5, None);
            Assert.That(plan.HighClicks.Concat(plan.LowClicks), Is.Empty);
            Assert.That(plan.LeadInSeconds, Is.EqualTo(1.5));
        }

        [Test]
        public void DoesntDoubleTheMetronome()
        {
            // The metronome starts at 0, halfway through the count-in
            var plan = new CountInPlan(1, 1, 4, 0.5, 1, 0, new[] { 0, 0.5, 1, 1.5 });
            Assert.That(plan.HighClicks, Is.EqualTo(new[] { -1.0 }));
            Assert.That(plan.LowClicks, Is.EqualTo(new[] { -0.5 }));
        }

        [TestCase(0.6)]
        [TestCase(1.0)]
        public void MusicFadesInBeforeTheLoop(double speed)
        {
            var plan = new CountInPlan(10, 1, 4, 0.5, speed, 0, None);
            Assert.That(plan.FadeStart, Is.EqualTo(10 - plan.LeadInSeconds * speed).Within(1e-9));
            Assert.That(plan.FadeEnd, Is.EqualTo(9.5).Within(1e-9));
        }

        [Test]
        public void ShortLeadInStillFades()
        {
            var plan = new CountInPlan(10, 0, 4, 1, 1, 0.5, None);
            Assert.That(plan.FadeStart, Is.EqualTo(9.5));
            Assert.That(plan.FadeEnd, Is.EqualTo(9.75));
        }

        [Test]
        public void CountsToTheDownbeatAfterAPickup()
        {
            // 1 beat of 1/4, and then 4/4 at another tempo
            var meter = CountInMeter.Choose(new CountInMeter(2, 1, 0.4),
                new[] { new CountInMeter(0, 1, 0.4), new CountInMeter(2.4, 4, 0.5) });
            var plan = new CountInPlan(2, 1, meter.BeatsPerBar, meter.SecondsPerBeat, 1, 0, None, meter.Time - 2);
            Assert.That(plan.HighClicks, Is.EqualTo(new[] { 0.4 }).Within(1e-9));
            Assert.That(plan.LowClicks, Is.EqualTo(new[] { 0.9, 1.4, 1.9 }).Within(1e-9));
            Assert.That(plan.LeadInSeconds, Is.EqualTo(1.6 + CountInPlan.PADDING).Within(1e-9));
        }

        [Test]
        public void ShortBarsCountFourBeats()
        {
            var meter = CountInMeter.Choose(new CountInMeter(10, 2, 0.5), new[] { new CountInMeter(60, 4, 0.5) });
            Assert.That((meter.Time, meter.BeatsPerBar), Is.EqualTo((10.0, 4)));
        }

        [Test]
        public void KeepsANormalMeter()
        {
            var meter = CountInMeter.Choose(new CountInMeter(10, 3, 0.5), new[] { new CountInMeter(10.5, 4, 0.5) });
            Assert.That((meter.Time, meter.BeatsPerBar), Is.EqualTo((10.0, 3)));
        }
    }

    public class MasteryStoreTests
    {
        private const string KEY = "abc|ProDrums|Expert";
        private static readonly DateTime Now = new(2026, 12, 22, 20, 0, 0, DateTimeKind.Utc);

        private string _directory = "";
        private string FilePath => Path.Combine(_directory, "practice", "mastery.json");

        [SetUp]
        public void SetUp() => _directory = Directory.CreateTempSubdirectory("riff-repeater-").FullName;

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        private MasteryStore Open()
        {
            var store = new MasteryStore(FilePath, () => Now);
            store.Load();
            return store;
        }

        private static PassResult Play(int speed, params int[] missed) =>
            Make.Play(new PracticeStatsTracker(Make.Loop(100, 200), speed), 100, 200, missed);

        private void WriteFile(string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, text);
        }

        [Test]
        public void RoundTrip()
        {
            var store = Open();
            store.Record(KEY, Play(60, 1));
            store.Save();
            store.Record(KEY, Play(75, 1, 2));
            store.Save();

            var section = Open().Get(KEY, 1)!;
            Assert.That(section.Name, Is.EqualTo("Verse"));
            Assert.That(section.Passes, Is.EqualTo(2));
            Assert.That(section.LastPlayed, Is.EqualTo(Now));
            Assert.That(section.Best, Is.EqualTo(new Dictionary<int, int> { [60] = 90, [70] = 80 }));
            Assert.That(File.Exists(FilePath + ".tmp"), Is.False);
        }

        [Test]
        public void KeepsTheBestResult()
        {
            var store = Open();
            store.Record(KEY, Play(60, 1));
            store.Record(KEY, Play(60, 1, 2, 3));
            Assert.That(store.Get(KEY, 1)!.Best[60], Is.EqualTo(90));
        }

        [Test]
        public void KeepsChartsApart()
        {
            var store = Open();
            store.Record(KEY, Play(60));
            Assert.That(store.Get(MasteryStore.GetChartKey("abc", "ProDrums", "Hard"), 1), Is.Null);
            Assert.That(store.Get(MasteryStore.GetChartKey("abc", "ProDrums", "Expert"), 1), Is.Not.Null);
        }

        [Test]
        public void PartlyPlayedSectionsDontCount()
        {
            var store = Open();
            var pass = Make.Play(new PracticeStatsTracker(Make.Loop(100, 150), 60), 100, 150);
            Assert.That(store.Record(KEY, pass), Is.False);
            Assert.That(store.Get(KEY, 1), Is.Null);
        }

        [Test]
        public void MixedSpeedsDontCount()
        {
            var tracker = new PracticeStatsTracker(Make.Loop(100, 200), 60);
            tracker.RecordHit(100, 0, 0);
            tracker.RecordSpeedChange(80);
            Assert.That(Open().Record(KEY, tracker.EndPass()!), Is.False);
        }

        [TestCase("{ this is not json")]
        [TestCase("")]
        [TestCase("[]")]
        [TestCase("{}")]
        [TestCase("{\"version\": 0}")]
        [TestCase("{\"version\": 1, \"charts\": null}")]
        [TestCase("{\"version\": 1, \"charts\": {\"a\": {\"x\": {}}}}")]
        [TestCase("{\"version\": 1, \"charts\": {\"a\": {\"1\": null}}}")]
        [TestCase("{\"version\": \"one\"}")]
        public void DamagedFileIsBackedUpAndReplaced(string contents)
        {
            WriteFile(contents);
            var store = Open();
            Assert.That(store.LoadProblem, Is.Not.Null);

            var backup = Directory.GetFiles(Path.GetDirectoryName(FilePath)!, "*.bak").Single();
            Assert.That(File.ReadAllText(backup), Is.EqualTo(contents));

            store.Record(KEY, Play(60));
            store.Save();
            Assert.That(Open().Get(KEY, 1), Is.Not.Null);
        }

        [Test]
        public void NewerFileIsLeftAlone()
        {
            const string NEWER = "{\"version\": 2, \"somethingNew\": true}";
            WriteFile(NEWER);
            var store = Open();
            Assert.That(store.IsReadOnly, Is.True);
            store.Record(KEY, Play(60));
            store.Save();
            Assert.That(File.ReadAllText(FilePath), Is.EqualTo(NEWER));
        }

        [TestCase(75, 70)]
        [TestCase(60, 60)]
        [TestCase(120, 100)]
        [TestCase(5, 10)]
        public void SpeedBucketNeverOverstates(int speed, int bucket)
        {
            Assert.That(MasteryStore.GetSpeedBucket(speed), Is.EqualTo(bucket));
        }

        [TestCase(69, MasteryLevel.Learning)]
        [TestCase(70, MasteryLevel.Close)]
        [TestCase(89, MasteryLevel.Close)]
        [TestCase(90, MasteryLevel.Learned)]
        [TestCase(99, MasteryLevel.Learned)]
        [TestCase(100, MasteryLevel.Perfect)]
        public void Levels(int percent, MasteryLevel level)
        {
            Assert.That(MasteryStore.GetLevel(percent), Is.EqualTo(level));
        }

        [Test]
        public void BestPrefersTheFastestLearnedSpeed()
        {
            var section = new SectionMastery { Best = { [60] = 100, [80] = 92, [100] = 55 } };
            Assert.That((section.GetBest()!.Value.Percent, section.GetBest()!.Value.SpeedPercent),
                Is.EqualTo((92, 80)));

            section = new SectionMastery { Best = { [60] = 80, [80] = 50 } };
            Assert.That(section.GetBest()!.Value.SpeedPercent, Is.EqualTo(60));
            Assert.That(new SectionMastery().GetBest(), Is.Null);
        }
    }
}
