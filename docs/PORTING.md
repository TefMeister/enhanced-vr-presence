# Porting Enhanced VR Presence to another game: the log

Tefa, 2026-12-11: *"please port the app over to the darkness, and log steps you take to do so, so that if possible, we can
turn EVP into a universal OpenXR app one day, that knows what it needs to find in game to work."*

This file is that log. It is written while the second game (The Darkness, our own port) is brought up to the first (Resident
Evil Village, Visceral RE8), one tab at a time. Each step says what the app needed from the game, where that was found, and
what had to be written on the game's side. The last section collects it into the list a universal app would work from.

## How the app talks to a game (true for both games)

The app never touches the game's memory. A small part inside the game (the mod's plugin, or code in our own port) and the app
share one folder of small text files. The app writes what it wants; the game part reads it a few times a second and writes
back what is true. A file older than two seconds means "the other side is gone", so a closed app never leaves a hand held.

| File | Written by | What it carries |
|---|---|---|
| `evp.json` | the app | fly camera on / off, HOLD, the move and its frame, the open zone, FIRE and its frame, PLAY SLOW |
| `evp_state.json` | the game | the weapon in hand (a number and a plain name), each zone with its size, where each hand is, the shot's state, the places of head, gun and hands |
| `zones.json` | the app | per weapon: each grip zone's place and size; `aim` = the weapon turned, moved and sized in the hand |
| `zones_open.json` | the app | which zone's sphere to show |
| `tracks.json` | the app | a move's key frames (the magazine's path) and its finish flag |
| `hand_poser/guns/<weapon> @ <spot>.json` | the app | finger angles for a hand at a spot |
| `body.json` | the app | body parts' length, width, size in percent |
| `kick.json` | the app | the recoil kick's keys on the shot's frames |
| `reload.txt`, `wall.txt` | the app | the ammo pouch's place and size; the hand wall's sizes |

## Step 0 (2026-12-11): where The Darkness stood, tab by tab

Read from the port's source (`the-darkness-vr/dev-archive/port-project/src`), nothing run.

| Tab | What Village's side does | The Darkness today | To do |
|---|---|---|---|
| Fly camera | moves the simulated head | done 2026-12-06 (`vr_evp_link.cpp`) | nothing |
| Grip zones | zones ride the gun, spheres, the hand goes onto a zone | three zones (grip, part, well) listed and tuned; no spheres, no hand onto a zone | spheres; the held hand |
| Moves (now always on top) | the left hand placed along a move's frames, key frames | its own reload (`vr_hand_reload.cpp`, `vr_gun_parts.cpp`), nothing on a slider | a held hand first (puppet), then the magazine's path |
| Hand poses | finger angles from per-weapon files | `vr_hand_poser_link.cpp` speaks Hand Poser's OLD command / state files (unrun); finger bones 38-67 known | read the per-weapon pose files the tab writes |
| Weapon | `aim` turns, moves and sizes the weapon | each gun has a built-in hand pose (b081, `vr_hand_pose.cpp`, `vr_one_gun.cpp`) | lay `aim` over it; size = the item's world matrix scaled |
| Holsters | the pouch's place and size | four spots on the body (`vr_holster_logic.cpp`) | the spots' numbers from a file, a row per spot |
| Timings | the shot's clip held, slowed; the kick's keys | the fire path is known (`vr_shot_aim.cpp`); no clip hold | find the gun's animation layer time (`sub_821D3DA0`'s time argument) |
| Freeze | Hand Freeze's OpenXR layer | the same layer loads into any OpenXR game | check it loads into the port |
| Body | bone lengths before the arm solve, widths, hand size | the hand's two-bone solve is ours (`vr_hand_ik.cpp`), bones are 4x4 tables | lengths in our own solve; scales in the bone table |
| Collision | hand against hand and forearm | nothing | later |

## What a game must offer (the list for a universal app, growing)

