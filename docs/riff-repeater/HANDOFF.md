# Riff Repeater: handoff

For the session that continues this work on macOS. Written 2026-12-22.

## Goal

A Rocksmith-style practice mode for YARG, for learning real drums on a MIDI e-kit (Alesis Nitro Max): loop
sections, score each pass, speed up automatically, count in, and remember the best result per section. It is a fork
of YARG on purpose; a separate companion app was considered and not chosen.

Read [INVENTORY.md](INVENTORY.md) for the design, decisions and differences from the original spec, and
[TESTING.md](TESTING.md) for the setup and acceptance checklist.

## State

- All five phases (P1 to P5) are written, on branch `riff-repeater`, based on upstream `dev` at `6653d22a`.
- 54 unit tests of the logic pass (`dotnet test Tests/RiffRepeater`).
- The Unity code was written on a PC without Unity. It was type-checked with Roslyn against Unity 2021.3 reference
  assemblies and hand-written stand-ins for TextMeshPro and Unity UI. **It has never been compiled by Unity or run.**
- YARG.Core is unchanged, and its own tests were not run. No pull request has been opened to upstream.

## Next steps

1. Set up the project as in TESTING.md, and fix any compile errors in Unity's Console.
2. Go through the acceptance checklist. The e-kit checks need the user.
3. Fix what comes up, on this branch. Ask before opening a pull request or posting anything upstream.

## Most likely to need work

- **Count-in before the song starts** (`CountInPlayer`): for the first section, clicks are scheduled at negative
  audio times. Whether `BassOneShotChannel` plays those is unverified.
- **Count-in volume and sound:** falls back to the Sine sample if the metronome is off. Changing the count-in
  volume only takes effect at the next loop.
- **Text placement:** the banner (`PracticeHud.CreateRiffRepeaterBanner`) and pause summary
  (`PracticePause.UpdateRiffRepeaterText`) were positioned without seeing them. The section list adds the best
  result after the section name, which may be too long for some names.
- **Copied text objects** (`RiffRepeaterText.CreateText`): they clone existing labels, so they may bring along
  components that get in the way.
- **Start speed:** with automatic speed on, the first loop always starts at the *Start Speed* setting, even if
  another speed was chosen before the song.

## How it fits together

- `PracticeManager` calls `RiffRepeaterSession` on new loops, restarts and speed changes, and before seeks.
- `RiffRepeaterSession.OnRestart` must run before `PracticeHud.ResetPractice`. The other way around, the live
  percentage goes wrong after an automatic speed change.
- A pass counts once every note is hit or missed. Don't compare the time with B: the last section can end after
  the song does.
- `DrumPassRecorder` must attach again for every new loop, because that creates a new engine.
- `Assets/Script/Gameplay/Practice/Logic` must not use Unity or YARG.Core. The test project compiles it alone.

## Drum kit look

- `DrumKitLayout` has the lane positions. `DrumsPlayer.KitLook.cs` applies them, through `GetLaneX` and
  `GetPadHeight`. Use those for anything new on the drum highway, instead of `GetElementX`.
- Only for Pro Drums, and only if at least one cymbal has its own lane.
- Pads and notes are raised equally. If they aren't, notes seem to arrive early or late.

## Conventions

- C# 9. Source files are UTF-8 with BOM and CRLF, like the rest of YARG. New files in `Assets` need their `.meta`.
- UI text goes through `Localize`, with keys in `Assets/StreamingAssets/lang/en-US.json`.
- Keep changes to existing files small, so the fork is easy to rebase on `dev`.
- For `git push` problems with Git LFS ("missing object") in a partial clone, fetch the remote's `dev` first.
