using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using YARG.Core.Chart;
using YARG.Core.Logging;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Player;
using YARG.Helpers;
using YARG.Settings;

namespace YARG.Gameplay.Practice
{
    /// <summary>
    /// Connects the practice mode to loop scoring, automatic speed, the count-in and mastery.
    /// Scoring follows the first drums player who isn't a bot. Without one, only the count-in
    /// does anything.
    /// </summary>
    public sealed class RiffRepeaterSession : IDisposable
    {
        private const float BANNER_SECONDS = 2.5f;

        private readonly GameManager _gameManager;
        private readonly PracticeHud _hud;
        private readonly SongChart _chart;
        private readonly CountInPlayer _countIn;
        private readonly AutoSpeedController _autoSpeed = new(GetAutoSpeedOptions());
        private readonly MissedNotes _missedNotes = new();
        private readonly MasteryStore _mastery = new(
            Path.Combine(PathHelper.PersistentDataPath, "practice", "mastery.json"));

        private DrumsPlayer _player;
        private DrumPassRecorder _recorder;
        private PracticeStatsTracker _tracker;
        private string _chartKey;
        private bool _hasAppliedStartSpeed;

        private TextMeshProUGUI _banner;
        private float _bannerEndTime;

        private int SpeedPercent => Mathf.RoundToInt(_gameManager.SongSpeed * 100);

        public RiffRepeaterSession(GameManager gameManager, SongChart chart, PracticeHud hud)
        {
            _gameManager = gameManager;
            _chart = chart;
            _hud = hud;
            _countIn = new CountInPlayer(gameManager, chart.SyncTrack);

            _mastery.Load();
            if (_mastery.LoadProblem != null)
            {
                YargLogger.LogFormatWarning("Could not load practice mastery: {0}", _mastery.LoadProblem);
            }
        }

        /// <summary>
        /// Call after the players have been given a new loop, and before seeking to its start.
        /// </summary>
        public void OnLoopChanged(uint tickStart, uint tickEnd)
        {
            if (!FindPlayer())
            {
                return;
            }

            if (!_hasAppliedStartSpeed)
            {
                _hasAppliedStartSpeed = true;
                if (SettingsManager.Settings.PracticeAutoSpeed.Value)
                {
                    SetSpeed(SettingsManager.Settings.PracticeAutoSpeedStart.Value);
                }
            }

            var sections = _chart.Sections
                .Select(section => new ChartSection(section.Name, section.Tick, section.TickEnd))
                .ToArray();
            var loop = new PracticeLoop(sections, DrumPassRecorder.GetNotes(_player), tickStart, tickEnd);

            if (_tracker == null)
            {
                _tracker = new PracticeStatsTracker(loop, SpeedPercent);
                _recorder = new DrumPassRecorder(_gameManager, _player, _tracker, _missedNotes);
            }
            else
            {
                _tracker.SetLoop(loop, SpeedPercent);
            }

            _autoSpeed.Reset();
            _recorder.Attach();
        }

        /// <summary>
        /// Call at the loop point and on manual restarts, before the engines are reset.
        /// </summary>
        public void OnRestart()
        {
            if (_tracker == null)
            {
                return;
            }

            _recorder.RecordSilentHits();

            // Restarting early throws the pass away. Restarting after the last note doesn't, so
            // there is no need to wait for the end of the loop. Don't compare the time with B
            // here: the last section of a song can end slightly after the song does.
            if (_tracker.AllNotesResolved)
            {
                FinishPass();
            }

            _tracker.BeginPass(SpeedPercent);
            _recorder.BeginPass();
        }

