# Riff Repeater: build and test on macOS

## Set up (once)

1. Install Git, [Git LFS](https://git-lfs.com) (then run `git lfs install`), [Blender](https://www.blender.org/),
   the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Unity Hub](https://unity.com/download).
2. Clone the fork: `git clone -b riff-repeater --recursive <fork URL>`. The LFS assets are large.
3. In Unity Hub, sign in, choose *Add project from disk*, pick the folder, and install Unity **6000.3.5f2** with
   the *Mac Build Support (IL2CPP)* module.
4. Open the project. Click **Ignore** when it asks about Safe Mode. The first import takes a while.

## Unit tests

`dotnet test Tests/RiffRepeater`

## Try it in the editor

1. Open `Assets/Scenes/PersistentScene.unity` and press Play.
2. Add your song folder, connect the e-kit and bind it to a drums profile.
3. Settings > General > Practice: turn on *Automatic Practice Speed*.
4. Start a song from Practice, and choose the first and last section.

To make an app: File > Build Profiles > macOS > Build.

## Acceptance

- [ ] Two sections at 60%: after a pass of 90% or more, the next pass is at 65%, with a message.
- [ ] The banner percentage is right. Compare it with a pass where you miss notes on purpose.
- [ ] The count-in is exactly 1 bar before A and in time, at 60% and at 100%.
- [ ] The music fades in under the count-in, and the clicks stay equally loud.
- [ ] A loop that starts with a 1-beat pickup bar still gets a full count-in, to the first full bar.
- [ ] *Sort By > Difficulty* in the library groups songs by the difficulty for your instrument.
- [ ] The count-in also works for the very first section, where it starts before the song does.
- [ ] After restarting the game, the section list shows the colours and best results.
- [ ] A missed note is larger and flashes in the next pass, and stops after two hits in a row.
- [ ] With *Drum Kit Look* on and cymbals in their own lanes: there are gaps between the lanes, cymbals are raised,
      and every pad has the right name. Raised notes meet their pad exactly when they should be hit.
- [ ] With *Drum Kit Look* off, the highway looks like it does in regular YARG.
- [ ] A normal play of the same song saves its score as usual.
- [ ] Restarting halfway through a pass doesn't add it to the history.
- [ ] The banner and the pause menu text don't cover anything important.

Mastery is saved in `practice/mastery.json` in YARG's data folder. The editor and each kind of build have their own.
