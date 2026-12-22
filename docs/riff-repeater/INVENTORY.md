# Riff Repeater: inventory

Based on YARG `dev` at `6653d22a` (2026-12-21), YARG.Core `a4710119`, Unity 6000.3.5f2.

## What practice mode already does

| Topic | Where | Finding |
| --- | --- | --- |
| Entry point | `PracticeManager.DisplayPracticeMenu` | Called from `GameManager.Loading` once the song is loaded. |
| Section select | `PracticeSectionMenu`, `PracticeSectionView` | Pick a first and last section. |
| A/B points | `PracticeManager.TimeStart/TimeEnd` and `_tickStart/_tickEnd` | Kept in memory only. Changes from the pause menu apply on the next `ResetPractice`. |
| Song speed | `SongRunner.SetSongSpeed`, `AdjustSongSpeedInPlace` | BASS time-stretching, so pitch is preserved. The chart runs on the same clock. |
| Loop restart | `PracticeManager.ResetPractice` | Runs 2 s (times speed) after B, on manual restart, and at the end of the song. Resets engines, then seeks to A. |
| Lead-in | `PracticeRestartDelay` setting, 0.5 to 5 s | Already in real seconds, whatever the speed. |
| Drum events | `DrumsEngine.OnNoteHit`, `OnNoteMissed`, `OnOverhit` | Each note of a chord has its own event. A new section creates a new engine. |
| Practice stats | `PracticeHud` | Live % and best %, notes hit, speed. No history, no sections, not saved. |
| Metronome | `MetronomeScheduler` | Clicks are mixed into the song natively, so they are sample-accurate. |
| Scores | `GameManager.EndSong` | Practice returns before scores and replays are saved. |

Related pull requests: [#1924](https://github.com/YARC-Official/YARG/pull/1924) (restart fixes) is merged and
included. [#1779](https://github.com/YARC-Official/YARG/pull/1779) (restore last session, A/B snapped to
measures) is still open. It changes the same practice files, so expect small conflicts if it is merged.

## Decisions

- **Everything lives in the YARG repository, not in YARG.Core.** Core is a submodule, so changing it would mean
  maintaining a second fork. The logic is in `Assets/Script/Gameplay/Practice/Logic`, and uses neither Unity nor
  Core. The test project compiles that folder by itself, so it can't start depending on them unnoticed.
- **Reused:** the loop point, A/B, song speed, lead-in setting, metronome sound, volume and output channel.
- **No prefab or scene changes.** The new texts are copies of existing ones, made in code. Prefabs are hard to
  rebase, and #1779 rewrites the pause menu prefab.
- **No new dependencies in the game.** JSON uses Newtonsoft, which YARG already has.

## Differences from the spec

- **Extra lead-in (P3):** no new setting, because *Practice Restart Delay* already does this. The count-in extends
  the delay if a bar doesn't fit in it.
- **Pass history (P1):** a list in the pause menu, not a sparkline. The sections are coloured percentages
  instead of bars.
- **Session summary (P5):** in the practice pause menu, not on a separate screen when leaving.
- **Mastery (P4)** only counts sections that are entirely inside the loop, played at one speed. Speeds round down
  to 10% steps: 75% counts as 70%. Speeds outside 50 to 100% are stored too (10 to 40%, and above 100% as 100%).
- **Section list:** shows the fastest speed with at least 90%. If there is none, it shows the highest percentage.
- **Players:** scoring follows the first drums player who isn't a bot.
- **One branch** instead of one per phase, since the phases share the same session class and hooks.
- **Defaults:** count-in 1 bar, automatic speed off. The count-in also works for other instruments.

## Changes to existing files

- `PracticeManager`: creates the session and calls it at the loop point, on new loops, on speed changes and before seeks.
- `TrackPlayer`: `OriginalNoteTrack` can be read by other classes.
- `PracticeHud`, `PracticePause`, `PracticeSectionMenu`, `PracticeSectionView`: show the new texts.
- `SettingsManager`, `en-US.json`: new settings in a *Practice* group. The two existing practice settings moved there.
