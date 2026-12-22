#nullable enable
using System.Collections.Generic;

namespace YARG.Gameplay.Practice
{
    /// <summary>A named section of the whole chart, in ticks. The end tick is exclusive.</summary>
    public readonly struct ChartSection
    {
        public readonly string Name;
        public readonly uint   Tick;
        public readonly uint   TickEnd;

        public ChartSection(string name, uint tick, uint tickEnd)
        {
            Name = name;
            Tick = tick;
            TickEnd = tickEnd;
        }
    }

    /// <summary>A single scoreable note. Each note of a chord is its own entry.</summary>
    public readonly struct ChartNote
    {
        public readonly uint Tick;
        public readonly int  Lane;

        public ChartNote(uint tick, int lane)
        {
            Tick = tick;
            Lane = lane;
        }
    }

    /// <summary>The part of a chart section that lies inside the practice loop.</summary>
    public sealed class LoopSection
    {
        /// <summary>Index of the section in the whole chart.</summary>
        public int Index { get; }
        public string Name { get; }
        public int NoteCount { get; }

        /// <summary>
        /// Whether every note of the section is in the loop. Only these count towards mastery,
        /// otherwise looping two easy bars would mark the whole section as learned.
        /// </summary>
        public bool IsWhole { get; }

        public LoopSection(int index, string name, int noteCount, bool isWhole)
        {
            Index = index;
            Name = name;
            NoteCount = noteCount;
            IsWhole = isWhole;
        }
    }

    /// <summary>
    /// The notes between A and B, split by section and lane.
    /// </summary>
    public sealed class PracticeLoop
    {
        /// <summary>Section index of notes that come before the first section of the chart.</summary>
        public const int NO_SECTION = -1;

        private readonly IReadOnlyList<ChartSection> _chartSections;

        public IReadOnlyList<LoopSection> Sections { get; }
        public IReadOnlyDictionary<int, int> LaneNoteCounts { get; }
        public int NoteCount { get; }

        /// <param name="sections">Every section of the chart, ordered by tick.</param>
        /// <param name="notes">Every scoreable note of the chart.</param>
        /// <param name="tickStart">Position A, inclusive.</param>
        /// <param name="tickEnd">Position B, exclusive.</param>
        public PracticeLoop(IReadOnlyList<ChartSection> sections, IEnumerable<ChartNote> notes,
            uint tickStart, uint tickEnd)
        {
            _chartSections = sections;

            var inLoop = new int[sections.Count];
            var inChart = new int[sections.Count];
            var lanes = new SortedDictionary<int, int>();

            foreach (var note in notes)
            {
                int section = FindSection(note.Tick);
                bool isInLoop = note.Tick >= tickStart && note.Tick < tickEnd;

                if (section != NO_SECTION)
                {
                    inChart[section]++;
                    if (isInLoop)
                    {
                        inLoop[section]++;
                    }
                }

                if (isInLoop)
                {
                    lanes.TryGetValue(note.Lane, out int count);
                    lanes[note.Lane] = count + 1;
                    NoteCount++;
                }
            }

            var loopSections = new List<LoopSection>();
            for (int i = 0; i < sections.Count; i++)
            {
                if (inLoop[i] > 0)
                {
                    loopSections.Add(new LoopSection(i, sections[i].Name, inLoop[i], inLoop[i] == inChart[i]));
                }
            }

            Sections = loopSections;
            LaneNoteCounts = lanes;
        }

        /// <returns>
        /// The index of the section containing the tick, or <see cref="NO_SECTION"/>.
        /// </returns>
        public int FindSection(uint tick)
        {
            int low = 0;
            int high = _chartSections.Count - 1;
            int found = NO_SECTION;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (_chartSections[middle].Tick <= tick)
                {
                    found = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return found;
        }
    }
}