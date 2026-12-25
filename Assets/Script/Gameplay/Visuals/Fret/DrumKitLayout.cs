#nullable enable
using System.Collections.Generic;

namespace YARG.Gameplay.Visuals
{
    public enum KitLane
    {
        Snare,
        Tom,
        Cymbal,
        Kick
    }

    /// <summary>
    /// Lane placement that resembles a drum kit: equally wide lanes, with a gap around everything but adjacent toms.
    /// Doesn't use Unity, so that it can be tested alone.
    /// </summary>
    public sealed class DrumKitLayout
    {
        // In the same unit as the track width, which is 2
        public const float GAP = 0.075f;

        private readonly float[] _centers;

        public float LaneWidth { get; }

        /// <summary>
        /// The width of a lane, relative to a lane without any gaps.
        /// </summary>
        public float LaneScale { get; }

        /// <param name="lanes">The lanes as shown, from left to right.</param>
        public DrumKitLayout(IReadOnlyList<KitLane> lanes, float trackWidth)
        {
            int gaps = 0;
            for (int i = 1; i < lanes.Count; i++)
            {
                if (HasGap(lanes[i - 1], lanes[i]))
                {
                    gaps++;
                }
            }

            LaneWidth = (trackWidth - gaps * GAP) / lanes.Count;
            LaneScale = LaneWidth * lanes.Count / trackWidth;

            _centers = new float[lanes.Count];
            float left = -trackWidth / 2f;
            for (int i = 0; i < lanes.Count; i++)
            {
                if (i > 0 && HasGap(lanes[i - 1], lanes[i]))
                {
                    left += GAP;
                }

                _centers[i] = left + LaneWidth / 2f;
                left += LaneWidth;
            }
        }

        /// <summary>
        /// The center of a lane, where 0 is the center of the track.
        /// </summary>
        public float GetCenter(int position) => _centers[position];

        private static bool HasGap(KitLane left, KitLane right) => left != KitLane.Tom || right != KitLane.Tom;
    }
}
