#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace YARG.Gameplay.Practice
{
    public enum MasteryLevel
    {
        None,
        Learning,
        Close,
        Learned,
        Perfect,
    }

    /// <summary>The best result of a section, and the speed it was reached at.</summary>
    public readonly struct MasteryBest
    {
        public readonly int Percent;
        public readonly int SpeedPercent;

        public MasteryBest(int percent, int speedPercent)
        {
            Percent = percent;
            SpeedPercent = speedPercent;
        }

        public MasteryLevel Level => MasteryStore.GetLevel(Percent);
    }

    public sealed class SectionMastery
    {
        [JsonProperty("name")]
        public string Name = string.Empty;

        /// <summary>Best percentage per speed bucket.</summary>
        [JsonProperty("best")]
        public SortedDictionary<int, int> Best = new();

        [JsonProperty("lastPlayed")]
        public DateTime LastPlayed;

        [JsonProperty("passes")]
        public int Passes;

        /// <summary>
        /// The fastest speed the section has been learned at, or if it hasn't been learned at
        /// any speed yet, the highest percentage.
        /// </summary>
        public MasteryBest? GetBest()
        {
            MasteryBest? best = null;
            foreach (var (speed, percent) in Best)
            {
                // Speeds are in ascending order, so ties go to the faster one
                if (percent >= MasteryStore.LEARNED_PERCENT || best is not { } current || percent >= current.Percent)
                {
                    best = new MasteryBest(percent, speed);
                }
            }

            return best;
        }
    }

    /// <summary>
    /// Remembers the best practice result of every section in a JSON file. This is separate from
    /// the score database on purpose: practice must never affect real scores.
    /// </summary>
    public sealed class MasteryStore
    {
        public const int CURRENT_VERSION = 1;
        public const int LEARNED_PERCENT = 90;

        private const int CLOSE_PERCENT = 70;
        private const int MIN_BUCKET = 10;
        private const int MAX_BUCKET = 100;

        private sealed class FileContents
        {
            [JsonProperty("version")]
            public int Version = CURRENT_VERSION;

            /// <summary>Chart key, then the index of the section in the chart.</summary>
            [JsonProperty("charts")]
            public Dictionary<string, SortedDictionary<int, SectionMastery>> Charts = new();
        }

        private readonly string _path;
        private readonly Func<DateTime> _now;
        private FileContents _contents = new();

        /// <summary>
        /// Set when the file could not be used. <see cref="Save"/> does nothing if it could
        /// destroy data that this version can't read.
        /// </summary>
        public string? LoadProblem { get; private set; }

        public bool IsReadOnly { get; private set; }

        public MasteryStore(string path, Func<DateTime>? now = null)
        {
            _path = path;
            _now = now ?? (() => DateTime.UtcNow);
        }

        /// <param name="songHash">Hash of the song.</param>
        /// <param name="instrument">Name of the instrument.</param>
        /// <param name="difficulty">Name of the difficulty.</param>
        public static string GetChartKey(string songHash, string instrument, string difficulty)
        {
            return $"{songHash}|{instrument}|{difficulty}";
        }

        /// <summary>
        /// Rounds down to steps of 10%, so a result never claims a faster speed than was played.
        /// </summary>
        public static int GetSpeedBucket(int speedPercent)
        {
            return Math.Clamp(speedPercent / 10 * 10, MIN_BUCKET, MAX_BUCKET);
        }

        public static MasteryLevel GetLevel(int percent)
        {
            return percent switch
            {
                >= 100             => MasteryLevel.Perfect,
                >= LEARNED_PERCENT => MasteryLevel.Learned,
                >= CLOSE_PERCENT   => MasteryLevel.Close,
                _                  => MasteryLevel.Learning,
            };
        }

        public SectionMastery? Get(string chartKey, int sectionIndex)
        {
            return _contents.Charts.TryGetValue(chartKey, out var sections) &&
                sections.TryGetValue(sectionIndex, out var mastery)
                ? mastery
                : null;
        }

        /// <summary>
        /// Adds the sections that were played in full to the records. Does not write the file.
        /// </summary>
        /// <returns>Whether anything was recorded.</returns>
        public bool Record(string chartKey, PassResult pass)
        {
            if (!pass.IsSingleSpeed)
            {
                return false;
            }

            bool recorded = false;
            int bucket = GetSpeedBucket(pass.SpeedPercent);
            foreach (var result in pass.Sections)
            {
                if (!result.Section.IsWhole)
                {
                    continue;
                }

                if (!_contents.Charts.TryGetValue(chartKey, out var sections))
                {
                    sections = new SortedDictionary<int, SectionMastery>();
                    _contents.Charts.Add(chartKey, sections);
                }

                if (!sections.TryGetValue(result.Section.Index, out var mastery))
                {
                    mastery = new SectionMastery();
                    sections.Add(result.Section.Index, mastery);
                }

                mastery.Best.TryGetValue(bucket, out int best);
                mastery.Best[bucket] = Math.Max(best, result.Notes.Percent);
                mastery.Name = result.Section.Name;
                mastery.LastPlayed = _now();
                mastery.Passes++;
                recorded = true;
            }

            return recorded;
        }

        /// <summary>
        /// Loads the file. A damaged file is kept as a backup and replaced by an empty store.
        /// </summary>
        public void Load()
        {
            _contents = new FileContents();
            LoadProblem = null;
            IsReadOnly = false;

            if (!File.Exists(_path))
            {
                return;
            }

            string json;
            try
            {
                json = File.ReadAllText(_path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The file may be fine, so don't replace it
                LoadProblem = ex.Message;
                IsReadOnly = true;
                return;
            }

            try
            {
                var root = JObject.Parse(json);
                int version = root.Value<int?>("version") ?? throw new JsonException("There is no version.");
                if (version > CURRENT_VERSION)
                {
                    LoadProblem = $"The file is from a newer version ({version}).";
                    IsReadOnly = true;
                    return;
                }

                Migrate(root, version);
                var contents = root.ToObject<FileContents>();
                if (contents?.Charts == null || contents.Charts.Values.Any(chart =>
                    chart == null || chart.Values.Any(section => section?.Best == null)))
                {
                    throw new JsonException("Some data is missing.");
                }

                _contents = contents;
            }
            catch (Exception ex) when (ex is JsonException or FormatException or OverflowException
                or InvalidCastException or ArgumentException)
            {
                LoadProblem = ex.Message;
                BackUpDamagedFile();
            }
        }

        /// <summary>
        /// Upgrades older files one version at a time. Version 1 is the first, so there is
        /// nothing to do yet: add <c>if (version &lt; 2) { ... }</c> here for version 2.
        /// </summary>
        private static void Migrate(JObject root, int version)
        {
            if (version < 1)
            {
                throw new JsonException($"Unknown version {version}.");
            }

            root["version"] = CURRENT_VERSION;
        }

        private void BackUpDamagedFile()
        {
            try
            {
                string backup = $"{_path}.{_now():yyyyMMddHHmmss}.bak";
                File.Copy(_path, backup, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                IsReadOnly = true;
            }
        }

        /// <summary>
        /// Writes to a temporary file first, so a crash can't leave a half-written file behind.
        /// </summary>
        public void Save()
        {
            if (IsReadOnly)
            {
                return;
            }

            string? directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonConvert.SerializeObject(_contents, Formatting.Indented));
            if (File.Exists(_path))
            {
                File.Replace(temporary, _path, null);
            }
            else
            {
                File.Move(temporary, _path);
            }
        }
    }
}