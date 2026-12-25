using System.Collections.Generic;
using UnityEngine;
using YARG.Core.Chart;
using YARG.Core.Engine.Drums;
using YARG.Gameplay.Player;
using YARG.Themes;

namespace YARG.Gameplay.Visuals
{
    public abstract class DrumsNoteElement : NoteElement<DrumNote, DrumsPlayer>, IThemeNoteCreator
    {
        
        private const float MISSED_SCALE = 1.15f;
        private const float MISSED_KICK_LENGTH = 1.6f;

        private Vector3? _scalingFactor = null;

        private bool _isHighlighted;

        protected enum NoteType
        {
            Normal        = 0,
            Cymbal        = 1,
            Kick          = 2,
            Accent        = 3,
            Ghost         = 4,
            CymbalAccent  = 5,
            CymbalGhost   = 6,
            Wildcard      = 7,
            DedicatedLaneKick = 8,

            Count
        }

        public override void SetThemeModels(
            Dictionary<ThemeNoteType, GameObject> models,
            Dictionary<ThemeNoteType, GameObject> starpowerModels)
        {
            CreateNoteGroupArrays((int) NoteType.Count);

            AssignNoteGroup(models, starpowerModels, (int) NoteType.Normal,         ThemeNoteType.Normal);
            AssignNoteGroup(models, starpowerModels, (int) NoteType.Cymbal,         ThemeNoteType.Cymbal);
            AssignNoteGroup(models, starpowerModels, (int) NoteType.Kick,           ThemeNoteType.Kick);
            AssignNoteGroup(models, starpowerModels, (int) NoteType.Accent,         ThemeNoteType.Accent);
            AssignNoteGroup(models, starpowerModels, (int) NoteType.Ghost,          ThemeNoteType.Ghost);
            AssignNoteGroup(models, starpowerModels, (int) NoteType.CymbalAccent,   ThemeNoteType.CymbalAccent);
            AssignNoteGroup(models, starpowerModels, (int) NoteType.CymbalGhost,    ThemeNoteType.CymbalGhost);
            AssignNoteGroup(models, starpowerModels, (int) NoteType.Wildcard,       ThemeNoteType.Wildcard);
            AssignNoteGroup(models, starpowerModels, (int) NoteType.DedicatedLaneKick, ThemeNoteType.DedicatedLaneKick);
        }

        public override void HitNote()
        {
            base.HitNote();

            ParentPool.Return(this);
        }

        protected override bool CalcStarPowerVisible()
        {
            if (!NoteRef.IsStarPower)
            {
                return false;
            }
            return !(((DrumsEngineParameters) Player.BaseParameters).NoStarPowerOverlap && Player.BaseStats.IsStarPowerActive);
        }

        protected override void HideElement()
        {
            HideNotes();
        }

        protected int GetNoteGroup(bool isCymbal)
        {
            if (NoteRef.IsAccent)
            {
                return (int) (isCymbal ? NoteType.CymbalAccent : NoteType.Accent);
            }

            if (NoteRef.IsGhost)
            {
                return (int) (isCymbal ? NoteType.CymbalGhost : NoteType.Ghost);
            }

            return (int) (isCymbal ? NoteType.Cymbal : NoteType.Normal);
        }

        protected override void InitializeElement()
        {
            base.InitializeElement();

            _scalingFactor ??= new Vector3(Player.NoteScaleFactor, Player.NoteScaleFactor, Player.NoteScaleFactor);

            if ((NoteRef.Pad != 0 || Player.NumberOfDedicatedKickLanes > 0) && NoteRef.Pad != (int)FourLaneDrumPad.Wildcard)
            {
                gameObject.transform.localScale = Vector3.Scale(transform.localScale, _scalingFactor.Value);
            }

            // Make notes stand out that were missed earlier in practice mode
            _isHighlighted = GameManager.PracticeManager != null &&
                GameManager.PracticeManager.RiffRepeater?.ShouldHighlight(Player, NoteRef) == true;
            if (_isHighlighted)
            {
                // Regular kick notes already are as wide as the track
                bool isFullWidth = NoteRef.Pad == 0 && Player.NumberOfDedicatedKickLanes == 0;
                transform.localScale = Vector3.Scale(transform.localScale, isFullWidth
                    ? new Vector3(1f, 1f, MISSED_KICK_LENGTH)
                    : Vector3.one * MISSED_SCALE);
            }
        }

        /// <summary>
        /// Flashes the color towards white on the beat if the note was missed earlier in practice mode.
        /// </summary>
        protected System.Drawing.Color HighlightColor(System.Drawing.Color color)
        {
            if (!_isHighlighted || NoteRef.WasMissed)
            {
                return color;
            }

            float beat = (float) GameManager.BeatEventHandler.Visual.StrongBeat.CurrentPercentage;
            float amount = Mathf.Lerp(0.8f, 0.2f, beat);
            return System.Drawing.Color.FromArgb(
                color.A,
                (int) Mathf.Lerp(color.R, 255, amount),
                (int) Mathf.Lerp(color.G, 255, amount),
                (int) Mathf.Lerp(color.B, 255, amount)
            );
        }

        protected abstract void UpdateColor();

        public override void OnStarPowerUpdated()
        {
            base.OnStarPowerUpdated();

            UpdateColor();
        }

        protected static int GetColorFromPulse(int color, float pulse)
        {
            float intensity = Mathf.Pow(pulse - 1, 3) + 1f;
            return (int) (intensity * color);
        }
    }
}