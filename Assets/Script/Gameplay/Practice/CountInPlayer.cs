using System;
using System.Collections.Generic;
using System.Linq;
using YARG.Audio.BASS;
using YARG.Core.Audio;
using YARG.Core.Chart;
using YARG.Core.Extensions;
using YARG.Settings;

namespace YARG.Gameplay.Practice
{
    public enum CountInMode
    {
        Off,
        OneBar,
        TwoBars,
    }

    /// <summary>
    /// Plays the count-in clicks before a practice loop. Like <see cref="MetronomeScheduler"/>,
    /// the clicks are mixed into the song, so they are exactly in time at every speed. The music
    /// fades in underneath them.
    /// </summary>
    public sealed class CountInPlayer : IDisposable
    {
        // Used if the player has the regular metronome turned off
        private const MetronomeSample DEFAULT_SAMPLE = MetronomeSample.Sine;

        // The samples are at full scale, so this leaves some room for the music
        private const double MAX_GAIN = 0.8;

        private readonly GameManager _gameManager;
        private readonly SyncTrack _syncTrack;

        private MetronomeSample _sample;
        private BassOneShotChannel _highChannel;
        private BassOneShotChannel _lowChannel;

        public CountInPlayer(GameManager gameManager, SyncTrack syncTrack)
        {
            _gameManager = gameManager;
            _syncTrack = syncTrack;
        }

        /// <summary>
        /// Schedules the clicks for a loop. Call this before seeking to the start of the loop.
        /// </summary>
        /// <returns>The lead-in to use for the seek, in real seconds.</returns>
        public double Prepare(double loopStart)
        {
            var metronome = SettingsManager.Settings.MetronomeSound.Value;
            var timeSignature = _syncTrack.TimeSignatures.LowerBoundElement(loopStart) ??
                _syncTrack.TimeSignatures[0];
            var meter = CountInMeter.Choose(GetMeter(loopStart, timeSignature),
                _syncTrack.TimeSignatures.Select(change => GetMeter(change.Time, change)));

            int bars = SettingsManager.Settings.PracticeCountIn.Value switch
            {
                CountInMode.OneBar  => 1,
                CountInMode.TwoBars => 2,
                _                   => 0,
            };

            var plan = new CountInPlan(
                loopStart,
                bars,
                meter.BeatsPerBar,
                meter.SecondsPerBeat,
                _gameManager.SongSpeed,
                SettingsManager.Settings.PracticeRestartDelay.Value,
                metronome == MetronomeSample.None
                    ? Array.Empty<double>()
                    : _syncTrack.Beatlines.Select(beatline => beatline.Time).ToArray(),
                meter.Time - loopStart);

            if (_gameManager.Mixer is BassSong song)
            {
                song.SetFadeIn(_gameManager.GetAudioPlaybackTime(plan.FadeStart),
                    _gameManager.GetAudioPlaybackTime(plan.FadeEnd));
            }

            if (bars == 0 && _highChannel == null)
            {
                return plan.LeadInSeconds;
            }

            Schedule(metronome == MetronomeSample.None ? DEFAULT_SAMPLE : metronome,
                ToAudioTimes(plan.HighClicks), ToAudioTimes(plan.LowClicks));
            return plan.LeadInSeconds;
        }

        private CountInMeter GetMeter(double time, TimeSignatureChange timeSignature)
        {
            var tempo = _syncTrack.Tempos.LowerBoundElement(time) ?? _syncTrack.Tempos[0];
            return new CountInMeter(time, (int) timeSignature.Numerator,
                tempo.SecondsPerBeat * 4 / timeSignature.Denominator);
        }

        private double[] ToAudioTimes(IReadOnlyList<double> songTimes)
        {
            return songTimes.Select(time => _gameManager.GetAudioPlaybackTime(time)).ToArray();
        }

        private void Schedule(MetronomeSample sample, double[] high, double[] low)
        {
            if (_highChannel == null || _sample != sample)
            {
                Dispose();
                _sample = sample;
                _highChannel = CreateChannel(MetronomePitch.Hi, high);
                _lowChannel = CreateChannel(MetronomePitch.Lo, low);
            }
            else
            {
                _highChannel.UpdateSchedule(high);
                _lowChannel.UpdateSchedule(low);
            }

            double volume = SettingsManager.Settings.PracticeCountInVolume.Value * MAX_GAIN;
            _highChannel.SetVolume(volume);
            _lowChannel.SetVolume(volume);
        }

        private BassOneShotChannel CreateChannel(MetronomePitch pitch, double[] times)
        {
            int channelId = SettingsManager.Settings.OutputChannelMetronome.Value;
            if (channelId == -1)
            {
                channelId = SettingsManager.Settings.OutputChannelDefault.Value;
            }

            var stream = GlobalAudioHandler.CreateMetronomeStream(_sample, pitch);
            return (BassOneShotChannel) _gameManager.Mixer.CreateOneShotChannel(stream, times,
                outputChannel: GlobalAudioHandler.CreateOutputChannel(channelId));
        }

        public void Dispose()
        {
            _highChannel?.Dispose();
            _lowChannel?.Dispose();
            _highChannel = null;
            _lowChannel = null;
        }
    }
}