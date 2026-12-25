#nullable enable
using System.Collections.Generic;

namespace YARG.Gameplay.Practice
{
    /// <summary>
    /// What to count in a practice loop with: the length of a bar and a beat, and the downbeat to count to.
    /// </summary>
    public readonly struct CountInMeter
    {
        // Charts often start with a pickup or filler bar of 1 or 2 beats. Counting in with that
        // would only give a click or two.
        private const int MIN_BEATS = 3;
        private const int DEFAULT_BEATS = 4;

        /// <summary>Song time that the meter starts at, or that the count-in leads to.</summary>
        public double Time { get; }
        public int BeatsPerBar { get; }

        /// <summary>Length of a beat at full speed.</summary>
        public double SecondsPerBeat { get; }

        public CountInMeter(double time, int beatsPerBar, double secondsPerBeat)
        {
            Time = time;
            BeatsPerBar = beatsPerBar;
            SecondsPerBeat = secondsPerBeat;
        }

        /// <param name="atLoopStart">The meter at the start of the loop.</param>
        /// <param name="changes">The time signature changes of the song, in order.</param>
        public static CountInMeter Choose(CountInMeter atLoopStart, IEnumerable<CountInMeter> changes)
        {
            if (atLoopStart.BeatsPerBar >= MIN_BEATS)
            {
                return atLoopStart;
            }

            // Count to the first full bar, if the loop only starts with a pickup
            double latest = atLoopStart.Time + DEFAULT_BEATS * atLoopStart.SecondsPerBeat;
            foreach (var change in changes)
            {
                if (change.Time > latest)
                {
                    break;
                }

                if (change.Time > atLoopStart.Time && change.BeatsPerBar >= MIN_BEATS)
                {
                    return change;
                }
            }

            return new CountInMeter(atLoopStart.Time, DEFAULT_BEATS, atLoopStart.SecondsPerBeat);
        }
    }
}
