#nullable enable
using System;

namespace YARG.Gameplay.Practice
{
    /// <summary>All speeds are whole percentages.</summary>
    public readonly struct AutoSpeedOptions
    {
        public readonly int StartPercent;
        public readonly int StepPercent;
        public readonly int TargetPercent;

        /// <summary>The percentage of notes to hit for a pass to succeed.</summary>
        public readonly int ThresholdPercent;

        /// <summary>How many passes in a row must succeed before speeding up.</summary>
        public readonly int PassesToSpeedUp;

        /// <summary>
        /// How many passes in a row must fail before slowing down, or 0 to never slow down.
        /// </summary>
        public readonly int FailsToSlowDown;

        public AutoSpeedOptions(int startPercent, int stepPercent, int targetPercent, int thresholdPercent,
            int passesToSpeedUp, int failsToSlowDown)
        {
            StartPercent = startPercent;
            StepPercent = stepPercent;
            TargetPercent = targetPercent;
            ThresholdPercent = thresholdPercent;
            PassesToSpeedUp = passesToSpeedUp;
            FailsToSlowDown = failsToSlowDown;
        }
    }

    /// <summary>
    /// Decides the speed of the next pass from the result of the last one. It is only asked at
    /// the loop point, so the speed never changes in the middle of a pass.
    /// </summary>
    public sealed class AutoSpeedController
    {
        private int _successes;
        private int _fails;

        public AutoSpeedOptions Options { get; set; }

        public AutoSpeedController(AutoSpeedOptions options)
        {
            Options = options;
        }

        /// <summary>Forgets the current run of passes, such as after a manual speed change.</summary>
        public void Reset()
        {
            _successes = 0;
            _fails = 0;
        }

        /// <returns>The new speed in percent, or null to keep the current one.</returns>
        public int? OnPassFinished(PassResult pass)
        {
            if (!pass.IsSingleSpeed)
            {
                Reset();
                return null;
            }

            int speed = pass.SpeedPercent;
            if (pass.Percent >= Options.ThresholdPercent)
            {
                _fails = 0;
                _successes++;
                if (_successes < Options.PassesToSpeedUp || speed >= Options.TargetPercent)
                {
                    return null;
                }

                Reset();
                return Math.Min(speed + Options.StepPercent, Options.TargetPercent);
            }

            _successes = 0;
            _fails++;
            if (Options.FailsToSlowDown <= 0 || _fails < Options.FailsToSlowDown || speed <= Options.StartPercent)
            {
                return null;
            }

            Reset();
            return Math.Max(speed - Options.StepPercent, Options.StartPercent);
        }
    }
}