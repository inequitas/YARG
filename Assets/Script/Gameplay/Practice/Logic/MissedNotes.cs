#nullable enable
using System.Collections.Generic;

namespace YARG.Gameplay.Practice
{
    /// <summary>
    /// Remembers which notes were missed, until they have been hit a few times in a row.
    /// Kept for the whole song, so changing the loop doesn't lose anything.
    /// </summary>
    public sealed class MissedNotes
    {
        /// <summary>How many hits in a row clear a missed note.</summary>
        public const int HITS_TO_CLEAR = 2;

        // The number of hits that each missed note still needs
        private readonly Dictionary<(uint Tick, int Lane), int> _hitsNeeded = new();

        public bool Contains(uint tick, int lane) => _hitsNeeded.ContainsKey((tick, lane));

        public void RecordMiss(uint tick, int lane)
        {
            _hitsNeeded[(tick, lane)] = HITS_TO_CLEAR;
        }

        public void RecordHit(uint tick, int lane)
        {
            if (!_hitsNeeded.TryGetValue((tick, lane), out int needed))
            {
                return;
            }

            if (needed <= 1)
            {
                _hitsNeeded.Remove((tick, lane));
            }
            else
            {
                _hitsNeeded[(tick, lane)] = needed - 1;
            }
        }
    }
}
