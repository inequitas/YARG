using System;
using Cysharp.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Assets.Script.Helpers;
using YARG.Core;
using YARG.Core.Chart;
using YARG.Localization;

namespace YARG.Gameplay.Practice
{
    /// <summary>
    /// The text that Riff Repeater adds to the practice UI. The text objects are copies of
    /// existing ones, so no prefab or scene has to change.
    /// </summary>
    public static class RiffRepeaterText
    {
        private const string KEY = "Gameplay.Practice.RiffRepeater";
        private const int    MAX_PAUSE_PASSES = 8;
        private const int    MAX_BANNER_SECTIONS = 6;

        /// <summary>Copies a text object, including its font, to a fixed place on the UI.</summary>
        public static TextMeshProUGUI CreateText(TextMeshProUGUI template, Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
        {
            var text = UnityEngine.Object.Instantiate(template, parent, false);
            text.name = name;
            text.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            text.enableAutoSizing = false;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = Color.white;
            text.richText = true;
            text.raycastTarget = false;
            text.text = string.Empty;
            return text;
        }

        public static string GetBanner(PassResult pass, int? best, int? newSpeed)
        {
            using var builder = ZString.CreateStringBuilder();
            builder.Append(Localize.KeyFormat((KEY, "Pass"), pass.Number));
            builder.Append(" · ");
            builder.Append(Colored(pass.Percent));
            if (best is { } bestPercent)
            {
                builder.Append(" · ");
                builder.Append(Localize.KeyFormat((KEY, "Best"), Localize.Percent(bestPercent / 100f)));
            }

            builder.Append(" · ");
            builder.Append(Localize.KeyFormat((KEY, "Speed"), Localize.Percent(pass.SpeedPercent / 100f)));

            if (pass.Sections.Count > 1)
            {
                builder.Append("\n<size=70%>");
                for (int i = 0; i < Math.Min(pass.Sections.Count, MAX_BANNER_SECTIONS); i++)
                {
                    var section = pass.Sections[i];
                    builder.Append(i == 0 ? string.Empty : "   ");
                    builder.Append(PracticeSectionHelper.ParseSectionName(section.Section.Name));
                    builder.Append(' ');
                    builder.Append(Colored(section.Notes.Percent));
                }

                if (pass.Sections.Count > MAX_BANNER_SECTIONS)
                {
                    builder.Append(" …");
                }

                builder.Append("</size>");
            }

            if (newSpeed is { } speed)
            {
                builder.Append('\n');
                builder.Append(Localize.KeyFormat(
                    (KEY, speed > pass.SpeedPercent ? "SpeedUp" : "SlowDown"), Localize.Percent(speed / 100f)));
            }

            return builder.ToString();
        }

        /// <summary>The pass history, sections and lanes shown in the pause menu.</summary>
        public static string GetPauseSummary(PracticeStatsTracker tracker, Instrument instrument,
            Func<int, MasteryBest?> getMastery)
        {
            var history = tracker.History;
            if (history.Count == 0)
            {
                return string.Empty;
            }

            using var builder = ZString.CreateStringBuilder();
            AppendHeader("LastPasses");
            for (int i = Math.Max(0, history.Count - MAX_PAUSE_PASSES); i < history.Count; i++)
            {
                builder.Append(Localize.KeyFormat((KEY, "PassLine"), history[i].Number, Colored(history[i].Percent),
                    Localize.Percent(history[i].SpeedPercent / 100f)));
                builder.Append('\n');
            }

            var last = history[^1];
            builder.Append(Localize.KeyFormat((KEY, "Details"), last.Misses, last.Overhits, last.LongestStreak));
            builder.Append('\n');

            AppendHeader("Sections");
            foreach (var section in last.Sections)
            {
                int today = 0;
                foreach (var pass in history)
                {
                    foreach (var other in pass.Sections)
                    {
                        if (other.Section.Index == section.Section.Index)
                        {
                            today = Math.Max(today, other.Notes.Percent);
                        }
                    }
                }

                builder.Append(PracticeSectionHelper.ParseSectionName(section.Section.Name));
                builder.Append(": ");
                builder.Append(Localize.KeyFormat((KEY, "Today"), Colored(today)));
                if (getMastery(section.Section.Index) is { } best)
                {
                    builder.Append(", ");
                    builder.Append(GetMastery(best));
                }

                builder.Append('\n');
            }

            AppendHeader("Lanes");
            var weakest = last.GetWeakestLane();
            foreach (var lane in last.Lanes)
            {
                string line = Localize.KeyFormat((KEY, "LaneLine"), GetLaneName(instrument, lane.Lane),
                    Colored(lane.Notes.Percent), GetTiming(lane));
                builder.Append(lane == weakest ? $"<b>{line}</b>" : line);
                builder.Append('\n');
            }

            return builder.ToString();

            void AppendHeader(string key)
            {
                builder.Append("\n<b>");
                builder.Append(Localize.Key(KEY, key));
                builder.Append("</b>\n");
            }
        }

        public static string GetMastery(MasteryBest best)
        {
            return $"<color={GetColor(best.Percent)}>" + Localize.KeyFormat((KEY, "Mastery"),
                Localize.Percent(best.Percent / 100f), Localize.Percent(best.SpeedPercent / 100f)) + "</color>";
        }

        private static string GetTiming(LaneResult lane)
        {
            if (lane.AverageOffsetMs is not { } average || lane.SpreadMs is not { } spread)
            {
                return string.Empty;
            }

            int offset = (int) Math.Round(average);
            string key = offset switch
            {
                > 0 => "Late",
                < 0 => "Early",
                _   => "OnTime",
            };
            return Localize.KeyFormat((KEY, key), Math.Abs(offset), (int) Math.Round(spread));
        }

        private static string GetLaneName(Instrument instrument, int lane)
        {
            string name = instrument == Instrument.FiveLaneDrums
                ? ((FiveLaneDrumPad) lane).ToString()
                : ((FourLaneDrumPad) lane).ToString();
            string set = instrument == Instrument.FiveLaneDrums ? "FiveLane" : "FourLane";
            return Localize.Key(KEY, "Lane", set, name);
        }

        private static string Colored(int percent)
        {
            return $"<color={GetColor(percent)}>{Localize.Percent(percent / 100f)}</color>";
        }

        private static string GetColor(int percent)
        {
            return MasteryStore.GetLevel(percent) switch
            {
                MasteryLevel.Perfect => "#FFD54A",
                MasteryLevel.Learned => "#5FD96B",
                MasteryLevel.Close   => "#FF9F43",
                _                    => "#FF5D5D",
            };
        }
    }
}