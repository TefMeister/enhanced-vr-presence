# Enhanced VR Presence

One desktop window for the fine work on a flat-to-VR mod that cannot be done well in the headset: look at hands, guns
and reloads up close on the monitor, frame by frame, with mouse and keyboard. Tefa's idea and name (2026-12-05). The
poser family (Hand Poser, Gun Poser, Grip Zones, Holster Zones, Animation & Timing) stays for rough tuning in the
headset; this window shares their files.

**Work in progress. Step 1 of 6, the proof, is built; it has not been tried by Tefa yet.**

## What step 1 does (Resident Evil Village, the Visceral RE8 mod, build 206 and later)

- **Fly camera:** the camera leaves the head and flies round the hands and the gun while they stay exactly where they
  are. Drag on the pad to look, W A S D Q E to move (Shift = slow), "Look at the gun", "round".
- **Puppet mode:** the left hand is placed by a move instead of by a controller, only while this window says so. Close
  the window (or lose it) and the hand is the controller's again within two seconds.
- **One move on a slider:** the LEMI's magazine insert, 60 even steps from the mouth of the well to seated: FIRST, LAST,
  step back, step on, the slider, LET GO.

## The Darkness (2026-12-06, the basics)

The window also works on The Darkness (our own port, `the-darkness-vr`, port b076 and later): the fly camera with "Look at
the gun", "Look at left hand" and "round", the Grip zones tab on its three zones (front grip, slide, the well), saves per
gun, the hotkeys. Not yet there: the held hand placed by the window, the moves on the slider, the zone spheres. It finds
the game by its running program (`darknessrecomp.exe`) or by `--game <folder>`; its files are in the game's
`reframework\data\grip_zones\` folder, which it shares with the Grip Zones window. One click: the Desktop icon
"Darkness EVP test" (`the-darkness-vr` `dev-archive/build-scripts/dk_evp_start.bat`). Note:
`the-darkness-vr` `modding-notes/2026-12-06-enhanced-vr-presence-on-the-darkness.md`.

## How it works

The window and the game talk through small files in the mod's data folder, like the poser family:
`evp.json` (written here, twice a second), `evp_state.json` (written by the mod), `tracks.json` (the moves' first and
last frame, per gun). The fly camera is the OpenXR Simulator's head, moved through the simulator's own command file,
while the mod holds the body still. The game half lives in the mod: `visceral-re8-vr`, `dev-archive/rebuild2/native/src/puppet.h`.
Design, plan and what was measured: that repo's `modding-notes/2026-12-05-enhanced-vr-presence-design.md`, `2026-12-05b-...`
and `2026-12-05c-...`.

## Build and run

`build.bat` (the C# compiler that ships with Windows' .NET Framework 4) makes `dist\EnhancedVRPresence.exe`.

    EnhancedVRPresence.exe                      the window
    EnhancedVRPresence.exe --game <folder>      use this game folder (Village or The Darkness) instead of looking for one
    EnhancedVRPresence.exe --quiet              open without taking the keyboard from the window in front
    EnhancedVRPresence.exe --selftest <folder>  no window: the file rules in a stand-in folder, PASS / FAIL

Start Village in VR mode (the OpenXR Simulator, or the headset on the desk), take the LEMI out, start the window.

## What comes next

2. Grip zones and hand poses. 3. Player Collision: see-through shapes on gun and magazine, so a magazine cannot pass
through the gun. 4. Holsters and timings. 5. Record and replay, live controllers. 6. Placing a hand by mouse.

## Credits

- praydog: REFramework and its VR layer for the RE Engine games, which the mod is built on.
- The OpenXR Simulator (elliotttate; the fork by webhead2oo9 with the command files), whose head this window flies.
- `kit\Json.cs` and `kit\Skin.cs` are copies from Hand Poser's kit (the family's look and JSON reader); the one copy
  lives in hand-poser-vr.

If you should be credited here and are not, open an issue.

A non-commercial fan tool. It needs your own legitimate copy of the game; no game files are included.
