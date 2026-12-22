#nullable enable
using System;
using System.Collections.Generic;

namespace YARG.Gameplay.Practice
{
    /// <summary>
    /// The count-in clicks before a practice loop, and how much earlier playback has to start.
    /// </summary>
    public sealed class CountInPlan
    {
        /// <summary>Real seconds between the start of playback and the first click.</summary>
        public const double PADDING = 0.25;

        // Clicks closer than this to a metronome beat would sound doubled
        private const double SAME_BEAT_SECONDS = 0.02;

        /// <summary>Song times of the first beat of every bar.</summary>
        public IReadOnlyList<double> HighClicks { get; }

        /// <summary>Song times of all other beats.</summary>
        public IReadOnlyList<double> LowClicks { get; }

        /// <summary>Real seconds to start playback before the loop.</summary>
        public double LeadInSeconds { get; }

        /// <param name="loopStart">Song time of position A.</param>
        /// <param name="bars">Number of bars to count, or 0 for no count-in.</param>
        /// <param name="beatsPerBar">Beats per bar at A.</param>
        /// <param name="secondsPerBeat">Length of a beat at A, at full speed.</param>
        /// <param name="speed">Playback speed, where 1 is full speed.</param>
        /// <param name="minimumLeadIn">The lead-in in real seconds to use if it is longer.</param>
        /// <param name="metronomeTimes">
        /// Song times that the regular metronome already clicks at, in order.
        /// </param>
        public CountInPlan(double loopStart, int bars, int beatsPerBar, double secondsPerBeat, double speed,
            double minimumLeadIn, IReadOnlyList<double> metronomeTimes)
        {
            var high = new List<double>();
            var low = new List<double>();
            int beats = bars * beatsPerBar;
            for (int i = 0; i < beats; i++)
            {
                double time = loopStart - (beats - i) * secondsPerBeat;
                if (Contains(metronomeTimes, time))
                {
                    continue;
                }

                (i % beatsPerBar == 0 ? high : low).Add(time);
            }

            HighClicks = high;
            LowClicks = low;
            LeadInSeconds = beats == 0
                ? minimumLeadIn
                : Math.Max(minimumLeadIn, beats * secondsPerBeat / speed + PADDING);
        }

        private static bool Contains(IReadOnlyList<double> times, double time)
        {
            foreach (double other in times)
            {
                if (Math.Abs(other - time) < SAME_BEAT_SECONDS)
                {
                    return true;
                }

                if (other > time)
                {
                    break;
                }
            }

            return false;
        }
    }
}