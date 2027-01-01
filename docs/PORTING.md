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

## Step 5 (2026-12-11): the bridge into Village's mod (was "Next steps" 1)

**What the app needed:** Village's tunable numbers by name, the way The Darkness's port gives its own, so one tab can serve
both games.
**Where they were:** in two small text files the mod re-reads twice a second (`reload.txt`: the reload's two numbers and the
ammo pouch's four; `wall.txt`: the hand wall's five). Nothing in the mod's memory is the truth for them: the file is.
**What was written (Visceral RE8 b225, `rebuild2/native/src/gamevalues.cpp`, 100 lines):** the bridge's in-game half
(`gamebridge/bridge.c`, an unchanged copy of mcp-game-bridge-cubed `core/`) compiled into the plugin and started once at
load. Eleven values registered as functions, not as memory: "get" reads the file, "set" rewrites the whole file through a
temporary one, and the part that owns the file takes it at its next re-read. So no game state is written from the pipe's
thread, no owner changed, and a set value survives the game closing. Places are handed out in METRES (the file is in cm).
Each sentence ends "[kept]": the game keeps the value itself, so the app must not keep it a second time.
**Proven** `[verified-live 2026-12-11, simulator, b225, n=1]`: `list` from inside re8.exe gave 12 values; `set
holster.pouch_size 0.2` turned reload.txt's last number 15 -> 20, and in play the mod logged "the pouch is 13 cm big now"
after a change from the app.
**For the universal list:** item 7: *a value's truth stays where the game part already keeps it (a file, memory); the
bridge is only the one way in. A value the game keeps by itself says so ("[kept]").* Item 8: *places in metres.*

## Step 6 (2026-12-11): the Holsters tab on the bridge, one tab for both games (was "Next steps" 2)

**What the app needed:** a row per body spot without knowing the game.
**The convention:** a spot is the bridge values `holster.<spot>_right`, `_up`, `_fwd` (metres from the head, turned with
its left / right only) and, when it has a reach of its own, `holster.<spot>_size`; a game with one reach for all spots
offers `holster.enter`. The spot's plain name is the start of the game's own sentence, up to the colon.
**What was written:** only the app (`app/TabHolsters.cs`, rebuilt): it finds the spots in the bridge's list, shows a button
per spot and four cm sliders under the open one, sends each change as a bridge "set", keeps it per game unless the sentence
says "[kept]", and names the open spot in `zones_open.json` (the sphere, where the game draws one). AS IT WAS puts a spot
back to what the game had when the window first met it. The Darkness's port only added "holsters" to its tabs list (b084);
its fourteen values were step 4's. Village's reload.txt route is gone from the app.
**Proven** `[verified-live 2026-12-11, simulator, n=1 each]`: Village b225: "1 body spot", the pouch opened (sphere made),
right +3 cm and reach -2 cm arrived in reload.txt and in the mod's log, AS IT WAS put 7 8 -20 -62 2 15 back; no kept file
written for Village. The Darkness b084: "4 body spots"; the right hip opened, up +5 cm: `holster.rhip_up` -0.35 -> -0.30 and
the hand's distance to it `holster.d0` 0.304 -> 0.300; reach +2 cm: `holster.enter` 0.18 -> 0.20; both in the kept file;
AS IT WAS put -0.35 and 0.18 back.
**For the universal list:** item 9: *a tab is a naming convention over bridge values; a game that follows it gets the tab.*

## Step 7 (2026-12-11): the Weapon tab's aim on The Darkness (was "Next steps" 3)

**What the app needed:** the gun in the right hand turned, moved and sized by `zones.json` `aim` (seven numbers per gun
number or under "default": pitch / yaw / roll in degrees, x / y / z in cm, size in percent).
**Where it was found in the game:** The Darkness's port never places the gun: the game hangs it on the hand bone, and the
port places the HAND from the right controller. Every user of that controller (the hand's rotation, the IK target, the left
hand's dock and zones, the body touch, the two-hand aim, the shot) gets its place and axes from two small functions in
`vr_hand_ik.cpp` and nowhere else. The gun's own matrices pass through the port once, in its set-up hook
(`sub_821D3DA0`, `vr_gun_model.cpp`), where the port also learns the gun's place in the hand.
**What was written (port b084):** `vr_gun_aim.cpp`: the turn and the move are applied where the right controller's axes and
place are MADE, so the whole port sees one "controller as aimed" and nothing can disagree; the gun line-up's learning sees
the same turned axes and so never learns the aim away. The size is the last write on the gun's world matrix (and its bone
table) in the set-up hook, after the place is learned from the unscaled matrix. `vr_zones_link.cpp` reads `aim` with the
zones (same file, same 50 ms look). The turns are written by what they MEAN on the gun's axes (muzzle toward left, muzzle
toward up, top toward left), so no handedness had to be assumed.
**Proven** `[verified-live 2026-12-11, simulator, b084, the pistol, n=1]`: yaw 30: the gun in the picture swung its muzzle
30 degrees to its left; pitch 30 + size 40: the gun pitched and drew bigger (`gunmodel.size` 1.4, 406 draws); the learned
place of the gun in the hand read the same before, during and after (barrel 0 -1 0, scale 1.00); through the app's Weapon
tab: size +5 and right +2 cm wrote weapon 124's own `aim` and the port answered "right 2.0 ... size +5 %", RESET ALL put
it back. Not checked: the pitch's sign by eye in a headset, the long guns, a shot's direction with a turned gun (the reader
found the shot leaves along the drawn muzzle, so it should follow).
**For the universal list:** item 10: *find the ONE place where the game part makes "where the gun hand is" and lay the aim
in there; a size needs the last write on the weapon's own matrix.* In an engine with a scene graph (Village) the same two
things are the VR layer's hand offsets and the weapon's local scale.

## Step 8 (2026-12-11): the Hand poses tab's files on The Darkness (was "Next steps" 4)

**What the app needed:** the state file to name the gun in plain words (`gunname`), each hand's spot (`lspot`, `rspot`),
the pose file each hand took (`lpose`, `rpose`) and every finger joint's angles as drawn (`lj`, `rj`: 45 numbers a hand, in
the order Index 1-3, Middle, Ring, Pinky, Thumb); and the game to take `hand_poser/guns/<gun>[ @ <spot>].json`.
**Where it was found:** the port already wrote finger joints for the old Hand Poser window (`vr_hand_poser_link.cpp`,
2026-11-15: a local turn per bone after the hand solve, then the game's own composer), named the bones exactly as the app
does, and had a JSON reader. The gun's plain name is the gun table's (`vr_gun_table.cpp`), the left hand's spot the dock's
zone word on that gun ("front grip", "slide", "pump" ...).
**What was written (port b084):** `vr_gun_poses.cpp` picks the files five times a second (`<gun> @ <spot>`, then `any gun @
<spot>`; the right hand: `<gun>`), re-reads one when its write time changes, and hands the joints to the existing writer;
the writer now also reports all 30 finger joints. The old window's holds still win. Switch `poser.files`.
**Proven** `[verified-live 2026-12-11, simulator, b084, n=1]`: `the pistol (1911).json` with the index finger at 60 60 40:
the state said `rpose` "the pistol (1911)" and read the finger back at exactly 60 0 0 / 60 0 0 (the game's own had been
-0.3 -10.9 -4.3 / 65.1 -1.3 1.2); the file changed to 10: read back 10 within two seconds; the file moved away: the game's
own numbers again. The tab on The Darkness names both hands and their spots.
**Differences from Village, kept on purpose:** the angles are about the model's bind axes (x first), not Village's joint
frame, so a pose file is one game's (each game has its own folder); no easing yet (a pose is taken at once); the right hand
has no "trigger pulled" spot yet.
**For the universal list:** item 11: *the pose files' angles are the game part's own local angles; the app only needs to
read back what it wrote. A game part must say the gun's name, each hand's spot and the fingers as drawn.*

## Step 9 (2026-12-11): the app holds the left hand on a zone (the first half of "Next steps" 5)

**What the app needed:** opening a Grip zones row puts the left hand on that zone as it would sit in play (`evp.json`
"puppet": true, "zone": the row, "lg": true), and the state file says back `puppet`, `zone`, `lg`, `dock`.
**Where it was found:** the port's dock takes the left controller's place and its grip button in one function
(`vr_one_gun.cpp` `DockStep`), and already keeps each zone's spot on the gun from its last solve.
**What was written (port b085, about 50 lines):** `vr_evp_link.cpp` reads the three keys (and lets go when the file is
stale); `DockStep` starts by swapping the SOURCE of the left hand: its place = the held zone's middle on the gun, its grip =
the app's, then runs its own rules untouched (the same swap as Village's puppet). The state file's `puppet`, `lg`, `zone`
are now real.
**Proven** `[verified-live 2026-12-11, simulator, b085, the pistol, n=1]`: the slide row opened in the app: `puppet` true,
`zone` "part", `dock` 1, the left hand's distance to the slide zone 0.433 m -> 0.000, `lspot` "slide" (so the Hand poses
tab has a spot for the left hand), the hand on the gun in the picture; the app ended abruptly: the hand back at its
controller within four seconds. Not checked: letting go by clicking the open row again (the test's click missed the
renamed button), the well with a magazine, a long gun's sliding front grip.
**For the universal list:** item 12: *a held hand is a swap of the hand's SOURCE (place and grip) in front of the game
part's own hand code, never a second copy of that code; a stale file gives the hand back.*

## Step 10 (2026-12-11, no game run): the Collision tab on the bridge; a value that describes itself

