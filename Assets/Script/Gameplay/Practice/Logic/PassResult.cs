#nullable enable
using System;
using System.Collections.Generic;

namespace YARG.Gameplay.Practice
{
    /// <summary>Notes hit out of a total.</summary>
    public readonly struct HitCount
    {
        public readonly int Hit;
        public readonly int Total;

        public HitCount(int hit, int total)
        {
            Hit = hit;
            Total = total;
        }

        /// <summary>
        /// Whole percentage, rounded down like the rest of the practice HUD, so that 100 always
        /// means every note was hit.
        /// </summary>
        public int Percent => Total == 0 ? 0 : (int) ((long) Hit * 100 / Total);
    }

    public sealed class SectionResult
    {
        public LoopSection Section { get; }
        public HitCount Notes { get; }

        public SectionResult(LoopSection section, HitCount notes)
        {
            Section = section;
            Notes = notes;
        }
    }

    public sealed class LaneResult
    {
        public int Lane { get; }
        public HitCount Notes { get; }

        /// <summary>
        /// Average hit offset in real milliseconds; positive is late. Null without timed hits.
        /// </summary>
        public double? AverageOffsetMs { get; }

        /// <summary>Standard deviation of the hit offset in milliseconds.</summary>
        public double? SpreadMs { get; }

        public LaneResult(int lane, HitCount notes, double? averageOffsetMs, double? spreadMs)
        {
            Lane = lane;
            Notes = notes;
            AverageOffsetMs = averageOffsetMs;
            SpreadMs = spreadMs;
        }
    }

    /// <summary>The result of playing the practice loop once, from A to B.</summary>
    public sealed class PassResult
    {
        /// <summary>1-based number of this pass within the current loop.</summary>
        public int Number { get; }
        public int SpeedPercent { get; }
        public HitCount Notes { get; }
        public int Overhits { get; }
        public int LongestStreak { get; }
        public IReadOnlyList<SectionResult> Sections { get; }
        public IReadOnlyList<LaneResult> Lanes { get; }

        /// <summary>
        /// Whether the whole pass was played at <see cref="SpeedPercent"/>. Mixed-speed passes
        /// are shown, but never count for mastery or automatic speed changes.
        /// </summary>
        public bool IsSingleSpeed { get; }

        public int Percent => Notes.Percent;
        public int Misses => Notes.Total - Notes.Hit;

        public PassResult(int number, int speedPercent, HitCount notes, int overhits, int longestStreak,
            IReadOnlyList<SectionResult> sections, IReadOnlyList<LaneResult> lanes, bool isSingleSpeed)
        {
            Number = number;
            SpeedPercent = speedPercent;
            Notes = notes;
            Overhits = overhits;
            LongestStreak = longestStreak;
            Sections = sections;
            Lanes = lanes;
            IsSingleSpeed = isSingleSpeed;
        }

        /// <returns>The lane with the lowest percentage, or null if every lane is perfect.</returns>
        public LaneResult? GetWeakestLane()
        {
            LaneResult? weakest = null;
            foreach (var lane in Lanes)
            {
                if (lane.Notes.Hit == lane.Notes.Total)
                {
                    continue;
                }

                // Cross-multiplied to compare the exact ratios
                if (weakest == null || (long) lane.Notes.Hit * weakest.Notes.Total <
                    (long) weakest.Notes.Hit * lane.Notes.Total)
                {
                    weakest = lane;
                }
            }

            return weakest;
        }
    }
}