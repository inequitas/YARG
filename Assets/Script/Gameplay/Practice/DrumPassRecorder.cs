using System;
using System.Collections.Generic;
using YARG.Core.Chart;
using YARG.Core.Engine.Drums;
using YARG.Gameplay.Player;

namespace YARG.Gameplay.Practice
{
    /// <summary>
    /// Forwards what happens in a drums engine to a <see cref="PracticeStatsTracker"/>.
    /// </summary>
    public sealed class DrumPassRecorder : IDisposable
    {
        private readonly GameManager _gameManager;
        private readonly DrumsPlayer _player;
        private readonly PracticeStatsTracker _tracker;
        private readonly MissedNotes _missedNotes;
        private readonly HashSet<DrumNote> _recorded = new();

        private DrumsEngine _engine;

        public DrumPassRecorder(GameManager gameManager, DrumsPlayer player, PracticeStatsTracker tracker,
            MissedNotes missedNotes)
        {
            _gameManager = gameManager;
            _player = player;
            _tracker = tracker;
            _missedNotes = missedNotes;
        }

        /// <summary>
        /// Every note of the player's part that counts towards the percentage.
        /// </summary>
        public static IEnumerable<ChartNote> GetNotes(DrumsPlayer player)
        {
            foreach (var chord in player.OriginalNoteTrack.Notes)
            {
                // Same rule as TrackPlayer.TotalNotes
                if (chord.IsBigRockEnding)
                {
                    continue;
                }

                foreach (var note in chord.AllNotes)
                {
                    yield return new ChartNote(note.Tick, note.Pad);
                }
            }
        }

        /// <summary>
        /// Listens to the player's current engine. Needed whenever a new section is set, since
        /// that creates a new engine.
        /// </summary>
        public void Attach()
        {
            Detach();
            _recorded.Clear();

            _engine = _player.Engine;
            _engine.OnNoteHit += OnNoteHit;
            _engine.OnNoteMissed += OnNoteMissed;
            _engine.OnOverhit += OnOverhit;
        }

        /// <summary>Call when the engine is reset for the next pass.</summary>
        public void BeginPass()
        {
            _recorded.Clear();
        }

        /// <summary>
        /// Records the notes that were hit without an event, such as skipped Star Power
        /// activation notes. The game counts those as hit too.
        /// </summary>
        public void RecordSilentHits()
        {
            foreach (var chord in _player.NoteTrack.Notes)
            {
                if (chord.IsBigRockEnding)
                {
                    continue;
                }

                foreach (var note in chord.AllNotes)
                {
                    if (note.WasHit && _recorded.Add(note))
                    {
                        _tracker.RecordHit(note.Tick, note.Pad, null);
                    }
                }
            }
        }

        private void OnNoteHit(int index, DrumNote note)
        {
            if (note.IsBigRockEnding || !_recorded.Add(note))
            {
                return;
            }

            // Notes in roll lanes can be hit automatically, so their timing says nothing
            double? offsetMs = null;
            if (!note.IsAnyLane)
            {
                offsetMs = (_engine.CurrentTime - note.Time) / _gameManager.SongSpeed * 1000;
            }

            _tracker.RecordHit(note.Tick, note.Pad, offsetMs);
            _missedNotes.RecordHit(note.Tick, note.Pad);
        }

        private void OnNoteMissed(int index, DrumNote note)
        {
            if (!note.IsBigRockEnding && _recorded.Add(note))
            {
                _tracker.RecordMiss();
                _missedNotes.RecordMiss(note.Tick, note.Pad);
            }
        }

        private void OnOverhit()
        {
            _tracker.RecordOverhit();
        }

        private void Detach()
        {
            if (_engine == null)
            {
                return;
            }

            _engine.OnNoteHit -= OnNoteHit;
            _engine.OnNoteMissed -= OnNoteMissed;
            _engine.OnOverhit -= OnOverhit;
            _engine = null;
        }

        public void Dispose()
        {
            Detach();
        }
    }
}