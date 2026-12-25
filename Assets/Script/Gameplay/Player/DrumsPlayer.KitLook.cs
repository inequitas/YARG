using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using YARG.Core;
using YARG.Core.Chart;
using YARG.Gameplay.Visuals;
using YARG.Helpers.Extensions;
using YARG.Localization;
using YARG.Settings;
using static YARG.Core.Game.ColorProfile;

namespace YARG.Gameplay.Player
{
    // The kit look makes the Pro Drums highway resemble a drum kit: gaps between the lanes, raised cymbals,
    // and the name of each part below its pad. It needs cymbals that have their own lane.
    public partial class DrumsPlayer
    {
        // Pads and notes are raised equally, so that they still line up at the strikeline
        private const float KIT_CYMBAL_HEIGHT = 0.07f;
        private const float KIT_SHADOW_WIDTH = 1.05f;

        private const float KIT_LABEL_SCALE = 0.1f;
        private const float KIT_LABEL_MAX_FONT_SIZE = 6f;

        // Below the combo meter. Closer to the pads, the star power bar and the meter would hide the labels.
        private static readonly Vector3 KitLabelOffset = new(0f, 0.02f, -0.6f);

        // The angle of the other text on the track
        private static readonly Quaternion KitLabelRotation = Quaternion.Euler(66.555f, 0f, 0f);

        // Null if the kit look is off
        private DrumKitLayout _kitLayout;

        private float KitLaneScale => _kitLayout?.LaneScale ?? 1f;

        public float KitShadowWidth => _kitLayout.LaneWidth * KIT_SHADOW_WIDTH;

        /// <summary>
        /// The center of a lane, where 0 is the center of the track.
        /// </summary>
        public float GetLaneX(int position)
        {
            if (_kitLayout != null && position >= 0 && position < LaneCount)
            {
                return _kitLayout.GetCenter(position);
            }

            return TRACK_WIDTH / LaneCount * (position + 0.5f) - TRACK_WIDTH / 2f;
        }

        /// <summary>
        /// How far the pad and notes are above the track. Only cymbals in the kit look are.
        /// </summary>
        public float GetPadHeight(int pad)
        {
            bool isRaised = _kitLayout != null && (FourLaneDrumPad) pad switch
            {
                FourLaneDrumPad.YellowCymbal => _yellowCymbalHasLane,
                FourLaneDrumPad.BlueCymbal   => _blueCymbalHasLane,
                FourLaneDrumPad.GreenCymbal  => _greenCymbalHasLane,
                _                            => false
            };

            return isRaised ? KIT_CYMBAL_HEIGHT : 0f;
        }

        // Track effects place drum fills by lane number, as if there are no gaps
        private float GetFillLanePosition(int position)
        {
            if (_kitLayout == null || position < 0)
            {
                return position;
            }

            // Negative positions mean the center of the track
            return Mathf.Max(0f, (GetLaneX(position) + TRACK_WIDTH / 2f) * LaneCount / TRACK_WIDTH - 0.5f);
        }

        private void MakeKitLayout(DrumsHighwayItem[] ordering)
        {
            _kitLayout = null;

            if (!SettingsManager.Settings.DrumKitLook.Value ||
                Player.Profile.CurrentInstrument is not Instrument.ProDrums ||
                !(_yellowCymbalHasLane || _blueCymbalHasLane || _greenCymbalHasLane))
            {
                return;
            }

            var lanes = ordering
                .Where(IsLaneShown)
                .Select(item => item switch
                {
                    DrumsHighwayItem.Red => KitLane.Snare,
                    DrumsHighwayItem.YellowCymbal or DrumsHighwayItem.BlueCymbal or DrumsHighwayItem.GreenCymbal
                        => KitLane.Cymbal,
                    DrumsHighwayItem.Kick or DrumsHighwayItem.Kick1x or DrumsHighwayItem.Kick2x
                        or DrumsHighwayItem.Kick2xConditional => KitLane.Kick,
                    _ => KitLane.Tom
                })
                .ToList();

            if (Player.Profile.LeftyFlip)
            {
                lanes.Reverse();
            }

            _kitLayout = new DrumKitLayout(lanes, TRACK_WIDTH);
            NoteScaleFactor *= _kitLayout.LaneScale;
        }