        private void FinishPass()
        {
            var pass = _tracker.EndPass();
            if (pass == null)
            {
                return;
            }

            int? newSpeed = null;
            if (SettingsManager.Settings.PracticeAutoSpeed.Value)
            {
                _autoSpeed.Options = GetAutoSpeedOptions();
                newSpeed = _autoSpeed.OnPassFinished(pass);
            }

            if (_mastery.Record(_chartKey, pass))
            {
                SaveMastery();
            }

            ShowBanner(RiffRepeaterText.GetBanner(pass, _tracker.GetBestPercent(pass.SpeedPercent), newSpeed));

            if (newSpeed is { } speed)
            {
                SetSpeed(speed);
                _hud.ResetStats();
            }
        }

        /// <summary>Call after the player changes the speed.</summary>
        public void OnManualSpeedChange()
        {
            _tracker?.RecordSpeedChange(SpeedPercent);
            _autoSpeed.Reset();
        }

        /// <summary>
        /// Schedules the count-in. Call this right before seeking to the start of the loop.
        /// </summary>
        /// <returns>The lead-in to seek with, in real seconds.</returns>
        public double PrepareLeadIn(double loopStart)
        {
            return _countIn.Prepare(loopStart);
        }

        public void Update()
        {
            if (_banner != null && _banner.gameObject.activeSelf && Time.time >= _bannerEndTime)
            {
                _banner.gameObject.SetActive(false);
            }
        }

        /// <returns>Whether to point out a note because the player missed it earlier.</returns>
        public bool ShouldHighlight(DrumsPlayer player, DrumNote note)
        {
            return player == _player && SettingsManager.Settings.PracticeHighlightMisses.Value &&
                _missedNotes.Contains(note.Tick, note.Pad);
        }

        /// <returns>Text for the practice section list, or an empty string.</returns>
        public string GetMasteryLabel(int sectionIndex)
        {
            return FindPlayer() && GetMastery(sectionIndex) is { } best
                ? RiffRepeaterText.GetMastery(best)
                : string.Empty;
        }

        /// <returns>Text for the practice pause menu, or an empty string.</returns>
        public string GetPauseSummary()
        {
            return _tracker == null
                ? string.Empty
                : RiffRepeaterText.GetPauseSummary(_tracker, _player.Player.Profile.CurrentInstrument, GetMastery);
        }

        private MasteryBest? GetMastery(int sectionIndex)
        {
            return _mastery.Get(_chartKey, sectionIndex)?.GetBest();
        }

        private bool FindPlayer()
        {
            if (_player != null)
            {
                return true;
            }

            _player = _gameManager.Players?.OfType<DrumsPlayer>()
                .FirstOrDefault(player => !player.Player.Profile.IsBot);
            if (_player == null)
            {
                return false;
            }

            var profile = _player.Player.Profile;
            _chartKey = MasteryStore.GetChartKey(_gameManager.Song.Hash.ToString(),
                profile.CurrentInstrument.ToString(), profile.CurrentDifficulty.ToString());
            return true;
        }

        private void SetSpeed(int percent)
        {
            // The caller seeks right after this, which rebuilds the playback
            _gameManager.AdjustSongSpeedInPlace(percent / 100f - _gameManager.SongSpeed);
        }

        private void SaveMastery()
        {
            try
            {
                _mastery.Save();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                YargLogger.LogException(ex, "Could not save practice mastery");
            }
        }

        private void ShowBanner(string text)
        {
            if (_banner == null)
            {
                _banner = _hud.CreateRiffRepeaterBanner();
            }

            _banner.text = text;
            _banner.gameObject.SetActive(true);
            _bannerEndTime = Time.time + BANNER_SECONDS;
        }

        private static AutoSpeedOptions GetAutoSpeedOptions()
        {
            var settings = SettingsManager.Settings;
            return new AutoSpeedOptions(
                settings.PracticeAutoSpeedStart.Value,
                settings.PracticeAutoSpeedStep.Value,
                settings.PracticeAutoSpeedTarget.Value,
                settings.PracticeAutoSpeedThreshold.Value,
                settings.PracticeAutoSpeedPasses.Value,
                settings.PracticeAutoSpeedFails.Value);
        }

        public void Dispose()
        {
            _recorder?.Dispose();
            _countIn.Dispose();
        }
    }
}