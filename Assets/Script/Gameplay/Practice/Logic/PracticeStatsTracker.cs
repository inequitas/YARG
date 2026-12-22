#nullable enable
using System;
using System.Collections.Generic;

namespace YARG.Gameplay.Practice
{
    /// <summary>
    /// Turns hit, miss and overhit events into a <see cref="PassResult"/> per loop.
    /// </summary>
    public sealed class PracticeStatsTracker
    {
        private sealed class LaneTally
        {
            public int    Hits;
            public int    TimedHits;
            public double OffsetSum;
            public double OffsetSquareSum;
        }

        private readonly Dictionary<int, int>       _sectionHits = new();
        private readonly Dictionary<int, LaneTally> _lanes = new();
        private readonly List<PassResult>           _history = new();

        private int  _hits;
        private int  _misses;
        private int  _overhits;
        private int  _streak;
        private int  _longestStreak;
        private int  _speedPercent;
        private bool _isSingleSpeed;

        public PracticeLoop Loop { get; private set; }

        /// <summary>The finished passes of the current loop, oldest first.</summary>
        public IReadOnlyList<PassResult> History => _history;

        /// <summary>Whether every note of the loop has been hit or missed.</summary>
        public bool AllNotesResolved => _hits + _misses >= Loop.NoteCount;

        public PracticeStatsTracker(PracticeLoop loop, int speedPercent)
        {
            Loop = loop;
            BeginPass(speedPercent);
        }

        /// <summary>Starts over with a different loop. Clears the history.</summary>
        public void SetLoop(PracticeLoop loop, int speedPercent)
        {
            Loop = loop;
            _history.Clear();
            BeginPass(speedPercent);
        }

        /// <summary>Starts a new pass, discarding whatever was recorded since the last one.</summary>
        public void BeginPass(int speedPercent)
        {
            _sectionHits.Clear();
            _lanes.Clear();
            _hits = 0;
            _misses = 0;
            _overhits = 0;
            _streak = 0;
            _longestStreak = 0;
            _speedPercent = speedPercent;
            _isSingleSpeed = true;
        }

        /// <param name="tick">Tick of the note.</param>
        /// <param name="lane">Lane of the note.</param>
        /// <param name="offsetMs">
        /// How late the hit was in real milliseconds, or null if the player didn't time it, such
        /// as for notes that a roll lane hits automatically.
        /// </param>
        public void RecordHit(uint tick, int lane, double? offsetMs)
        {
            _hits++;
            _streak++;
            _longestStreak = Math.Max(_longestStreak, _streak);

            int section = Loop.FindSection(tick);
            _sectionHits.TryGetValue(section, out int sectionHits);
            _sectionHits[section] = sectionHits + 1;

            if (!_lanes.TryGetValue(lane, out var tally))
            {
                tally = new LaneTally();
                _lanes.Add(lane, tally);
            }

            tally.Hits++;
            if (offsetMs is { } offset)
            {
                tally.TimedHits++;
                tally.OffsetSum += offset;
                tally.OffsetSquareSum += offset * offset;
            }
        }

        public void RecordMiss()
        {
            _misses++;
            _streak = 0;
        }

        public void RecordOverhit()
        {
            _overhits++;
            _streak = 0;
        }

        /// <summary>Call when the speed changes while a pass is being played.</summary>
        public void RecordSpeedChange(int speedPercent)
        {
            if (_speedPercent == speedPercent)
            {
                return;
            }

            // Before the first note nothing has been played at the old speed yet
            if (_hits + _misses > 0)
            {
                _isSingleSpeed = false;
            }

            _speedPercent = speedPercent;
        }

        /// <summary>
        /// Finishes the current pass and adds it to the history.
        /// Call <see cref="BeginPass"/> afterwards.
        /// </summary>
        /// <returns>The result, or null if the loop has no notes to score.</returns>
        public PassResult? EndPass()
        {
            if (Loop.NoteCount == 0)
            {
                return null;
            }

            var sections = new List<SectionResult>();
            foreach (var section in Loop.Sections)
            {
                _sectionHits.TryGetValue(section.Index, out int hits);
                sections.Add(new SectionResult(section, new HitCount(hits, section.NoteCount)));
            }

            var lanes = new List<LaneResult>();
            foreach (var (lane, count) in Loop.LaneNoteCounts)
            {
                _lanes.TryGetValue(lane, out var tally);
                double? average = null;
                double? spread = null;
                if (tally != null && tally.TimedHits > 0)
                {
                    average = tally.OffsetSum / tally.TimedHits;
                    double variance = tally.OffsetSquareSum / tally.TimedHits - average.Value * average.Value;
                    spread = Math.Sqrt(Math.Max(0, variance));
                }

                lanes.Add(new LaneResult(lane, new HitCount(tally?.Hits ?? 0, count), average, spread));
            }

            var result = new PassResult(_history.Count + 1, _speedPercent, new HitCount(_hits, Loop.NoteCount),
                _overhits, _longestStreak, sections, lanes, _isSingleSpeed);
            _history.Add(result);
            return result;
        }

        /// <returns>
        /// The best percentage of this loop at the given speed, or null if there is none.
        /// </returns>
        public int? GetBestPercent(int speedPercent)
        {
            int? best = null;
            foreach (var pass in _history)
            {
                if (pass.IsSingleSpeed && pass.SpeedPercent == speedPercent)
                {
                    best = Math.Max(best ?? 0, pass.Percent);
                }
            }

            return best;
        }
    }
}