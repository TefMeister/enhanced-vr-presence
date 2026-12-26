# Enhanced VR Presence

One window for the fine work on a flat-to-VR mod: look at hands, guns and reloads up close, frame by frame. Tefa's idea
and name (2026-12-05). Since 2026-12-09 it is becoming THE one app for the desktop and the headset (Tefa: "so it's the same
on the desktop and VR, just VR has all the window view controls and buttons that have already been set across all the apps
separately"): one tab per poser-family app (Hand Poser, Weapon Poser, Grip Zones, Holster Zones, Animation & Timing, Hand
Freeze, Body Poser), on the same files. Each separate app is retired once its tab has passed in the headset.

**Where it stands (2026-12-26): work in progress, no download yet** (it is built from source, below). It reaches Resident
Evil Village, The Darkness, Silent Hill 2, Condemned 2 and Ashes 2063, mostly proven on the pretend headset. On Village
every control was tested one by one against the running game on 2026-12-26: `docs/TEST-LIST.md` (one line and one ID per
control, with its result), `docs/GUN-ZONE-TABLE.md` (every gun's grip zones) and `docs/COLLISION-MEASURED.md` (what stops the
hands today).

**Two faces:**
- **Desktop face:** mouse and keys, the fly camera, the app's own left hand on a move's slider.
- **VR face** (2026-12-09): the window through Window View, worked with the controller buttons every poser-family app
  shares (LT section · LS move · A press / tick · RS tune ±1 / ±5 · B untick · X undo · Y redo · a grip stops all). The fly
  strip and the move timeline are hidden and opening a zone only lights its sphere: your hands stay yours. The FACE button:
  AUTO (VR once Window View's control mode has been switched on), VR, DESKTOP.

Built so far: the Moves tab (the LEMI's magazine insert on key frames), the Grip zones tab (every zone of the gun in hand,
moved and sized to the millimetre, its sphere lit in the game), the Timings tab's FIRE (the next shot held on its first
frame, then stepped on its own slider through the gun's firing clip; needs Visceral RE8 b216), and on the Hand poses tab
where each hand is and which pose file it took.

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
    EnhancedVRPresence.exe --testhook <folder>  for a test script: read every control's state, press or set one exactly

Start Village in VR mode (the OpenXR Simulator, or the headset on the desk), take the LEMI out, start the window.

## Testing it

`tools/evptest.py` drives the window through `--testhook` (no real mouse, no real keyboard, nothing brought to the front).
`tools/alone_test.py <work folder>` presses every button, moves every slider and ticks every box on a stand-in game folder
and proves by checksums that no real file was touched. `tools/live.py` and the `live_*.py` scripts measure a control
against the running game (the number before, the change, the number after, in the player's own right / up / ahead).
`tools/res.py` keeps each result and `tools/fill_list.py` writes them into `docs/TEST-LIST.md`.

## What comes next

2. Grip zones and hand poses. 3. Player Collision: see-through shapes on gun and magazine, so a magazine cannot pass
through the gun. 4. Holsters and timings. 5. Record and replay, live controllers. 6. Placing a hand by mouse.

## Credits

- praydog: REFramework and its VR layer for the RE Engine games, which the mod is built on.
- The OpenXR Simulator (elliotttate; the fork by webhead2oo9 with the command files), whose head this window flies.
- `kit\Json.cs` and `kit\Skin.cs` are copies from Hand Poser's kit (the family's look and JSON reader); the one copy
  lives in hand-poser-vr.
- The Chakra Petch font (Copyright 2018 The Chakra Petch Project Authors, https://github.com/m4rc1e/Chakra-Petch), used
  under the SIL Open Font License 1.1; its licence ships beside the app as `ChakraPetch-OFL.txt` (source copy in `app/fonts/`).

If you should be credited here and are not, open an issue.

A non-commercial fan tool. It needs your own legitimate copy of the game; no game files are included.

## Licence

The code is under the MIT licence (see `LICENSE`). The Chakra Petch font keeps its own SIL Open Font License.