        private bool IsLaneShown(DrumsHighwayItem item)
        {
            return item is not DrumsHighwayItem.Kick2xConditional ||
                Player.Profile.CurrentDifficulty is Difficulty.ExpertPlus;
        }

        private void ApplyKitLook(IFretColorProvider colors)
        {
            if (_kitLayout == null)
            {
                return;
            }

            foreach (var (pad, info) in _highwayOrdering)
            {
                float height = GetPadHeight(pad);
                var fret = _fretArray.PlaceFret(pad, GetLaneX(info.Position), height, _kitLayout.LaneWidth);

                if (height > 0f)
                {
                    var shadow = KitShadow.Create(fret);
                    KitShadow.Place(shadow, height, KitShadowWidth);
                    KitShadow.SetColor(shadow, colors.GetFretColor(info.ColorIndex).ToUnityColor());
                }
            }

            CreateKitLabels();
        }

        private void CreateKitLabels()
        {
            // Use the text of the combo meter as an example, since that already works on the track
            var template = ComboMeter.GetComponentInChildren<TextMeshPro>(true);
            var labels = new List<TextMeshPro>();
            float fontSize = KIT_LABEL_MAX_FONT_SIZE;

            foreach (var (pad, info) in _highwayOrdering)
            {
                var key = GetKitLabelKey(pad);
                if (key == null)
                {
                    continue;
                }

                var labelObject = new GameObject("Kit Label") { layer = template.gameObject.layer };
                labelObject.transform.SetParent(_fretArray.transform, false);
                labelObject.transform.localPosition = KitLabelOffset.WithX(GetLaneX(info.Position));
                labelObject.transform.localRotation = KitLabelRotation;
                labelObject.transform.localScale = Vector3.one * KIT_LABEL_SCALE;

                var label = labelObject.AddComponent<TextMeshPro>();
                label.font = template.font;
                label.fontSharedMaterial = template.fontSharedMaterial;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.white;
                label.fontSize = KIT_LABEL_MAX_FONT_SIZE;
                label.text = Localize.Key("Gameplay.DrumKit", key);
                labels.Add(label);

                // Give all labels the size at which the longest one fits its lane
                float width = label.GetPreferredValues(label.text).x * KIT_LABEL_SCALE;
                if (width > 0f)
                {
                    fontSize = Mathf.Min(fontSize, KIT_LABEL_MAX_FONT_SIZE * _kitLayout.LaneWidth / width);
                }
            }

            foreach (var label in labels)
            {
                label.fontSize = fontSize;
            }
        }

        private string GetKitLabelKey(int pad)
        {
            // Charts normally have the ride on blue and the crash on green
            bool isSwapped = SettingsManager.Settings.DrumKitSwapCrashAndRide.Value;

            // Drums that share their lane with a cymbal don't get a label, because it would only be half right
            return pad switch
            {
                (int) FourLaneDrumPad.Kick when NumberOfDedicatedKickLanes > 0 => "Kick",
                DOUBLE_KICK_FRET_INDEX when NumberOfDedicatedKickLanes == 2    => "Kick",
                (int) FourLaneDrumPad.RedDrum                             => "Snare",
                (int) FourLaneDrumPad.YellowDrum when _yellowCymbalHasLane => "Tom1",
                (int) FourLaneDrumPad.BlueDrum when _blueCymbalHasLane     => "Tom2",
                (int) FourLaneDrumPad.GreenDrum when _greenCymbalHasLane   => "FloorTom",
                (int) FourLaneDrumPad.YellowCymbal when _yellowCymbalHasLane => "HiHat",
                (int) FourLaneDrumPad.BlueCymbal when _blueCymbalHasLane   => isSwapped ? "Crash" : "Ride",
                (int) FourLaneDrumPad.GreenCymbal when _greenCymbalHasLane => isSwapped ? "Ride" : "Crash",
                _                                                          => null
            };
        }
    }
}