1. **A folder both sides can write**, found from the running program (today: a `reframework/data/...` folder beside the exe).
2. **A heartbeat state file** naming the weapon in hand by a stable number and a plain name.
3. **The room-to-world link**: the head, the gun and both hands in one space, so the app's camera helpers and spheres agree.
4. **A way to move the head without a headset** (the OpenXR Simulator's pose file) for the fly camera at the monitor.
5. Per tab, one capability the game part says it has (to come: a `"tabs"` list in the state file, so the app shows a tab
   only where the game can answer it, instead of asking "is this Village?").

## Step 1 (2026-12-11): the Game tab, with nothing written on the game's side

**What the app needed:** a way to show and change a game's own tuning numbers without a tab built by hand for each.
**Where it was found:** The Darkness's port carries the MCP Game Bridge (`mcp-game-bridge-cubed/core/bridge.h`). Every value
the port registers there (`bridge_var("holster.id0", ...)`) has a name, a type, a can-be-set flag and one plain sentence. The
bridge answers on a named pipe, `\\.\pipe\mcp-game-bridge-<the game's process id>`: `<id> list` gives a line per value
(`var <name> <type> rw|ro <value> | <sentence>`), `<id> set <name> <value>` changes one, `<id> . ok` ends each answer.
**What was written:** only the app's side (`app/TabGame.cs`): the Game tab finds the game's process, asks `list` once a second
while open, groups the values by the word before the first dot, and steps the settable ones. The pipe takes one program at
a time, so the tab opens it for one question and closes it. Because the bridge's values live only while the game runs, each
change is kept per game (`%APPDATA%\EnhancedVRPresence\<game>\game-values.json`) and put back at that game's next start.
**Proven** `[verified-live 2026-12-11, simulator, The Darkness b076 test copy, n=1]`: 342 values in 33 groups listed;
`holster.id1` stepped 0 -> 1 -> 0 through the tab, read back from the game each time; the kept file written.
**For the universal list:** item 6: *a game part that registers its tunables with a name and a sentence gets a tab for free.*
Village's mod has no bridge yet: adding it there is one of the next steps.

## Step 2 (2026-12-11): the game says which tabs it answers

**What the app needed:** to stop asking "is this Village?" before showing a tab.
**What was written:** the game's state file carries `"tabs": ["zones", "freeze", "game"]` (The Darkness: one line in
`vr_evp_link.cpp`, port b083). The app (`Link.cs` `Tabs`, `Shell.cs` `TabCover`) shows a tab's page only when its key is in
the list; a game part that sends no list (Village's) answers every tab. The keys: zones, poses, weapon, holsters, timings,
freeze, body, collision, game. An unanswered tab says so in one line and points at the Game tab.
**Proven** `[verified-live 2026-12-11, simulator, b083, n=1]`: the state file read back with the list; the Body tab on The
Darkness shows the "does not answer yet" line; Village unchanged (no list).
**For the universal list:** item 5 is now real: *the state file names the tabs the game part answers.*

## Step 3 (2026-12-11): Freeze needs nothing from the game

Hand Freeze is an OpenXR layer: it loads into any OpenXR program. **Checked** `[verified-live 2026-12-11, simulator, b083]`:
the Freeze tab on The Darkness reads "Hand Freeze's layer is on and the game has it (darknessrecomp.exe)". The port only
names "freeze" in its tabs list. **For the universal list:** *anything done in an OpenXR layer is free for every game.*

## Step 4 (2026-12-11): the holster spots, through the bridge instead of a file

**What the app needed:** the four body spots' places and reach.
**Where they were:** fixed numbers in the port (`vr_holster_logic.h` `Settings`: right hip, right shoulder, left shoulder,
left hip; metres from the head, turning with its left / right only).
**What was written:** fourteen `bridge_var` lines in `vr_holsters.cpp` (`holster.rhip_right / _up / _fwd` ... `holster.enter`,
`holster.leave`). No file format, no reader: the Game tab lists them, steps them, keeps them and puts them back at the next
start. **Proven** `[verified-live 2026-12-11, simulator, b083, n=1]`: `holster.rhip_up` -0.35 -> -0.15 through the tab moved
the hand's distance to that spot (`holster.d0`) 0.304 -> 0.335 m, and back.
**Lesson for the universal app:** for plain numbers, registering them with the bridge is cheaper than a file per tab; a
proper tab (rows with sliders, a sphere) can sit on the same values later. Not done: a Holsters-tab row per spot; spheres.

## Next steps, in order

1. Village's mod gets the bridge too (its tunables then show in the Game tab, and tabs can share one route).
2. The Holsters tab's rows on the bridge's `holster.*` values (both games: Village's pouch as `holster.pouch_*`).
3. Weapon: `zones.json` `aim` laid over each gun's built-in hand pose; size on the item's world matrix.
4. Hand poses: the port reads the per-weapon pose files (finger bones 38-67).
5. The zone spheres and a held left hand (the port's own drawing and its own two-bone solve).
6. Moves, Body, Timings (the gun's animation time), Collision.