**What the app needed:** the collision tab's switches and sizes without knowing the game.
**The convention (it widens step 6's):** a game part registers `collide.<what>` values, and each value's own sentence says
what control it is, in tags at its end: `[switch]` (0 / 1, a tick box), `[m 0.01..0.12]` (a length in metres with its ends,
a slider in cm), `[kept]` (the game keeps it itself). The control's name is the sentence up to its first colon.
**What was written:** the app: `GameVar` reads the tags (`TabGame.cs`), `TabCollision.cs` rebuilt: it lists the tagged
`collide.*` values, switches first, sliders in two columns. Village (b226, `gamevalues.cpp`): the hand wall as
`collide.on / .show / .hand / .arm / .palm` (the b225 names `wall.*` are gone). The Darkness (port b086,
`vr_body_touch.cpp`): `collide.on / .body / .hands / .gun` and `collide.hand / .head / .chest / .gun_size` in metres beside
the old `touch.*` (world units, kept for the test scripts); "collision" in its tabs list.
**Proven:** `[compile-verified 2026-12-11]` both game parts build; the app's self-test checks the tags (three new lines
pass). NOT RUN in either game: Visceral RE8 b226 is built but NOT installed (b225 is in the game folder, and the app as
built now shows "no collision shapes" on b225: install b226 before the tab is used), port b086 is a test copy only.
**Run (2026-12-11 evening, /lm, both games on the OpenXR Simulator with the robot's hands, the app driven by posted
messages):** `[verified-live 2026-12-11, simulator, n=1 each]`
- Village b226 (installed, saved as RE8-131/v0.1.0-b226): the tab says "Village: 5 collision settings from the game's own
  bridge", lists the 2 switches (HAND WALL PUSHES, SHOW THE SHAPES) and 3 sizes (hand ball 6.0, forearm balls 6.5, palm
  from the wrist 7.0 cm), the same numbers as wall.txt. SHOW THE SHAPES: wall.txt's last number 0 -> 1, the mod's log
  "the shapes are drawn", and the grey sphere on the right hand in the game's picture. One "+" on the hand ball: wall.txt
  6 -> 6.5 and the log's "the hand ball 6.5 cm"; put back. The Holsters tab still finds "ammo pouch" (1 body spot).
- The Darkness b086 (test copy): "The Darkness: 8 collision settings", the 4 switches (HANDS BUMP INTO THINGS, INTO THE
  HEAD AND CHEST, INTO EACH OTHER, INTO THE GUN) and 4 sizes (hand ball 4.6, head ball 11.9, chest 14.0, gun's shape
  2.9 cm). One "+" on the hand ball: `collide.hand` 0.046 -> 0.051 m and the old world-unit value beside it,
  `touch.hand_r`, 1.81 -> 2.01; back again (and set to its exact 1.8).
**For the universal list:** item 13: *a value says what control it wants; then a tab needs no code per game, only a group
name.* The Game tab could use the same tags for every value later.

## Step 11 (2026-12-11, no game run): eased finger poses, a trigger spot, and the places for the spheres

**What was written (port b086):** a file's finger joint blends from what it showed to its new angles over 0.12 s
(`vr_hand_poser_link.cpp`, Village's time and curve); the right hand's spot is "trigger pulled" while the right trigger is
past half (`vr_gun_poses.cpp`: `<gun> @ trigger pulled`, then `any gun @ trigger pulled`, then `<gun>`); the state file's
zones carry their middle in the ROOM (`"w"`, the same space as `gun_w`, the Weapon tab's aim included) and a new
`"spots"` list gives each body spot's room place and reach. Those places are what any sphere drawer needs, whichever of
the two routes below is taken.
**Proven:** `[compile-verified 2026-12-11]`; the spot's room sum has a rule test (a spot laid into the room and read back
from the head is the same spot, three head turns: pass). NOT RUN.
**Run (2026-12-11 evening, b086 test copy, simulator, the 1911 in hand):** `[verified-live 2026-12-11, simulator, n=1 each]`
- Finger pose file: the Hand poses tab's RIGHT HAND + FROM THE GAME wrote `the pistol (1911).json`; the port took it
  (`poses.text` "the right hand: the pistol (1911)", the state's `rpose`). Two angles changed in the file (index joint 2
  65 -> 5, middle joint 2 93 -> 20) reached the state's `rj` within half a second. The 0.12 s blend itself was NOT seen:
  the state file is written slower than the blend lasts, so it shows only the end. Seeing it needs a faster read (a
  bridge value with the shown angle, or a log line per eased frame).
- Trigger pulled: the robot's right trigger held -> the state's `rspot` "trigger pulled", the file
  `the pistol (1911) @ trigger pulled.json` taken (its own index angle in `rj`); released -> back to the gun's own file.
  The two test files are in `hand_poser/guns/removed/`.
- The places: the four body spots sit exactly at the head plus the holster numbers (right hip 0.2 right, 0.35 down,
  0.1 forward -> room 0.2, 1.35, -0.1); the zones `part` and `well` lie 7.4 and 11.6 cm from the gun's grip in the room,
  the well's 11.6 cm the same as its zone file's offset (0, -0.114, -0.020 m). Checked by numbers, not against the
  drawn gun in a picture.
- Saved as the home copy `build-home-xr-b086` (DRK-039/v0.1.0-b072). Not worn.
- Found on the way: the start script's pistol was out of the hand a minute later (`gun.model_a` 0); a second
  `dk_evp_gun.py 1 40` put it back and it stayed. Cause not known (a fault row). Started from Git Bash, the script's
  `timeout` lines ran Git's own `timeout` and failed; they now call Windows' `timeout.exe` by its full path.

## Step 12 (2026-12-22, no game run): Moves, with NO change to the app

**The finding that made it short:** since Village's RE8-140 (2026-12-14) the app plays *any* Grip zones row the game
names in `"partmoves"`: it holds the hand on the row, names the row's move with a step, writes the move's keys into
`tracks.json` under the gun's own number, and shows `"part"` (who pulls, how far) in its status line. None of that is
tied to Village. The 2026-12-11 plan (the app's fixed "3046" / "mag-insert" words made general) was written before
that existed and is no longer needed: a second game only has to speak those words.

**What was written (port b088, `the-darkness-vr` dev-archive/port-project):**
- `vr_part_move_logic.*` (pure, 22 number checks): the app's `tracks.json` read for a gun and a move (keys, or the first
  form's start / end), the hand's place and turn at a frame (straight between keys; the turn in Village's measured angle
  order), both laid into the port's own rows.
- `vr_evp_link.cpp`: the state file says `"partmoves"` (the slide's row `part` -> `rack`; on a pump gun the front grip's
  row `grip` -> `rack`; a magazine pistol's `well` -> `mag-pull`), `"part"`, and echoes `move` / `step` / `steps`;
  `evp.json`'s `move` + `step` are taken with the hand's `zone`; `tracks.json` is read again when it, the gun or the
  app's move changes.
- `vr_one_gun.cpp`: the move runs LAST of the hand's place. The app's hand: the part is pulled step / steps of its
  travel (the slide drawn back; the pistol's own magazine drawn down the handle and along the keys) and the hand gets
  the keys' place and turn. In play, a real pull of the slide reads the same keys by how far it is pulled. Any other
  move the app names (its `hold-<row>` keys) shifts the hand at frame 0 and pulls nothing.
- No keys in the file = nothing added: the hand exactly as in b087.

**Where the magazine differs from Village:** Village's magazine insert is its own special move (`mag-insert`, tied to
its reload). Here the magazine is simply the well row's part: frame 0 = seated, the last frame = one magazine length
out. So the band reads "AT REST / FULLY PULLED" for it; wording for the app to grow later, not a blocker.

**Proven:** `[compile-verified 2026-12-22]`, `[verified-numerically 2026-12-22, 22 + 4 checks]`. The one command
is `dk_moves.py <build folder>` (it speaks the app's words itself; six groups, PASS / FAIL per line).
**Run (2026-12-22 ~12:15, b088 test copy, simulator, the 1911 in hand; `dk_moves.py`, which speaks the app's words with no app open):** `[verified-live 2026-12-22, simulator, n=1 full pass]` 19 of 19 after one fix. The first run gave 15 of 19: with the hand on the slide's row and the app naming the well's row next, the hand stayed on the slide (a docked hand keeps its zone until the grip is let go, and the app switches rows with no let-go between). Now the dock opens for one solve when the app names another row. Two more changes from the run: a half-written `evp.json` is "not yet" instead of "the app let go", and a move is offered only on a row the hand can dock on. Read back: the slide 0.80 / 1.60 units at frames 30 / 60; a key's place to 0.01 unit and its turn (20, 40 degrees); the magazine's pull 4.30 units down the handle, the pistol's own magazine drawn moved. Not seen: a picture, and the real app on it (Tefa at the monitor).
**For the universal list:** item 19: *the app changes rows without letting go: a game whose docked hand keeps its zone must let it go itself when the app names another row.*
**Not in this step:** the fingers per key (`<gun> @ <spot> @ <frame>` pose files), the .50's and the SO2's magazine and
the long guns' parts drawn moving (only the 1911's bones are moved today), a pump's true stroke.
**For the universal list:** item 17: *a game gets the app's whole Moves band by naming its rows' moves in the state file
and reading the keys by its own gun number; the app needs nothing.* Item 18: *a part with no move of its own in the
game's eyes (a magazine) can still be offered as a row's part: rest = in, pulled = out.*

## Step 13 (2026-12-22, no game run): the fingers per key of a move, and the one word the app needed

**What it is:** on a part's move the left hand's fingers are the pose files of the keys either side of the frame,
blended (`<gun> @ <spot> @ <frame>.json`; frame 0 = the spot's own file). Village has it since RE8-140; the port now
does the same on its own bones (port b092, `vr_pose_keys_logic.*`, number tests 28 of 28). Not run yet.
**The one app change:** the app named a key's pose file by a spot word from its own short list (`part` -> "slide",
`grip` -> "front grip", nothing else). The Darkness has a "magazine" and a "pump" that list does not know, so its keys
on those rows had no file of their own and every frame's tuning landed in the one frame-0 file. Now each `"partmoves"`
row may carry `"spot"`, and the app takes the game at its word (`Link.cs` `PartMoveSeen.Spot`, `PartMoves.cs`
`PoseMoveSpot`; a self-test line). Village sends no `"spot"` and is unchanged.
**Two traps for the next game:** (1) a blend whose target moves at every frame must not restart its ease-in at every
change, or the fingers wait for the part to stop: inside one move only the END of the ease moves; (2) blend each joint
as a turn in the game's OWN angle order for that joint, which need not be the order of the hand's turn in `tracks.json`.
**For the universal list:** item 33: *a game names, per row's move, the hand's spot word it uses for its pose files
(`"partmoves"` `"spot"`), and reports the same word as `"lspot"` while the hand is there; the app compares the two
letter for letter.*

## Step 14 (2026-12-28, no game run): the Spheres tab's hand spheres, with NO change to the app

**What it is:** the Spheres tab writes `handzones.json` into the game's data folder; each sphere rides one of an arm's 17
shapes (a finger bone, the palm, the forearm) and is one more shape of that arm, so the OTHER hand's fingers bend out of
it. The Darkness's port now reads that file (port b117: `vr_spheres_logic.*`, `vr_spheres.cpp`; number tests 38 of 38).
The plan it follows: `the-darkness-vr` engine-research/2026-12-25-spheres-tab-plan.md, build 1 of 3.

**The one hard part, and how it was settled:** in Village a sphere's numbers are in its bone joint's OWN axes. Another
engine's bones have other axes, so the same number would mean another direction. The port does not use the engine's bone
axes at all: it builds each sphere's frame from the hand's SHAPE, with the meaning Village's joints have (measured there on
2026-11-08: x twists = x runs along the bone, z bends = z is the bending line, y is what is left): origin = the bone's
first joint, x = along the bone, z = the finger's bending line made square to x, y = z cross x. Which END of each axis is
"+" on each hand cannot be read (Village's hands are mirror images): six live values, set once by a look.
TURN and TILT: turn about y, tilt about z. (Village tilts about x, which is the bone's own line there: on a finger that
turns the line about itself, so TILT may do nothing in Village until TURN is not 0. Filed for Village as a fault to check.)

**What the state file says:** `"handzones":{"n","sel","sel_ok","sel_at","sel_q"}` and `"spheres"` in `"tabs"`. This port
gives every place in the ROOM (its `cam_w` is the room's head), so `sel_at` is the sphere's world place carried through
the inverse of the sum the hands are placed with; tested against that sum itself.

**Not drawn:** the port cannot draw a shape at a world place, so the file's `show` does nothing here; the app's own 3D
view shows the picked sphere on its bone.

**Proven:** `[compile-verified 2026-12-28]`, `[verified-numerically 2026-12-28, 38 checks]`. Not run. The one command
after a start: `dk_spheres.py <build folder> put`, then `check` (PASS / FAIL per line), then `clear` and `check`.
**Not in this step:** the gun's shapes (`gunshapes.json`), the body's and the world's (`solids.json`), a sphere made in
Village carried over (the shapes differ per game).
**For the universal list:** item 37: *a sphere's place is given in axes with a MEANING (along the bone, the bending line,
off the back of the hand); a game whose bones have other axes builds that frame from the limb's shape, and offers the
signs as settings.* Item 38: *a game that gives its places in the room gives the picked sphere's place in the room too.*

## Step 15 (2026-12-28, no game run): the Body tab's widths and hand size; one line in the app

**What it is:** the Body tab writes `body.json` (percent per part). The port now reads it (port b118: `vr_body_logic.*`,
`vr_body.cpp`; number tests 21 of 21) and does the half that needs nothing from the game's arm solve: a limb's WIDTH
(upper arm, forearm, thigh, shin: thicker across the bone, the bone as long as it was) and a HAND'S SIZE (the whole hand
with its fingers; the weapon's bone keeps its own size and rides the bigger hand).

**How, on an engine whose bones are turned about a bind pivot:** a scale laid BEFORE a bone's local scales that bone's own
points about its pivot; its children would inherit it, so each child's local is followed by the inverse. Scaling only
ACROSS the line to the next joint leaves that joint where it was, so nothing below a part moves and the hand stays on the
controller. It is written after the game's hand placement, as the last writer of the arm's joints, and the limb is
composed again from its first bone.

**It proves its own effect:** after the compose the hand bones' size as drawn is read back from the composed matrices
(`limbs.left_hand`, `limbs.right_hand`) beside what was asked. If the engine's composer does not take a local that is no
pure turn, the two differ and the run says so before anyone tunes.

**The one app change:** `TabBody.cs` gave the file to Village alone. Now a game whose part lists `"body"` in its tabs
gets the same file in its own data folder, and the tab's info line says what that game does not do yet.

**NOT in this step: LENGTH and the SHOULDER.** A longer bone has to be known to the arm solve BEFORE it runs, or the hand
leaves the controller. Here the solve is the game's own (`sub_821EE4E0`); where it takes its bone lengths from is not read
yet. The plan: `the-darkness-vr` engine-research/2026-12-28-body-length-and-timings-plan.md. Until then a limb's SIZE
counts across only, and the app's info line says so.

**Proven:** `[compile-verified 2026-12-28]`, `[verified-numerically 2026-12-28, 21 checks]`; the app built, its self-test
164 of 164. Not run. The one command after a start: `dk_limbs.py <build folder> put`, then `check`.
**For the universal list:** item 39: *width and a hand's size need no arm solve: a game can offer them before lengths.*
Item 40: *a part of the game that changes a body proves it by reading the drawn bone back, not by trusting its write.*
Item 41: *a tab's file belongs to any game that lists the tab, never to one game by name.*

**Run (2026-12-28, the OpenXR Simulator, port b118 / b119):** steps 14 and 15 pass. A hand asked at 1.25 is drawn at 1.250, so the
engine's composer takes a scaled bone; the ball sits on its hand and the other hand's fingers bend out of it. Not worn.

## Step 16 (2026-12-28, run the same day): the Timings tab: FIRE held on a frame, PLAY SLOW, the recoil kick; two small app changes

**What it is:** the port (b120: `vr_shot_clock_logic.*`, `vr_shot_clock.*`; number tests 35 of 35) answers `fire`, `fire_seq`, `fire_frame` and
`fire_slow`, reads `kick.json`, and lists `"timings"`.

**No clip needed.** In Village a shot's frames are the gun's own firing clip. Here the gun's place in the hand is drawn by the port, so a
frame is 1/60 s of a clock started by the shot (20 frames, or two past the last kick key). The app needs nothing else: `clip` 0,
`frames`, `frame`, `body` "none".

**Where the kick goes:** on the right controller's place and axes, after the aim and the two-hand turn, before the body touch and the
dock. Everything drawn from there on rides it: the gun, its hand, a docked left hand.

**The shot's line is not moved (Tefa: "only the gun as in village").** In a game whose shot leaves along the DRAWN barrel, a second round
fired during the first one's kick would bend. So the port keeps the gun's place with and without the kick and takes the kick out of the
muzzle's place and barrel at the shot: an 18-round burst, 0.00 degrees left.

**PLAY SLOW** slows the kick and the slide only; the game's own part (the flash) runs on. The app says so.

**The app:** `TabFire.cs` and `TabKick.cs` gave the tab and `kick.json` to Village alone; now to any game that lists `"timings"`. Self-test 164 of
164. **Proven:** `dk_kick.py <build folder> g15` (also g4 --burst, g3, g1): FAILS=0 on each `[verified-live 2026-12-28, simulator]`.
**For the universal list:** item 42: *a shot's frames can be the game part's own clock when it draws the gun itself.*
Item 43: *a kick is for the eye: when shots follow the drawn barrel, take it out again at the shot, and prove it with a burst.*
Item 44: *a bridge with a fixed table says when it is full; a missing value looks exactly like a missing feature.*

## Step 17 (2026-12-28, run the same day): the gun's shapes, the body's lengths, the body's and the world's spheres, the held shot

Four builds of The Darkness's port, one after the other, each run on the pretend headset before the next. Nothing has been worn by Tefa.

- **The gun's shapes (`gunshapes.json`, port b121).** Balls and long shapes on the gun that the fingers of the other hand bend out of. The
  app needed nothing.
- **The body's lengths and the shoulder (`body.json`, port b122).** The arm solve is the game's own; it measures the arm from the bones at
  every call, so lengths written into the bones BEFORE it are known to it. Cured on the way: a bigger hand no longer puts the grip off the
  controller.
- **The body's and the world's spheres (`solids.json`, port b123).** A ball left in the world is kept with the level's name and a place in the
  room, in a file of the port's own, and is found again after a new start 0.0 mm off `[measured 2026-12-28, simulator, n=1]`. Only places
  within 8 m are looked at.
- **FIRE held on a frame, the game's half (ports b124 and b126).** An ordinary shot's slide is left to the game: its own fire animation moves it,
  and the port's stroke on top made two (a fault, found by tracing the slide draw by draw). Only a HELD frame puts the slide where the gun's
  own files say it is on that frame. The slide starts 1 to 4 frames ahead of the moment the port hears the shot, by gun, so each gun has a
  measured lead. **PLAY SLOW now slows the whole game** (0.2 = 6.6 of 30 game ticks a second).
- **The bright burst** is held too since port b128 (its clock is the effect's own start, not the shot's time). **Not done:** the spheres
  are not drawn in the picture.

**The one app change:** the Body tab's info line says which port build does what.

**Proven:** `dk_gunshapes.py`, `dk_limbs.py`, `dk_solids.py`, `dk_slide_trace.py` (six guns, one stroke each), `dk_kick.py` (.50, SO2, SMG): FAILS=0
`[verified-live 2026-12-28, simulator, n=1 to 2 a gun]`.
**For the universal list:** item 45: *look for the game's own motion before adding one: trace a part draw by draw through one shot.*
Item 46: *a check of something held needs a picture beside its counter: "drawn 20 times" was true of the wisps and false of the flash.*
Item 47: *a sphere fixed in the world finds out whether the head's own movement is in the picture: here it was not.*

## The robot's gun hold, one for every game (2026-12-11, Tefa)

Tefa: *"please have the darkness robot also hold guns like re8 does, closer to player"* and *"make this sort of gun
holding universal across all games please"*. `puppet.py hold <game>` (Visceral RE8 `tools/sim`, the robot hands both
games use) sets it: the gun low and close in front (room 0.08 right, 1.42 high, 0.27 in front), the left hand down by the
side. Only the wrist is per game, because each game lays its gun into the controller its own way: Village 21 / 69
degrees, The Darkness 0 / 55 (the 1911 points straight ahead, seen in the game's picture). Both start scripts use it.
**For the universal list:** item 14: *the robot's hold is one place for every game; a new game needs one wrist row, found
by one picture with the barrel pointing ahead.*

## What is left, and the routes found for it

- **The zone spheres (the second half of "Next steps" 5).** Nothing in The Darkness's port can draw a shape at a world
  point inside the eye pictures. The route found (read, not built): the port's SDK patch 19 hangs ONE flat picture in the
  room as an OpenXR quad layer (the weapon wheel uses it). Extending it to several layers sharing one ring picture gives a
  head-facing ring per zone and per holster spot, placed straight from the controller and head samples in room metres, no
  projection maths. Limits to know: always on top (no depth), a ring not a ball, the body turn has to be taken out of the
  poses. It is an SDK change (the GPU layer's submit) plus about 100 lines in the port. Universal note: *spheres are a
  drawing capability the game part must own; an OpenXR layer could draw them for every game, the same way Freeze works.*
  That last idea (the spheres in the app's own OpenXR layer, fed by the state file's zone places) would serve both games
  and is the better design to try first.
- **Moves** (the magazine's path on the slider): the hold above is the puppet hand. What stands in the way is in the APP
  first: the gun ("3046") and the move ("mag-insert") are fixed words in `Tracks.cs` / `Link.cs`, and `EnsureTracks` is
  Village-only. So: the state file names the gun's moves (`"moves": [{"id", "steps"}]`), the app keys `tracks.json` by
  `state.Gun` and shows the moves the game names; then the port drives its own reload parts from the keys
  (`vr_hand_reload.cpp`, `vr_gun_parts.cpp`: `well_in` 0..1 and the slide's travel are already single numbers; the
  magazine in the left hand is drawn by `vr_gun_model.cpp`'s left-hand role).
- **Body**: lengths in the port's own two-bone solve (`vr_hand_ik.cpp`), widths in the bone table.
- **Timings**: the gun's animation time (`sub_821D3DA0`'s time argument, r8) for FIRE held on a frame; the kick's keys.
- **Village's mod could offer its zones and pose state through the bridge the same way** (today: files only).

## Next steps, in order

1. (Done 2026-12-11 evening: steps 10 and 11 run, see their "Run" lines.) Left of it: the blend seen while it happens.
2. The zone and holster spheres (Tefa decides which route first: asked 2026-12-11, again that evening). A read of both
   (`the-darkness-vr` engine-research/2026-12-11-reader-sphere-routes.md): Hand Freeze's layer cannot draw (no
   swapchain, no frame end) and its shared block must not grow; **Window View's layer already draws quads in the room every
   headset frame** (its laser dot), so route A is best built there: a ring is the laser dot with a hole, fed by a new
   shared block the app writes from the state's zone and spot places; about 350-400 lines, no SDK rebuild; first a cheap
   check that Window View loads in the port at all. Route B (the port's SDK patch 19 grown to many quads): the ring and
   the drawn gun come from the same sample so they never drift, but an SDK patch and rebuild, and The Darkness only.
   Both: a disc facing the eyes, at the right depth but always on top (no hiding behind the gun or walls).
3. Moves: the app's gun and move words from the state file, then the port's reload parts on the keys. The plan, file by
   file with line numbers, is read and written (`the-darkness-vr` engine-research/2026-12-11-reader-moves-plan.md):
   Village's mod needs no change (it already reads any gun and move from tracks.json); the app's fixed words are
   Tracks.cs GUN / MOVE, Link.cs STEPS and EnsureTracks, and a few MainWindow / Shell lines; a state without "moves"
   keeps Village exactly as today. In the port only the three pistols have a live magazine well.
4. (2026-12-28: steps 14 to 16 are BUILT AND RUN on the simulator, not worn; Timings' own half is step 16: hand spheres, and the body's widths and hand size.) Left, in order:
   the run of both (`dk_spheres.py`, `dk_limbs.py`), then the gun's shapes and the body's spheres (builds 2 and 3 of the
   spheres plan), the body's LENGTHS (the game's arm solve read first), Timings (FIRE held on a frame, PLAY SLOW, the
   kick), and the spheres drawn in the picture. Each is sized in `the-darkness-vr`
   engine-research/2026-12-28-body-length-and-timings-plan.md.

## Fallout (TTW VR): step 1 (2026-12-22, no game run): the link and the fly camera on someone else's VR mod

The fifth game, and the first where the VR is NOT ours: KUPOkinz's TTWVR (one xNVSE plugin) makes the headset picture,
and nothing of his is changed. Our game part is a small xNVSE add-on of our own beside it
(`it-never-gets-old-vr` `evp/ngo_evp.cpp`, 32-bit C++).

**What the app needed:** the heartbeat state file, and a camera that can fly while the body stays put.
**Where things were found:**
- *The folder.* The game runs under Mod Organizer, which shows it a pretend Data folder the app cannot see. So the
  shared folder is a real one both sides can name without knowing each other: Documents / My Games / FalloutNV / EVP,
  looked up at run time on both sides (the add-on asks Windows for Documents; the app uses the same lookup).
- *The fly camera.* Seen on the simulator the same morning: TTWVR walks the body with the head (1 m of head moved the
  player), and the game's own free camera freezes the headset picture. So the game part holds the body: when `fly`
  comes on it notes where the player stands, and every main-loop pass it puts a drifted player back with the game's
  own SetPos. This corrects AFTER TTWVR's move (once per loop), it does not stop the move at its source: a picture may
  show one frame's drift while the camera is being moved. The state file carries `hold.drift` and `hold.put_backs`, and
  the log has each put-back's before / after, so the first run tells whether that is good enough.
- *The weapon in hand.* The game's own "current weapon" call on the player; the state's `gun` is the weapon's form id,
  `gunname` its plain name.
**What was written:** the add-on (heartbeat 5 times a second, `"tabs": ["freeze"]`, the hold); in the app
`GameKind.Fallout` (known by `FalloutNV.exe`, the folder above, a status line, weapons named by the state's `gunname`).
**Proven:** `[compile-verified 2026-12-22]` both sides build; the app's self-test has a Fallout line (162 pass). NOT RUN:
the add-on sits in its own Mod Organizer mod, unticked, until a desk start is allowed.
**For the universal list:** item 15: *under a mod manager with a pretend game folder, the shared folder must be a real
one both sides can find by themselves (Documents / My Games / the game).* Item 16: *on a VR mod that is not ours, the
fly camera is "hold the body against the VR mod's own roomscale move"; first as a put-back after the move, at its
source only if the put-back shows.*
**Next for Fallout:** the desk start (does the hold hold; does Freeze's layer load into FalloutNV.exe), then the room
places (`hmd_room`, `cam_w`, the hands) so the app's helpers and the robot's hands have something to stand on.

### Fallout step 1, first run (2026-12-22 afternoon, the OpenXR Simulator with VR Bench, one start)

**Proven** `[verified-live 2026-12-22, n=1 unless said]`:
- The heartbeat is there from the first second in play (the 10mm Pistol named, `"tabs": ["freeze"]`), n=2 starts.
- The app, started with `--game <the game folder>`, says "game folder Fallout" and "the mod says: in play" in its
  start-up diary.
- **The hold holds.** Fly off, the pretend head 1 m to the side: the player moved about 52 game units. Fly on, the same
  head move: the player's place unchanged to the hundredth; 12 put-backs, each undoing 1 to 7 units. The app's own fly
  key switched it on (`"fly": true` in `evp.json`, the game part's log "fly ON: the player is held"), and closing the
  app ended it (the file goes stale, fly off).
**Not seen yet:** whether one frame of drift shows in the eye picture as a wobble (the put-back comes after TTWVR's
move); whether Hand Freeze's 32-bit layer really loads into the game (it is registered and on for this user; a 64-bit
shell cannot list a 32-bit program's modules, so check from the layer's own log).
**For the universal list:** item 16 holds as written: the put-back after the move is enough to keep the body in place;
moving the hold to the source waits for a wobble actually seen.
**Next for Fallout:** the room places (`hmd_room`, `cam_w`, the hands), then Freeze.

## Ashes 2063 (our GZDoom VR engine): step 1 (2026-12-22, no game run yet): the link and the fly camera inside an engine we build

The sixth game, and the first where the game part is not a plugin or a port's file but a few lines in the ENGINE itself
(GZDoom VR 4.13 through OpenVR, our own build; `ashes-2063-weapons` `engine/evp_link.h` and the patch
`engine/gzdoomvr-evp-link.patch`). Tefa, 2026-12-22: *"is it possible to port EVP over to Ashes as well?"*, then *"EVP
first and we really need to log everything down when adding EVP to all sorts of different games, to make it easier in
the future"*. Board row ASH-066.

**What the app needed:** the heartbeat state file, and a camera that can fly while the body stays put.
**Where things were found (all in one file of the engine, the headset code):**
- *The folder.* `evp` beside the program, the same choice as Condemned 2 and Silent Hill 2. The engine knows its own
  folder (`progdir`) and makes `evp` once at its start, so the app has somewhere to write.
- *One place where the head enters the game.* Every frame the engine asks the headset for all poses in one call and
  everything after it (the player's turn and pitch, walking by the head, where the hands are in the world, the body
  rig, the head's place handed to scripts) reads the head from that one list. So the hold is one line: when `fly`
  comes on, the head is copied; while it is on, the copy is put back into the list before anything reads it.
- *Three places where only the PICTURE is made.* The eye's shift from the player (one function), the view's yaw, and
  the view's pitch and roll (set once a frame, after the game's own view is set up). The flying head is applied
  there and nowhere else: its walk from the kept head goes into the eye's shift, its turn into the view. One trap,
  found by reading: the eye's shift works out "how far is the room turned from the map" from the view's yaw, so the
  flight's turn has to be taken out again there, or the whole room (hands included) would swing with the camera.
- *The hands.* The controllers stay as they are in the list, so the hands stay where the controllers are, measured
  against the kept head.
- *The weapon in hand.* The engine's own "ready weapon"; its class name is the plain name (`gunname`), and the number
  the app keys its files by is made from that name (the same weapon gives the same number at every start).
- *The places.* Room places, metres, +Y up, as the headset gives them: `cam_w` = `hmd_room` = the kept head, so the
  app's world-to-room map is the room itself (The Darkness's choice); `fly_w` = the real, flying head (new here,
  for checking a flight from the state file); `gun_w` = the weapon hand's controller; `rhand_w`, `lhand_w`.
**What was written:** the engine side: `evp_link.h` (plain C++, no engine types: the two files, the freshness rule,
the pose into seven numbers) and about seventy lines in the headset code; switches `vr_evp` (on) and `vr_evp_debug`
(a line a second in the console). State only while the app is there (universal item 17); `"tabs": ["freeze"]`. The
app: `GameKind.Ashes`, known by `gzdoomvr.exe`, data folder `evp` beside it, a status line, weapons named by the
state's `gunname`.
**Proven:** `[compile-verified 2026-12-22]` the engine builds; the header's own test passes without the game (18
checks: the half-written file, the two-second rule, four writes a second, the folder, the pose maths; `engine/
run_evp_link_test.bat`); the app's self-test has an Ashes line (163 pass). NOT RUN in the game: a first run on the
pretend headset waits for Tefa's word (he asked to be asked before every start that day).
**Not known until it runs:** whether setting the view's turn where it is set reaches every part of the drawing (the
level's hidden-surface cut is made from the view's yaw; a wrong one would show as walls missing at the picture's
edge while flown); whether a body made of world pieces (presidentkoopa's pack) hides pieces it thinks are out of
view, since it judges that from the kept head (its own switch `rsqav_cull` turns that off).
**For the universal list:** item 21: *in an engine we build ourselves, look for the ONE call where the head enters
the game and the few places where only the picture is made; the fly camera is then "put the kept head back at the
first, apply the real head at the second", with no hook and no per-feature hold.* Item 22: *when the weapon has no
number of its own, make one from its name, the same at every start, and send the name beside it.* Item 23: *send the
real head beside the kept one (`fly_w`), so a flight can be checked from the state file alone.* Item 24: *if any
place computes "room against map" from the view's turn, the flight's turn must be taken out there.*
### Ashes, the first run (2026-12-22 afternoon, the OpenXR Simulator with VR Bench, engine a9faae1)

One run, `ashes-2063-weapons` `body/quest-avatar/run_evp_sim.py` (it plays the app's part by writing `evp.json`
itself, then starts the real app). `[verified-live 2026-12-22, simulator, n=1]`
- **The link:** the engine made `evp` at its start; no state file before `evp.json` was there; then
  `"game":"ashes-2063"`, `"tabs":["freeze","game"]`, `"gunname":"revolver"`, the head twice, the flying head, the gun
  and both hands; rewritten four times a second, 0 failed writes.
- **The fly camera:** FLY on, the head moved 60 cm aside and back and turned 40 degrees. The body pack's own line (the
  body's yaw and the right arm's angles) read the same to the degree before and while flown; the state file said kept
  head (0, 1.62, 0), real head (0.25, 1.62, -0.55); the picture shows the body from beside and above, every wall in
  place (the hidden-surface worry of step 1 did not show). The control, the same head with FLY off: the body's yaw
  went 90 to 95 and the arm's angles changed, so the measure does see a body that follows.
- **The Game tab's pipe:** 82 settings listed (52 `vr.*`, 30 `rsqav.*`). `rsqav.grip_fwd` set to 3.5 and read 3.5 a
  second and a half later (after the half-second hold the stand-in is read back from the setting, so the setting took
  it), then put back to 0. A pack's per-player setting takes a change sent down the console's road.
- **The real app:** started minimised with `--game <the engine's folder>`: "Ashes 2063, in play, revolver | fly off |
  first step: the fly camera and Freeze"; its own `evp.json` took over from the script's without a gap in the log.
**Seen, not a fault of the link:** the body pack hides pieces it thinks are out of view (judged from the kept head),
so the run switched that off (`rsqav_cull 0`); with it on, a flown picture would miss pieces. A game part that draws
a body in pieces needs that switch offered or held off while flying (universal item 27).
**Not done in this run:** the app's own FLY button and its camera helpers ("Look at the gun", "round") were not
pressed; the Game tab's rows were not read from the app's window (the pipe was asked directly).

### Ashes, step 3 (2026-12-22, no game run yet): zone spheres, the weapon's grip zone, and a body spot that does something

Tefa, 2026-12-22: *"zone spheres, then right hip swap please"*; the hip: *"we won't have any other holsters excent
right hip, for quick weapon change between two last used weapons"* (ASH-065).
**What the app needed:** its two zone files read (`zones.json`, `zones_open.json`), each zone told back in the state
file (`zones`: the weapon's; `spots`: the body's; a place in the room, a size, the hand's distance), and the open
row's sphere drawn in the world.
**Where things were found:**
- *A sphere with no model and no texture.* The engine draws the map's own particles (small lit squares with depth).
  Three rings of twenty dots, put out anew every game tic with a life of two tics, are a sphere that needs no asset,
  costs sixty dots, and is hidden by walls and bodies like anything else in the map. Particles live by game tics,
  not by drawn frames, so the dots are put out once a tic, never once a frame.
- *Room to map.* The hands already go through one chain from a room pose to the map; an empty pose (no turn, at the
  room's middle) through the same chain gives the one matrix every room place is put through, so a sphere can never
  sit off from the hands.
- *The grip zone's place.* The app means a zone in the weapon's axes (+x left, y up, z forward); the engine's weapon
  is the hand's pose tilted by one setting (`openvr_weaponRotate`). So: the app's numbers into the hand's axes, the
  same tilt, then the hand's pose. Per weapon over "default", as the app's rule says.
- *A body spot without a body.* The engine knows the head and the hands, not the hips. The hip is "so far right,
  down and forward of the head", in a body turn that follows the head only past a slack (35 degrees), so a look over
  the shoulder does not swing the hip away from the hand.
**What was written:** `evp_zones.h` (plain C++, its own test, 25 checks: a small reader for the app's json, the lookup
rule, the two files with the half-written and the three-second rules, the body's turn, in-or-out with a little
give); in the headset code the right hip (a grip press of the weapon hand in it swaps to the weapon used before; a
buzz on entering; works with or without the app), the grip zone (measured and told, NOT yet wired to the two-handed
hold), the spheres (the open row's, or all with `vr_evp_spheres`). Every number is a console setting named `vr_...`,
so step 2 puts them on the Game tab by themselves: `vr_hip_right / _down / _fwd / _reach / _slack`,
`vr_grip_zone_fwd / _up / _size`, `vr_evp_sphere_dot`. State: `"tabs"` now has `zones`.
**Proven:** `[compile-verified 2026-12-22]`; both headers' tests pass without the game (25 and 18). NOT RUN.
**Not known until it runs:** whether the Grip zones tab shows the one row this game sends; whether sixty dots read as
a sphere at arm's length; whether the grip press at the hip also fires whatever the grip is bound to in the game
(the engine still passes the button on).
**For the universal list:** item 28: *a sphere can be drawn with whatever the engine already draws in the world
(particles); it needs no model.* Item 29: *put room places through the same chain the hands use, by one matrix made
from an empty pose.* Item 30: *numbers that are console settings need no row built for them: name them by the
group's word.* Item 31: *a body spot on a game with no body: measured from the head, in a turn that follows the head
only past a slack.*

### Ashes, step 3 run (2026-12-22 evening, the OpenXR Simulator with VR Bench, two runs, engine c57e8c3 then f577531)

`python body/quest-avatar/run_evp_sim.py zones` (the script plays the app's part for the files, then starts the real
app). `[verified-live 2026-12-22, simulator, n=2; the hip's side n=1 after its fix]`
- **The first run found a fault of mine:** the hip spot was 20 cm to the head's LEFT. The body's forward and right
  were built from the turn with the wrong sign. Seen in the picture (the right hand reaching across the body) before
  the numbers; the run script now says the side by numbers (the head's own right axis from its turn in the state
  file). After the fix: "0.20 m to the head's RIGHT, 0.70 m below it".
- **The hip's swap:** a second weapon handed to the pretend player (Crowbar, the revolver before it); the weapon hand
  moved to the hip (10 cm from its middle), grip pressed: revolver; pressed again: Crowbar; the log's "Hip: swap to"
  twice. A grip press with the hands up in front: no swap.
- **The grip zone:** the state row with the built-in numbers (size 0.10); `zones.json` with a default grip of
  z 0.40, y 0.05, size 0.16: the row moved and grew within the second; file removed: the built-in numbers again.
- **The spheres:** the open row's sphere is in the pictures as rings of dots: green by the gun hand for `grip`, amber
  by the right boot for `right_hip`, white while the hand is in it; with no row open, none. The dots are thin at
  0.6 map units (`vr_evp_sphere_dot`).
- **The real app:** status "Ashes 2063, in play, Crowbar"; its Grip zones tab shows one row, "Front Grip, Size 100 mm".
- **The settings on the pipe:** 93 now (63 `vr.*`, 30 `rsqav.*`): the new hip and grip-zone numbers came by themselves.
**Not established:** where the grip sphere sits against the drawn gun (the pretend controllers reach the engine 10 cm
from where the script puts them, so "ahead of the hand" could not be judged); whether the grip press at the hip also
fires what the grip is bound to; anything on a real headset.
**For the universal list:** item 32: *a spot named by a side ("right hip") gets a check that says the side in words,
from the head's own axis; a picture alone took a second look to read.*

**Next for Ashes:** the app's own FLY button and camera helpers pressed, and the Game tab's rows read from its window; then zone spheres drawn in the world and the grip zones for Ashes's guns; the body pack's cull switch held off while flying.

### Ashes, step 4 (2026-12-22 night, written with no game running, then two runs on the OpenXR Simulator with VR Bench, engine 95b83d9): a zone that DOES the hold

*Needed (Tefa's Ashes hand rules, 2026-12-17: both hands on every weapon, the left grip LETS GO):* the grip zone was
only measured and shown; it had to decide something. *Found:* the engine already had a two-handed aim for long guns,
asked for by the weapons mod through one flag on the player (`TwoHandedAim`), with the gun drawn along the hand line.
So the hold did not need a new aim, only ONE yes/no that everything else reads. *Written:* `evpz::GripHold(held,
inZone, letGoButton, always)` in `evp_zones.h` (7 more checks, 32 in all); in the engine two settings, `vr_grip_hold`
and `vr_grip_hold_always` (both show up on the Game tab by themselves, because the bridge offers every `vr_` setting);
the yes/no gates the two-handed aim and its drawing; with a weapon that is NOT a long gun the off hand is REPORTED on
the grip zone's middle (the same value every hand-drawing reads: the mods' `OffhandPos`, and our own body rig's hand
input), so whichever body is loaded draws the hand on the weapon without knowing why; a read-only `OffhandOnWeapon`
for mods; a short buzz in the off hand when the hold starts. *Proven* `[verified-live 2026-12-22, simulator, n=1]`
(`python body/quest-avatar/run_evp_sim.py hold`, 13 steps, all pass on the second run): on at the start by the rule;
left grip held: off; the zone way (`vr_grip_hold_always 0`): stays off with the hand away, starts with the hand in
the zone, STAYS with the hand 47 cm away (reported on the weapon: 0.47 m from the controller), left grip lets go,
stays off after; the rule again: back on by itself; a pretend long gun: the gun drawn along the hand line while held
("two-handed DRAW: on, hands 0.41 m apart"), "off -- the off hand is not on the weapon" with the left grip held, on
again when it is up, and no hand docking with a long gun; the test script's own ZScript read `OffhandOnWeapon`
flipping in step. In the pictures the body pack's left arm reaches to the weapon while held and is back at the
controller when let go. *The first run's one failure was the test's:* the pretend left hand reached the engine 10.2 cm
from where the script put it, the zone is 10 cm. *Not proven:* how it feels; the hand's own place on each weapon (the
zone's numbers are one built-in spot for every weapon until Tefa places them in the window); a real long gun from the
weapons mod (the test set the flag itself); the left grip is also "run" in Ashes VR, so running lets go; nothing on a
real headset.

**For the universal list:** item 33: *a zone that holds needs three things settled before any code: what starts the
hold, what ends it, and whether leaving the zone ends it. Write them as one pure yes/no function and test that; the
engine only feeds it.* Item 34: *dock a hand by changing the ONE value every hand-drawing reads, not each drawing.*
Item 35: *a pretend hand does not land where the script puts it (10 cm here): read the hand back from the state file,
correct, and place it again before judging a zone of that size.*

### Ashes, step 5 (2026-12-24, written, its files tested alone, not built into the engine or run yet): finger poses, and a whole RELOAD under the slider, with no change to the app

*Needed:* the finger poses are made by Tefa, for the hold on each gun and along a reload. *Found:* the app needs nothing
new. A row the game names in `"partmoves"` gets the slider, the keys and the keyed fingers, whatever the move is; so the
grip row offers a move called `reload` ("Reload", spot `reload`), and step 0..60 is how far through the reload the gun is.
*Written:* `evp_poses.h` (plain C++, 28 checks: `run_evp_poses_test.bat` in the Ashes repo): the window's word (`puppet`,
`move`, `step`, `zone`, `lg`, `show_spot`), the pose files, the keys of `tracks.json`, and the hand's 45 numbers told back.
In the engine: the gun is drawn as the picture that plays at that step whatever it is doing, the left hand sits where the
reload has it, moved and turned by the keys; saved fingers are taken up while the game runs.
*Different here:* the game already has a starting hand for every picture (`HANDHOLD.json`), so a key's fingers are laid
over it as a DIFFERENCE: exact at the key, and between keys the game's own hand goes on moving. The file's angle order is
the app's (rotate, separate, curl), the right hand's first and third with the other sign.
*Proven:* the maths and the files `[verified-numerically 2026-12-24]`. *Not proven:* everything seen: the frozen gun, the
hand on the slider, a pose saved in the window turning up on the hand.

**For the universal list:** item 36: *a move under the slider need not be one part being pulled: anything with a start and an
end can be step 0..60, a whole reload included.* Item 37: *where the game already moves the hand by itself, lay the saved
poses over it as differences at the keys, or the game's own movement between two keys is lost.*

### Ashes, step 2 (2026-12-22, no game run yet): the Game tab from the engine's own settings list

**What the app needed:** tunables by name with a sentence each (universal item 6), so the Game tab fills itself.
**Where it was found:** the engine already has every tunable in one list: its console settings, each with a name, a
type (yes/no, whole number, number) and sometimes a sentence. A loaded pack's settings are in the same list, so the
whole-body pack's hand numbers (`rsqav_grip_fwd`, `rsqav_hand_yaw` ...) are there with no work per setting.
**What was written:** the bridge's one C file compiled into the engine as it is (`evpbridge/bridge.c`), and
`evp_bridge.cpp`: every setting whose name starts with a word in `vr_evp_groups` (`vr rsqav` at first) is offered as
`<word>.<rest>`, so the tab groups by that word; yes/no settings carry the `[switch]` tag. The list is made at the
first frame of play (a pack's settings do not exist before the game is loaded) and only when the app has shown up.
**The trap, and the way round it:** the bridge answers on a thread of its own, and console settings may only be
touched on the game's thread. So each offered setting gets a small stand-in number the bridge reads and writes, and
the game's thread carries changes across ten times a second: a stand-in the app changed is sent down the console's
own road (`name value`, as if typed, so every kind of setting takes it the right way), a setting the game changed is
copied to its stand-in. A change just sent is not read back for half a second, or the old value (the console acts at
its next turn) would overwrite the new one in the stand-in.
**Proven:** `[compile-verified 2026-12-22]` builds and links. NOT RUN.
**Not known until it runs:** how many settings the two words give (the bridge holds 256; 240 are taken at most, the
log line says when some were left out); whether a pack's per-player settings take a change sent this way at once.
**For the universal list:** item 25: *where the engine has its own settings list, offer it through the bridge by
name prefix instead of registering values one by one.* Item 26: *values owned by the game's thread get a stand-in
the bridge may touch, carried across on the game's thread; after sending a change, wait before reading back.*

## Silent Hill 2: steps 1-4 (2026-12-22, the OpenXR Simulator with VR Bench, plugin builds 163 to 166)

The fourth game with a part of our own inside, and the first on Unreal through UEVR: our C++ plugin `sh2vr` runs beside
a Lua pack that still owns some of the body. Source: `silent-hill-2-remake-vr` `dev-archive/native/src`.

**Step 1, the link (`evplink.cpp`, build 163).** *Needed:* the heartbeat. *Found:* UEVR hands out the head and both
grips in its own tracking space (metres, +Y up), the same space the simulator's head lives in; the weapon in hand by
its class name. *Written:* a file thread (looks at `evp.json` every 50 ms, writes `evp_state.json` four times a second
ONLY while `evp.json` is fresh) and a game-thread tick that copies poses into a locked snapshot. *Proven*
`[verified-live, n=2 guns]`: the status line "Silent Hill 2, in play, the shotgun", then "the pistol" after the robot
drew it; 0 state files before the app was opened.

**Step 2, the Game tab (`gamevalues.cpp`, `keyfile.h`, build 163).** *Needed:* the arms' tuning by name. *Found:* it
lives in `sh2vr_arms.txt`, one `key numbers` line per key, read by its owner once a second; no file = everything off.
*Written:* ten `arms.*` values as functions over that file (get reads the line, set rewrites only that line through a
temporary file); `arms.headanchor_on` is the line with or without a leading `#`. *Proven* `[verified-live, n=1]`: the
tab's + on `arms.headanchor_down` wrote `#headanchor 32 8 0.2` (still off), + on `arms.headanchor_on` made it
`headanchor 32 8 0.2` and the mod logged "ON (32 cm below ...)", - gave 22, off put the `#` back; the app wrote no kept
file. 15 text checks pass without the game (`tests/keyfile_test.cpp`).

**Step 3, the Holsters tab (`holsterfile.cpp`, build 164).** *Needed:* the body spots as `holster.<spot>_right / _up /
_fwd`. *Found:* a fixed table in the source. *Written:* a file of their own (`sh2vr_holsters.txt`: a line per spot, and
`reach <in> <out>`), no file = the table; fifteen place values, `holster.enter`, `holster.leave`, and five read-only
`holster.<spot>_dist`. *Proven* `[verified-live, n=1]`: the tab says "5 body spots"; right hip, + five times on down /
up: the file `right_hip 20 -30 10`, the mod's log, the hand's distance 0.304 -> 0.300 m; file removed: the table again,
and the robot drew the pistol there.

**Step 4, the fly camera (`flyhold.cpp`, builds 165 and 166).** *Needed:* everything that follows the head to stay.
*Found (a reader's note, `engine-research/readers/2026-12-22-reader-evp-fly-camera.md`):* two functions hand out the head
in the plugin (the body spots in the room, the shoulders in the world); James's walk after the head is UEVR's own
roomscale, which the plugin already switches off for cutscenes; James's TURN is the pack's (`main.lua` re-centres the
view and writes the control rotation each tick; `libs/input.lua` turns the body to the view). *Written:* one kept
head, taken when `fly` comes on, behind those two functions; one more reason in the roomscale switch; a Lua flag
`SH2VR_FLY` honoured in both pack files. *Proven* `[verified-live, n=1]`: camera 78 cm aside, turned 90 degrees: James
0.0 cm, 0.0 degrees (build 165, without the `input.lua` hold: 90 degrees); the pistol drawn at the held hip spot while
flying; a picture shows James from the side. *Not proven:* the roomscale switch (not on in that start), the
shoulders' hold with `headanchor` on, anything on a real headset.

**For the universal list:** item 17: *write the state only while the app is there.* Item 18: *a keyed switch file
gets its OFF as a commented line, so the numbers survive.* Item 19: *offer a measured distance beside every place
value.* Item 20: *on a game where a script layer owns the body's turn, count the places that follow the head before
building the hold; a measuring switch (fly without hold) finds the one that was missed.*

**Next for Silent Hill 2:** the grip zones (the pistol's slide and magazine seat first: the only two the plugin owns;
the long guns' rules live in the pack), which needs the plugin's world-to-room map shared and the app's zone rows
named for this game.

## Step 18 (2027-01-01, no game run): the game's half written ONCE: `gamehalf/evp_half.h`

**What it is:** steps 1 to 17 and the other games' first steps each wrote the same link, readers and state file again. They are now one
header a game takes in unchanged, and one class the game fills in (`docs/SHARED-HALF.md`). A new game's steps become: the class's first
four answers (the link and the fly camera), then one answer per tab.
**Proven:** `[verified-numerically 2027-01-01, 40 of 40]`, `[verified-live 2027-01-01, the pretend game and the real window, 49 of 49, n=1]`;
builds with both compilers on this PC. No real game yet.
**For the universal list:** item 46: *a game part says "fitted" for every row the gun really has; whether the app tuned it is another
word ("tuned").* Item 47: *after placing a hand, ask where the hands are again before writing the state.* Item 48: *a zone is a shape of
nodes and links about a middle that may ride a part; "how far in" (0 at the edge, 1 at the middle) is a number every shape can give,
and the hand's way onto a part is a move played by that number.* Item 49: *prove a new game part against the real window through its
test hook, not only against its file formats.*

## Step 19 (2027-01-01, no game run): the shared half grows a dock, the hand's way in, the shot clock and the aim

**What was written:** `gamehalf/evp_half.h` (the hands every frame: the app's hand, the half's own dock, a hand coming onto a row by
depth), `evp_half_shot.h` (The Darkness's shot clock and kick, lifted with its tests), `evp_half_read.h` (the readers, split off).
**Proven:** `[verified-numerically 2027-01-01, 73 of 73]`, `[verified-live 2027-01-01, the pretend game and the real window, 68 of 68, n=2]`.
**For the universal list:** item 50: *files are looked at a few times a second, hands are worked out every frame.* Item 51: *the game
part is asked for the controller's place; the drawn hand is the answer, never the question.* Item 52: *a game with no hand code of its
own gets the hold from the shared half: inside the zone and the grip button held = on the row until the button is let go.*

## Step 20 (2027-01-01, no game run): a game announces itself; the window lists games and can stay behind (RE8-371)

**What the app needed:** to know a game it was never told about, and to be used while the game keeps the front.
**What was written:** `Half::Announce` (one small file per game in `%LOCALAPPDATA%\EnhancedVRPresence\games`), `app/Games.cs`
(`GameKind.Shared`, the GAME list, STAY BEHIND), two lines in `Input.cs` (the camera's keys while the game is in front).
**Proven:** `[verified-live 2027-01-01, the pretend game and the real window, n=1]` for the list and the announced game;
`[compile-verified]` only for the keys with a game in front.
**For the universal list:** item 53: *a game part announces itself (name, program, shared folder); the app needs no line per game.*
Item 54: *every key the app needs must work with the GAME in front; taking the front is a choice the person can switch off.*

## Step 21 (2027-01-01, no game run): the window edits a zone's nodes and its animation zone; rows come from the game

**What was written:** `app/ZoneNodes.cs` (the node row and `ZoneShapes`, the two lists in zones.json), `TabZones.cs` (up to 16 rows read from
an announced game's state, each by the game's own `"label"`), the shared half's reading of `len` / `axis`.
**Proven:** `[verified-live 2027-01-01, the pretend game and the real window through its test hook, n=1]`; no real game, and no eye on a shape.
**For the universal list:** item 55: *a game lists its own rows and names them; the app keeps no list of rows per game.* Item 56: *an old
key (`len`, `axis`) keeps its meaning in the new reader, so what a person tuned before still holds.*

## Step 22 (2027-01-01, Silent Hill 2 b254 to b261): the shared half in its first real game

**What was written:** in the game: one class and two small files (docs/GAMES-LOG.md, the entry of this date); in the half: `PathOf` / `Utf8`,
`Files` (`UseFileThread`: every read and the state's write on threads of the half's own), `LateWriter`, `CostMax` (the half's own meter),
a row's hand turn (`tx` `ty` `tz`), the slow look while the app is away; `tools/live_test.py` (a RUNNING game asked the app's questions).
**Proven:** `[verified-live 2027-01-01, the OpenXR Simulator with VR Bench, six guns, n=1 each; the handgun n=4]`; `gamehalf`'s own tests
76 of 76 and `tools/half_test.py --app` 81 of 81, run both with the files read directly and from the thread.
**For the universal list:** item 57: *the half never touches the disk inside a game's frame* (`UseFileThread`); measure with `CostMax`
before guessing. Item 58: *a game part reads its gun's axes from the gun* (a muzzle socket), never from another gun's. Item 59: *a hand is
never held on the thing it carries.* Item 60: *joints kept in the parent's frame are written on a change, not every frame.* Item 61:
*a new game's first test is `tools/live_test.py <id>`*: the link, every row held, a pose per row read back from the bones.

## Step 23 (2027-01-01, no game run): the row's hand turn in the window

**What was written:** three sliders on a Grip zones row (`tx` `ty` `tz` in `zones.json`, degrees, this gun's own), shown for a game on the
shared half; the half's state says each row's turn. **Proven:** `[verified-numerically 2027-01-01]` on the pretend game with the real
window, 87 of 87 (docs/GAMES-LOG.md, the entry of this date, midday). **A game part has nothing to do:** `Hold::turnDeg` already carries
the row's turn plus the move's; a game only has to turn the hand by it about the GUN's axes (item 62: *a hold's turn is about the gun's
x y z, applied over the turn the game's own part has built in, so 0 0 0 always means "as the game had it"*).

## Step 24 (2027-01-01, Silent Hill 2 b262): the held hand's angle from the gun, proven by numbers

**What was written:** in the game, a hold's turn = the hand laid on the gun's axes + the row's built-in turn + `Hold::turnDeg`; the state's
`lhand_fingers` / `lhand_palm`. Here: `tools/live_turn.py`, two lines in `tools/live_test.py`. **Proven:** `[verified-live 2027-01-01,
simulator, six guns]` (docs/GAMES-LOG.md, the entry of this date). **For the universal list:** item 63: *a held hand's angle is built
from the gun, the row and numbers; the same three give the same hand every time.* Item 64: *the turn is the right-hand rule in the
gun's axes (+x left, y up, z forward), about x, then y, then z; a game in a left-handed world flips each sign, and measures that it did.*
Item 65: *a game says its drawn hand's fingers and palm directions in the state (`lhand_fingers`, `lhand_palm`, unit, gun axes):
`tools/live_turn.py` then sets a row's first numbers and `tools/live_test.py` proves the sliders.*

## Step 25 (2027-01-01, Silent Hill 2 b263): Timings on a game whose mod draws the gun

**What was written:** in the game, a shot event to `Half::Shot`, `UseShotClock(true)`, `KickNow` on the gun hand after its smoothing,
the state's `rhand_off_cm`; here `tools/live_shot.py`. **Proven:** `[verified-live 2027-01-01, simulator, the handgun]` 11 of 11
(docs/GAMES-LOG.md, the entry of this date). **For the universal list:** item 66: *the kick is laid on what the gun hangs on, last,
after every smoothing.* Item 67: *a game says its gun hand's offset from its controller (`rhand_off_cm`: left / up / forward cm in the
gun's axes); `tools/live_shot.py` proves the Timings tab on it with one command that fires a shot.*

## Step 26 (2027-01-01, Silent Hill 2 b264): the gun hand's own row, and a part's pull on every gun

**What was written:** in the game, `Docked` for two more parts and `Part`'s `pulled` from the real hand; the gun hand placed on its own
gun's bolt by first locking the gun to the other controller (the game's own mode, entered by the app's hold) and putting its place in the
hand back after; a table of how each gun's part is shown pulled; the state's `held_reach`. Here `tools/live_pull.py`.
**Proven:** `[verified-live 2027-01-01, simulator, six guns]` (docs/GAMES-LOG.md, the entry of this date).
**For the universal list:** item 68: *a row of the GUN hand is placed only after the gun is taken off that hand; its place in the hand
is read before and put back by the same code after.* Item 69: *a game says a held hand's reach (`held_reach`: the hold from that
shoulder in arm lengths, left and right, -1 = not held); a hold beyond 1 is not judged by the tests.* Item 70: *every part has a KIND of
showing: really moved (slide, turn, drop, swing), two places only, or not drawn moved; in the last two the row rides the pull, from the
part's HOME place.* Item 71: *`PullPart(new, on)` can come before `PullPart(old, off)` in one tick: keep what is shown per part.*
Item 72: *`tools/live_pull.py <game id>` proves the Moves slider on a running game, row by row.*

## Step 27 (2027-01-01, no game run): the window draws a row's shape; the spot list comes from the game

**What was written:** `app/ZonePicture.cs` (the picture and its place beside the tuners), `SpotList.ForShared` and its use in
`TabSpots.cs`; in the half five state keys (`zones[].at`, `.onpart`, `.spot`, `.side`, `lspot_at` / `rspot_at`).
**Proven:** `[verified-live 2027-01-01, the pretend game, n=2]` 107 of 107 twice (docs/GAMES-LOG.md, the entry of this date).
**For the universal list:** item 73: *a game part says, per row, where the row stands on its part (`at`, `onpart`) and the hand's
spot word and side (`spot`, `side`); a window must not guess a pose file's name from a row's NAME.* Item 74: *a picture in a helper
window is drawn once per change into a bitmap and reports what it drew (counts, the lit node, how often drawn) through the test
hook, so "still" and "right" are both tested without a person.* Item 75: *a thing added beside a tab's controls widens the window
by its own width while it shows and gives the width back after; a scrollbar's width is always counted in (a tall page brings one
and takes the room).* Item 76: *a game that has taken the half in is one copy behind after any change to `gamehalf/`: say so in
the log, and make the window fall back on what the older copy says.*

## Step 28 (2027-01-01, Village b330 on the pretend headset): a game on its OWN half takes the shape maths

**What was written:** in Village's plugin `evp_half_shapes.h` (this repo's, copied whole), `zoneshape.h`, `zonenear.h / .cpp`, and a few lines
each in `leftgrip.cpp`, `approach.cpp`, `puppet.cpp`, `handpose.cpp`; here `ZoneShapesTold` (`app/ZonePicture.cs`), the node row's words
(`app/ZoneNodes.cs`), `tools/live_village_shape.py`, ten lines in `tools/half_test.py`.
**Proven:** docs/GAMES-LOG.md, the entry of this date; the game's note `2027-01-01c`.
**For the universal list:** item 77: *a game part that is not on the shared half takes a NEW thing by lifting the half's header for it whole
and writing only the reader (its own json) and the place (its own axes); never a second version of the maths.* Item 78: *a key the newer
game part says and the older one does not is the version sign the window goes by (`zones[].at`); no capability flag is added for it.*
Item 79: *"a row with none of the new keys behaves exactly as before" is proven twice: the old code path is not left (a reader that answers
"nothing"), and the old sums written out again in a test agree with the new maths at thousands of points.* Item 80: *where a game's own
rule differs from the half's (nearest by line instead of by middle; which point of the hand), the game keeps its rule and the difference is
written down beside the half's.* Item 81: *before a live run, count the helper processes (one set of robot hands); a window test that
presses every button may have started its own.* Item 82: *a live test that lets the real window write into a real game's tuned file copies
the file away first, puts it back in a `finally`, and prints the hashes of the folder before and after.*

## Step 29 (2027-01-01, no game run): the Body tab's file and the Spheres tab's two in the shared half

**What was written:** `tools/lift_collision.py`; by it `gamehalf/evp_half_body.h`, `evp_half_spheres.h`, `evp_half_fingermath.h`,
`evp_half_body_test.cpp`, `evp_half_spheres_test.cpp` (The Darkness's, lifted); by hand `gamehalf/evp_half_collide.h`, seven answers in
`struct Game`, the pretend game's side, part E and nine window lines in `tools/half_test.py`, `gamehalf/evp_half_macro_test.cpp`.
In the app only `EVP_ROBOT_STANDIN` (`app/Input.cs`, F-822). No game's own part was changed.
**Proven:** docs/GAMES-LOG.md, the entry of this date.
**What a game on the half does for each file:**
- `body.json`: answer `Body` (keep the pointer's numbers); before its arm solve show the arm the longer bones (`limbs::MovesOf`), after
  the hand is placed scale the chain (`limbs::ScaleChain`) and keep the weapon's size (`limbs::KeepSize`). Say `CapBody`.
- `handzones.json`: answer `ArmShapes` (17 shapes and five bending lines, in the room) and take `HandSpheres`; measure the OTHER hand's
  fingers against them (`fm::measure`). Say `CapSpheres`. Which end of an axis is "+" on each hand is the game's `Signs`, set by a look.
- `solids.json`: answer `BodyJoint` (the fifteen parts: place, right, up, front), `RoomInWorld` and `Level` where the player walks, and add
  `PushHand`'s shift to the hand's target before the arm solve. A game's own switch goes to `Half::UseSolids`.
**For the universal list:** item 81: *a rule set proven in one game reaches the half by a lift script that fails when the source moved, and
brings the game's own tests; it is never retyped.* Item 82: *a sphere in the world is kept in the WORLD (level, the place it was made at,
its axes), in a file beside the app's; the room's place in the world is the one question the half asks.* Item 83: *the push out of a shape
is the LAST thing done to a free hand's target, and a hand held on a row is not pushed.* Item 84: *a test starts the app inside a job that
ends it with the test, and anything that would drive real hardware gets a stand-in by an environment value.*

## Step 30 (2027-01-01, The Darkness test copy b156 on the pretend headset): the second game on its OWN half takes the shape maths, and gets an approach

**What was written:** in the port `src/evp_half_shapes.h` (this repo's, copied whole), `vr_zone_shapes_logic.h`, and a few lines each in
`vr_gun_parts.cpp / .h`, `vr_zones_link.cpp`, `vr_evp_link.cpp`, `vr_gun_poses.cpp`, and the approach in `vr_one_gun.cpp`; its test
`tests/zone_shapes`, its run `build-scripts/dk_shapes.py`. Here: `ZoneShapesTold` (`app/ZonePicture.cs`), `ReadyAtRow` (`app/Approach.cs`),
one line in `app/MainWindow.cs`, `tools/live_darkness_shape.py`.
**Proven:** docs/GAMES-LOG.md, the entry of this date; the game's note `2027-01-01c`.
**For the universal list:** item 85: *before lifting "the game's X in the new shape", check the game HAS an X: a recipe written from one
game names things the next may lack (The Darkness had no hand approach; it was built, not moved).* Item 86: *a game part that finds its
json by text search must blank nested lists before it looks for a row's own keys, or a new list of objects feeds the row its first
member's numbers.* Item 87: *"the middle of a row's part" is whatever the game part can say without new research: a joint where it has
one, else the row's place before the tuning file moved it; the window only needs `at` = the row less that place.* Item 88: *a hand in no
zone says a spot word ("free"), never the empty word: the pose files and the app's spot list go by it.* Item 89: *a live test waits for
a value another thread sets on its own beat (the pose picker, five looks a second) instead of reading it at once.*
