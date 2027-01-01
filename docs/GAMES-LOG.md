# Enhanced VR Presence across games: the running log

Tefa, 2026-12-16: *"for evp, as we are planning on using it for a bunch of different games, can you start keeping a
detailed log of what you are doing with all these games, so hopefully some things will overlap and with every game, it
gets a little easyer to get it working with something else."*

**The rule:** every session that changes the app, or a game's side of it, adds an entry here before it saves. Newest
first. `PORTING.md` stays the step-by-step story of the second game (The Darkness); this file is the log across ALL
games and the place to look first when a new game is started.

**Each entry says:** the game; what was built or changed; what the app needed FROM THE GAME for it (the facts a new
game must supply); what carried over unchanged from another game; what did NOT carry over and why; the traps.

## What carries over, kept up to date (read this before starting a game)

| Piece | Needs from the game | Same for every game | Per game |
|---|---|---|---|
| The link (small files in one folder) | a part inside the game that reads and writes files a few times a second | the file names and formats (`PORTING.md`) | where the folder is |
| Fly camera | nothing but the fly switch honoured (the head must not walk the body) | the camera itself (it moves the simulated head) | what the game holds still while flying |
| Grip zones | the gun's place and turn; an anchor per part (a joint or a fixed spot) | zones as spheres in the gun's own axes, zones.json, the nearest-zone rule | each gun's joints and first numbers |
| A held hand (HAND ON) | a way to place a hand's target and solve the arm again, late in the frame | the app's side whole | the arm solve call |
| Moves on a slider | the part's joint writable each frame; whether the game puts it back by itself | keys on HOW FAR a part is pulled, not on time; tracks.json | joint names, travel line and length |
| Hand poses | finger joints by name, their angle order | pose files per weapon and spot, blended between keys | the angle order (Village: y, then x, then z) |
| **The hand band** (six sliders, 2026-12-16) | nothing new: it writes the same keys | all of it | nothing |
| Timings (FIRE, PLAY SLOW, kick) | the moment a shot leaves. Then either the gun's animation layer (its clip, frame and speed; the game's time scale: Village), or nothing more when the mod draws the gun in the hand itself: a clock of its own (The Darkness) | the keys, the panel, kick.json's reading | how a shot is recognised; whether shots follow the drawn barrel (then the kick is taken out at the shot) |
| Body, Collision, Holsters | widths and a hand's size: locals writable after the hand is placed (no solve needed); lengths: bone lengths writable before the arm solve; body-space spots | the tabs build their rows from what the game lists | the list |
| Game tab | the MCP Game Bridge in the game | everything | nothing |
| The state file only while the app is there (2026-12-22) | nothing | the game part writes only while `evp.json` is fresh | nothing |
| The link as one plain header (2026-12-22, Ashes) | an engine or port we build ourselves | `evp_link.h`: the two files, the freshness rule, a pose into seven numbers, a number from a weapon's name; its own test | where the head enters the game, where the picture is made |
| **The shared game half** (2027-01-01, `gamehalf/evp_half.h`) | one class: where the head, hands, gun and parts are; how a hand, a part and a finger are placed | the link, freshness, tabs, zones (with nodes), the hand on a row, moves and keys, the pose files and their blend, "free" as a zone, the state file | the class (`docs/SHARED-HALF.md` section 2) |

## The log

### 2027-01-01 (step E, late afternoon) · The Darkness (our port, test copy b156) · the port takes the shape maths WITHOUT taking the half: nodes, the grip animation zone, the spot "free" (DRK-039)

**Why:** The Darkness stays on its own copy of the link until February at least (`docs/SHARED-HALF.md` section 5), so nodes and the grip
animation zone reached it the way they reached Village in step D. The last building step of the January plan.

**What was done, and how much of it was new code:**
- **The maths: none.** `gamehalf/evp_half_shapes.h` copied whole into the port (`src/evp_half_shapes.h`, one line on top).
- **A reader in the game's own json** (`vr_zone_shapes_logic.h`, 190 lines with the place and "coming"): `ReadShape`'s rules on the port's
  `vr_json_mini.h`. The port's OLD finders (text search for `"x"` inside a row's braces) would have taken a NODE's x for the row's: a row's
  own numbers are now looked for in the row with everything nested blanked out.
- **One `if` in the dock** (`vr_gun_parts.cpp`): a row with nodes asks `Shape::Holds`, a row with none runs its reach.
- **The approach was NOT there to move.** Step D's recipe said "the depth of its approach in the animation zone"; the port had no HAND
  APPROACH at all (the app's `near-<row>` was taken for a hold key). So it was built: a free hand's depth in a row's shape reads
  `near-<row>` and shifts and turns the drawn hand; the app's walk from the edge (`near_dir`); the fingers' "ready at <spot>".
- **The six state keys per row**, and **a hand in no zone is the spot "free"** (it was the empty word: RE8-368 had not reached this game).
- **The window:** one more name in `ZoneShapesTold`; "ready at" takes The Darkness's own spot word from `zones[].spot` ("pump", "bolt").

**What the app needed FROM THE GAME:** the same six keys; `at` again doubles as the version sign. Nothing new.

**What carried over unchanged:** the file format, the node editor, the picture, HAND APPROACH's files and slider, the live test's shape
(`tools/live_darkness_shape.py` is `live_village_shape.py` with the game's folder and the row's name changed).

**What did NOT carry over, and why:**
- *The middle of the part.* Village has the part's JOINT. The port has no joint at hand for every gun; its part's place is where it puts
  the row BEFORE zones.json's own x y z (the model's place, or a pistol's built-in spot). So `at` = the tuned row less that place, and the
  animation zone stays on the part however the grip zone is tuned.
- *"ready at" for every row* (the half): the port says it only for a row that HAS a `near-<row>` move, as Village does, and a coming hand
  falls back on the free hand's pose files.
- *Nearest zone* needed nothing: the port already compares middles, the half's own rule.

**The traps:**
- **A recipe line that names something "as today" must be checked to exist.** The prompt for this step assumed an approach in the port.
- **A text-search json reader and nested lists:** adding a list of objects to a row silently feeds the row's own keys from the list.
- **`near` is a macro in a Windows program** (the shapes header's line 19 says so): a variable of that name does not compile.
- **The first pistol drops out of the pretend hand within a minute** (F-364): a run with an empty zone list is that, not the build.
- **Two games, one PC:** the run waited for another window's Silent Hill 2 on a PC-side watch of the task list AND the lane claim (the
  program alone went away for a build swap while the claim stayed).

**Proven:** `[verified-numerically]` the port's `zone_shapes`, 55 checks (today's reach against the lifted maths at 14,930 points);
`[verified-live 2027-01-01, pretend headset, n=2]` `dk_shapes.py` 33 of 33 (a hand 7 cm along a stretched zone docks where the 2 cm reach
does not; depth 0.30 / 0.50 / 1.00 in a 10 cm animation zone; the shift by a key; the app's walk 3.94 / 1.97 / 0 units);
`[verified-live, n=1]` `tools/live_darkness_shape.py` 8 of 8 (the real window's nodes reach the game; the file back to its hash).
Here: self-test 173, `half_test.py --app` 159 of 159 plain and with the file thread. Not seen: the headset.

### 2027-01-01 (step F, afternoon) · every game on the shared half (no game run) · the Body tab's file and the Spheres tab's two: body.json, handzones.json, solids.json; the app-alone sweep can no longer start the robot hands (F-822)

**Why:** the last three files every game still wrote its own reader for. Collision is last in Tefa's order, so nothing in any game was
changed for it: the half learned the files, the pretend game answers them. Step F of the January plan.

**What was done, and how much of it was new code:**
- **The sums: none.** `tools/lift_collision.py <the-darkness-vr repo>` reads The Darkness's tested `vr_body_logic.*`, `vr_spheres_logic.*`
  and `fingermath.h` and writes `gamehalf/evp_half_body.h`, `evp_half_spheres.h`, `evp_half_fingermath.h` and the two test files. Every
  change is a replacement that must be found exactly once (the json reader, the namespace), so a port file that moves on stops the lift.
  `--check` says whether `gamehalf/` still is what a lift gives. The port's own tests came along: body 32 of 32, spheres 57 of 57.
- **Left behind in the port, on purpose:** its view buffer's world-to-room sums and its gun's place in the hand (`GunFrame`), and the
  test blocks about them and about its fingers' bending. The half asks the game where the room stands instead.
- **New, about 230 lines: `gamehalf/evp_half_collide.h`.** What every game wrote around the sums: the three files read by the half's file
  rules, seven new answers in `struct Game` (all with a "does nothing" default), the state file's `"body"`, `"handzones"`, `"solids"`.
- **The pretend game** has a flat hand of 17 shapes on each controller, a body under the head, a room that can stand elsewhere in a
  pretend world, and says back what it was told (`"pretend_f"`).

**What a game fills in** (`docs/SHARED-HALF.md` section 6): `Body` (told when body.json changes; an arm's lengths go to the arm solve
BEFORE it, widths and a hand's size AFTER the hand is placed: The Darkness's two steps, `limbs::MovesOf` and `limbs::ScaleChain`),
`ArmShapes` and `HandSpheres` (the hands' added spheres), `BodyJoint`, `RoomInWorld`, `Level` and `PushHand` (the body's and the world's).

**Proven:**
- `gamehalf\run_test.bat`: 168 number checks (the half's own 46, the shot clock's 33, the body's 32, the spheres' 57), and a compile-only
  check that the half builds where Windows' macros `near`, `far` and `small` are there. `[verified-numerically 2027-01-01, 168 of 168]`
- `python tools/half_test.py <work> --app`: 159 of 159, plain and with `PRETEND_FILE_THREAD=1`. New: part E, 33 lines with the files
  written by the test (a body's factors and a half-written file; a ball that rides its finger; a hand pushed 35 mm out of a chest ball and
  not pushed while held on a row; a world sphere that stays on its wall when the player walks a metre and turns a quarter, is not looked at
  30 m away, and is back from `solids_world.txt` after a new start), and 9 lines where the REAL window's Body and Spheres tabs do it.
  `[verified-live 2027-01-01, the pretend game, n=2]`
- **No real game has taken it.** Silent Hill 2's copy of `gamehalf/` is now two steps behind; it takes the folder at its next build.

**Traps:**
- **A hand dead in the middle of a sphere is not pushed** (Village's rule: there is no way out to choose). The app makes a world sphere
  exactly where the right hand is, so "CREATE SPHERE pushes the hand at once" is a wrong test; 3 cm off the middle it is pushed.
- **A name the lifted code uses may already mean something in the half:** The Darkness's spheres have a `Node` of their own (a sphere's
  node), and the half's json is `Node` too. The lift names the json `evph::Node` outright.
- **The words near, far and small are macros in a Windows plugin.** The lifted headers are renamed by the lift (code only, comments kept),
  and `run_test.bat` now compiles the whole half with those macros there. (`in` and `out` are NOT macros: the half has always used `out`.)
- **The half's log missed "the app is there"** when its first look at evp.json caught the file half-written (one run in many; found by
  `half_test.py`'s own line). Said in that branch too now.
- **F-822:** the app-alone sweep pressed its way to the button that starts the REAL robot hands. `EVP_ROBOT_STANDIN` (a file) makes the app
  write a line instead of starting `puppet.py`; `tools/evptest.py` sets it for every test and starts the app in a Windows job, so the app
  and anything it starts end when the test ends, however it ends (a sweep stopped hard after 45 s left nothing running).

**Carries over:** a tested rule set that lives in one game is brought into the half by a SCRIPT, with its tests, never by retyping; what
ties a sum to that game stays there and the half asks the game a question instead.

### 2027-01-01 (step D, mid-afternoon) · Village (our REFramework plugin, b330) · the plugin takes the shape maths WITHOUT taking the half: nodes, the grip animation zone, the picture (RE8-370, RE8-369)

**Why:** Village is the one game that stays on its own game part (`docs/SHARED-HALF.md` section 5), so what the shared half learned on
2027-01-01 (zones shaped with nodes, the grip animation zone) had to reach it another way. Step D of the January plan.

**What was done, and how much of it was new code:**
- **The maths: none.** `gamehalf/evp_half_shapes.h` was copied whole into the plugin (`native/src/evp_half_shapes.h`, one line on top saying
  where from). The plugin's no-game test runs against that copy.
- **A reader in the game's own json** (`zoneshape.h`, 130 lines): `ReadShape`'s rules again, on Village's small reader. The one piece that
  has to be written per game part that is not on the half, because each has its own json reader.
- **The place** (`zonenear.h / .cpp`, 135 lines): a world point into a row's axes and back, and "the shape a hand comes INTO".
- **In the game's own zone code:** one `if` (a row with nodes asks `Shape::Holds`), three lines in the approach (depth in a shape where
  the row has one), five in the app's hand (walk from the shape's edge), and the six state keys per row.
- **The window:** `ZoneShapesTold`: a game on the half, or Village once a row of its state says `at`. The picture and the node row's
  "the game has it" go by it. An older Village build says no `at`: no picture, and "this game's part does not take it yet".

**What the app needed FROM THE GAME:** per row `nodes`, `anim`, `at`, `onpart` (and `spot`, `side`): the same six keys the half says.
**`at` doubles as the version sign**: no new "what can you do" key was needed.

**What carried over unchanged:** the file format (`nodes`, `links`, `anim`, `anim_links` beside x y z r), the node editor, the picture,
HAND APPROACH's files and slider, the window's tests (the pretend game answering as Village is the stand-in for a Village plugin that
takes shapes; `evptest.FakeMod` is the older plugin).

**What did NOT carry over, and why** (all three written down in `docs/SHARED-HALF.md` section 3):
- *Nearest zone.* The half compares the hand's distance to each zone's middle. Village compares to the zone's middle LINE (its stretched
  zones), so for a shape it is the distance to the shape's spine. A game with tuned stretched zones must keep its own number or every
  overlap between zones changes hands.
- *Which point of the hand.* Village measures grip zones from the palm as drawn and the approach's depth from the controller's point,
  7 cm apart. The animation zone had to pick one for both "in it" and "how deep": the controller's, because the approach moves the
  drawn hand.
- *The fingers before the grip zone.* Village took "ready at <spot>" only from the grip zone; a hand in the animation zone needed one
  more line or its fingers stayed "free" while its place already moved.

**The traps (each cost time today):**
- **A test sweep of the window starts real helpers.** `tools/alone_test.py` presses every button, one of which starts the game repo's
  robot hands; stopped early, it left them running, and they fought the robot of the live run (the hand at the hip every second, menu
  presses lost). Before any live run: one `puppet.py run` in the process list. On the fault list (F-822).
- **A key that turns the hand swings its measuring point** (2 cm for 20 degrees about the hand's target): a live test of a PLACE uses a
  key that only shifts.
- **"The game's screen" can be stale**: Village's top screen stays "GUISaveLoad" all through play; a second run of the menu steps walked
  the typewriter's SAVE list. The menu driver now asks the mod's own log first.
- **Line endings:** the game repo's sources are CRLF, the app repo's mixed; a patch script must read, normalise and write back in the
  file's own ending or "expected 1, found 0".

**Proven:** `[verified-numerically]` the plugin's `zoneshapetest`, 34 checks (today's sphere and stretched-zone verdicts against the lifted
maths at about 4,900 points a zone). `[verified-live 2027-01-01, the pretend game, n=2]` `tools/half_test.py --app` 117 of 117, plain and
with `PRETEND_FILE_THREAD=1` (10 new lines: 7 for Village on a plugin that says its shapes, 3 for an older plugin); self-test 173.
`[verified-live 2027-01-01, Village b330 on the pretend headset, n=1 start]` the game repo's `tools/sim/shapeproof.py` 23 of 23 (a hand
7 cm along a two-node slide zone is held and LG takes the slide where a sphere as thick does not reach, off / on / off; depth 0.089 /
0.492 / 0.989 in a 12 cm animation zone with the hand outside the grip zone; a plain sphere's depth is the old sum; the app's HAND
APPROACH stands 119.2 / 60.2 / 0.9 mm from the slide's joint at frames 0 / 30 / 60), and **`tools/live_village_shape.py`** 8 of 8: the
REAL window's ADD NODE and animation zone reach the real plugin and it says so back (the game's zones.json copied away and put back).
`tools/alone_test.py`: its Grip zones and Hand poses tabs only (`--only 0,1`); the whole sweep was stopped for the live run and not run
again to the end. Nobody has worn it.

**Carries over to the next game that is not on the half (The Darkness):** lift the header, write the reader in the port's own json,
say the six keys, and the window needs one more name in `ZoneShapesTold`. About 270 lines and a test.

### 2027-01-01 (later afternoon) · the app, every game on the shared half (no game run) · a PICTURE of a row's shape; the Hand poses tab's spots from the game's own rows (RE8-370, RE8-369, SH2-105)

**Why:** a shape was made by numbers only and checked with the hand, because not every game can draw a shape in its world; and the
Hand poses tab listed spots for Village only, so on Silent Hill 2 there was nothing to click to pose a zone.

**What is new in the window, for a game on the shared half (a game on its own half keeps what it had):**
- **The shape's picture** (`app/ZonePicture.cs`), beside the open row's tuners and as tall as they are. Every node a ball of its
  thickness, every link a tube from one thickness to the other, the PICKED node white with a ring, the nodes numbered as NODE ◀ ▶
  counts them. The row's OTHER shape is see-through in another colour (the animation zone blue behind the grip zone; while the
  animation zone is worked on, the grip zone over it). A cross marks the zone's middle, a diamond the PART's middle where the row
  stands off its part. The gun's lines run from the middle, named RIGHT / UP / FRONT as the sliders count (LEFT at the other end),
  a tick a centimetre (5 cm on a shape bigger than 30 cm), so a slider's number is read off the picture. The words over it say the
  row, the shape, the counts and the picked node's numbers.
- **A still picture:** drawn into a bitmap when something changed (the file, the picked node, the view), copied to the screen after
  that; its tag counts the drawings and the test holds it still for a second and a half.
- **Turning it:** ◀ ▶ ▲ ▼ 15 degrees a press, − + the size, VIEW walks five set views (from behind a little right and above, the
  shooter's eye, the right side, the left side, above). Extras: a left drag turns it, a click on a node picks it.
- **Wider, never taller:** opening a row widens the window by the picture's width (330 px) to the right, or to the left when the
  window stands at the screen's right edge, and closing the row puts the width back if nobody changed it meanwhile. Only a window
  with no room on the screen (or a narrow, wrapped one) has the picture under the tuners. SORT LAYOUT's widest is that much more.
- **The Hand poses tab's spot list** (`SpotList.ForShared`): the left hand has "free", then per row of the gun in hand "ready at
  <spot>" and the spot; the gun hand has the grip, the trigger pulled and the rows that are its own (a bolt the right hand works).
  Two rows on one spot word are one spot. A click SHOWS the spot, GO puts the hand on the row (HAND ON) or walks it in (HAND
  APPROACH), the mark stands on where the hand is.

**What the game half says now (`gamehalf/evp_half.h`, state keys only, nothing a game must write):** per row `at` and `onpart`
(where the row stands in the gun's axes, or on its part: the picture sets the animation zone's middle by it), `spot` and `side`
(the hand's spot word there and whose hand it is); `lspot_at` / `rspot_at` while a spot is shown (where the hand really is).
**Silent Hill 2's copy of the half (`dev-archive/native/src/evphalf/`) is one step behind until its next build takes the new
header.** Until then the window falls back: a row's spot word from `partmoves[]`, else the row's name; every row counts as the left
hand's; the animation zone is drawn on the zone's middle and the picture says so.

**Proven** `[verified-live 2027-01-01, the pretend game, app built from this commit, n=2 passes each]`: `python tools/half_test.py
<work folder> --app`, plain and with `PRETEND_FILE_THREAD=1`: **107 of 107** each (20 new lines: the picture's counts, the lit node,
beside the tuners, the window wider and back, VIEW and a turn, the still picture, both shapes; the spot list's thirteen spots in
order, SHOW, FOLLOW THE HAND, GO on a spot and on a way in, the gun hand's list; a game on its own half keeps its list and has no
picture). The app's own self-test: 173 of 173. The half's own (`gamehalf/run_test.bat`): no fails. **No real game was started for any of it.**
Looked at with `tools/look_window.py --row --shape ...` (it now writes a shape first and saves the picture alone at twice the
size): a two-node stretched zone reads as a capsule, a thick-to-thin one as a cone with round ends, a middle with six tips as a
star, two nodes not linked as two balls, and the picked node is plainly the white one.

**Left open:** a fault found on the way and NOT from this change (F-821): a narrow window (1000 px) with a row open shows a sideways
scrollbar. Village and The Darkness get the picture when their parts take nodes (step D).

### 2027-01-01 (afternoon) · Silent Hill 2 (sh2vr b264) · two more docks, the gun hand on the rifle's bolt, a part's pull on every gun (SH2-105)

**Why:** the rest of the Grip zones and Moves work for that game: two parts the game docks a hand on were not told to the half; the
app could not put the RIGHT hand on the rifle's bolt (the gun hangs on that hand); the Moves slider only showed the pistol's slide.
**What was written, in the game:** (1) `Docked` answers for two more parts, and `Part`'s `pulled` is the real hand's pull wherever the
game's own code has a hand on a part; (2) for the gun hand's row the game first takes the gun OFF that hand (its own "locked in the other
hand" mode, entered by the app's hold instead of a button) and only then places the hand; the gun's place in the hand is read before and
put back after; (3) a table of one line per gun and part saying HOW a pull is shown: the part really moved (slid, turned, dropped, swung),
or drawn in two places only, or not drawn moved at all, in which case the ROW rides the pull so the held hand still travels.
**In this repo:** `tools/live_pull.py <game id>` (every row with a move: the slider at 0, half, the end, 0; the part pulled by the app,
where the row went in the gun's axes, the held hand on its hold all the way); `live_test.py`, `live_pull.py` read the new state key
`held_reach` (a held hand's hold from its shoulder, in arm lengths) and do not judge a hold that is beyond the arm; `live_shot.py` waits
for a look where the hand has moved. Nothing in `gamehalf/` had to change.
**Proven** `[verified-live 2027-01-01, the OpenXR Simulator with VR Bench, six guns]`: `live_pull` every line on all six guns (a slide
12.0 cm, a pump and a bolt 8.0 cm, a knob 4.0 cm and a magazine 12.0 cm read from the parts' own places, a cylinder 3.1 cm out); the
right hand on the bolt 0.0 cm from its hold once the bolt is inside the arm's reach, the rifle following the left controller and back in
the right hand 0.3 cm from where it was; `live_shot` on two more guns (loaded by a test command), 11 of 11 each. Nobody has worn it.
**What carries over:** (1) *the gun hand's own rows need the gun taken off that hand first*; a game with a two-handed or "locked" mode
already has the way, and the app's hold can enter it. Read the gun's place in the hand BEFORE and put it back yourself: whoever normally
does that may never have run. (2) *A hold can be out of the arm's reach and that is not a fault of the hold*: say the reach in the state
(`held_reach`), or a test on a pretend body blames the wrong thing (here: 10.5 cm short at 1.18 arm lengths, 0.0 cm at 0.97).
(3) *A part the game draws in two places moves its own socket when it flips*: ride the row from the socket's HOME place, or the row
over-travels (15.6 cm for a 12 cm pull). (4) *The app changes rows without letting go, and the half says the new part's pull BEFORE the
old part's end*: an end must only end its own part. (5) *A test command handed to another program must carry a path that program can
open* (a Git Bash `/c/...` path inside a quoted command line is not converted: "no shot came" was the trigger script never starting).

### 2027-01-01 (early afternoon) · Silent Hill 2 (sh2vr b263) · the Timings tab: a shot's kick on the gun hand, FIRE held on a frame (SH2-105)

**Why:** the guns had no recoil in VR (the gun hangs on the mod's own arm; the game's firing clip is on a hidden body).
**What was written, in the game:** about twenty lines: a count of real shots (the hook it already had) told to `Half::Shot`;
`UseShotClock(true)`; `KickNow` laid on the gun hand's arm target AFTER the hand's smoothing; `CapTimings`; the state's `rhand_off_cm`.
**In this repo:** `tools/live_shot.py <game id> --shoot "<command that fires one shot>"`. Nothing in `gamehalf/` had to change.
**Proven** `[verified-live 2027-01-01, the OpenXR Simulator with VR Bench, the handgun, n=2]`: 11 of 11: the shot held on frame 2 with the
built-in kick, the drawn hand 2.5 cm back and 0.6 up read from the arm, the gun's forward 7.0 degrees up, the slider, LET GO, an ordinary
shot, PLAY SLOW. Two guns of the mod's own were empty in the test save: not fired. Nobody has felt it.
**What carries over:** (1) a game whose mod draws the gun needs three things for Timings: a shot event, the clock on, the kick laid on
whatever the gun hangs on; (2) the kick goes on AFTER any smoothing of that hand; (3) the game says the gun hand's offset from its
controller, so the kick is proven on the hand and not only in the words.

### 2027-01-01 (midday, later) · Silent Hill 2 (sh2vr b262) · a held hand has a fixed angle per zone; the game says where the hand points (SH2-105)

**Why:** the held hand kept the controller's angle from the moment of the hold: a pose on top of it meant nothing the next time.
**What was written, in the game:** the hold's turn built from the gun (the controller's frame laid on the gun's axes, the row's
built-in turn, then `Hold::turnDeg`); three numbers a row in the game's row table, four first kinds (over the top, under palm up,
under the magazine, a fist from the left); the state's `lhand_fingers` / `lhand_palm` (the drawn hand in the gun's axes, from the bones).
**In this repo:** `tools/live_turn.py <game id> [rows] [--turn tx ty tz]`, and two lines in `tools/live_test.py`.
**Proven** `[verified-live 2027-01-01, the OpenXR Simulator with VR Bench, six guns, n=1 a row]`: every left-hand row's fingers and
palm read back where designed, 0.0 cm from the hold; `live_test.py silent-hill-2 --app` 29 of 29. The look of it: nobody has seen it.
**What went wrong on the way:** the game's first build turned the hand the other way on all three numbers (a left-handed world).
**What carries over:** (1) a held hand's angle comes from the GUN and numbers, never from where the controller happened to be;
(2) the turn's sense is the right-hand rule in the gun's axes, x then y then z, and a game proves its signs by measurement;
(3) a game that says its drawn hand's axes in the state can have every row's hold set and proven by numbers, with no picture.

### 2027-01-01 (midday) · the app, every game on the shared half (no game run) · a row's HAND TURN, three sliders (SH2-105)

**Why:** a hand held on a row kept whatever angle the controller had; Tefa's poses need the hand to sit right on the part first.
**What was written:** the Grip zones tab's open row has three more sliders under the node row: `hand: tip` (back / forward, about the gun's
left-right line, `tx`), `hand: swing` (left / right, about its up, the file's `ty` the other way round, as "right" is -x) and `hand: roll`
(about the barrel, `tz`), degrees, -180 to 180, each with - / +, Q / E, undo, redo and reset as the other rows. Written to `zones.json`
for THIS gun, all three together (as x y z are). Shown only for a game on the shared half (the others do not read the keys; the panel is
that much shorter there). With a node picked the three stay the ROW's. The half says each row's turn in the state (`zones[].turn`), and
the pretend game says the turn a hold came with (`pretend.held_turn`).
**Proven** `[verified-numerically 2027-01-01, the pretend game and the real window through its test hook]`: `gamehalf/run_test.bat` 0 fails;
`tools/half_test.py --app` 87 of 87 plain, and with `PRETEND_FILE_THREAD=1` 87 of 87 six times and 86 of 87 once (the failing line was not
kept; the script now keeps every failing line with its time in `build/half_test_fails.txt`). A picture of the window with the row open
(`tools/look_window.py --row`) looked at: the rows fit, nothing overlaps. No real game has taken it yet; nobody has looked at a turned hand.
**What carries over:** a number a person tunes is shown the way they see it (swing RIGHT is plus), whatever sign the file wants.

### 2027-01-01 (morning) · Silent Hill 2 (our UEVR plugin sh2vr, b254 to b261) · the FIRST REAL GAME on the shared half (SH2-105)

**The game part:** the plugin's own link was taken out and `gamehalf/` copied in unchanged (`src/evphalf/`). The game fills in one class
(`evplink.cpp`) and two small files: the gun (`evpgun.cpp`: number, name, its own axes, rows, parts, the game's own docks) and the hands
(`evphand.cpp`: a hold and a shift handed to the arm solve, the finger joints). About 600 lines for six guns and seventeen rows.
**What it has now:** Grip zones and Hand poses (with the Game, Holsters and Freeze tabs it had): rows per gun riding the gun's own sockets,
HAND ON, LG in a zone holds the hand, a hand coming in by depth, the spot "free", a pose file per gun and spot, the game in the GAME list.
**Proven** `[verified-live 2027-01-01, the OpenXR Simulator with VR Bench's robot hands; nobody wore anything]`: `tools/live_test.py
silent-hill-2` (new: the app's words to a RUNNING game, a pose file per row read back from the bones): six guns, 17 to 21 of 17 to 21 each;
with `--app`, the real window: 27 of 27 (n=2); the game's own robot test of a real grab: 6 of 6 per row.

**What the first real game taught the half (all fixed in `gamehalf/`, every game gets them):**
- *It did not build in a C++20 plugin:* `u8path` / `u8string` (now `PathOf` / `Utf8`), and variables named `far`, `in`, `out`: Windows macros.
- *Reading the app's file inside the game's frame cost up to 1.5 ms* (the app rewrites `evp.json` in place three times a second; the
  half's new meter named it). `Half::UseFileThread(true)`: the half's own threads read every file and write the state; the frame only
  takes what was last seen. Silent Hill 2 with the app open: 0.62 ms a frame before, 0.06 after; 2.8 ms at once before, 0.6 after.
- *The half has its own cost meter* (`CostMax`: the longest each part of a Tick took): the first guess (the state file's write) was wrong.
- *A look at the files once a second while the app is away* (a play session without the app), unless the files are on their own thread.
- *A row has its own hand turn* (`zones.json` `tx` `ty` `tz`, degrees about the gun's x y z): a hold gives a place, and a game with no
  hand-on-gun pose of its own needs a turn as well. No slider in the app yet.
**What the game part itself had to learn:**
- *The gun's axes are read, not assumed:* the handgun's barrel is its mesh's +X, the long guns' +Y; b254 had the pistol turned.
- *A hand cannot be held on the gun it carries:* the gun hangs on that hand, so the hold chases itself (the rifle's bolt, 17 cm off).
- *Finger joints are written only when something changed:* the arm mesh keeps each joint in its parent's frame, so a pose stays on a
  moving hand. Written every frame, two pose files cost 0.35 ms a frame in play; on a change only, 0.05.
- *The room given to the half* is the game's world turned about the up axis and shifted so the two controllers stand where the headset
  runtime has them: one frame for the gun, its rows and both hands, and no controller turn assumed.
**Not done:** how the held hand looks (nobody has seen it in a headset); the app's sliders for a row's hand turn; Timings; the app's pull
of a part beyond the pistol's slide open / shut; the app's hold on the rifle's bolt (the rifle must be locked in the left hand first).

### 2027-01-01 (late night) · the app, every game · nodes in the Grip zones tab, the animation zone, rows from the game (RE8-370, RE8-369)

- **Built (`app/ZoneNodes.cs`, `TabZones.cs`):** under the open row's tuners: SHAPE (grip zone / animation zone), ◀ NODE / NODE ▶, ADD NODE,
  REMOVE NODE, LINK. While a node is picked the four sliders (left / right, down / up, back / front, size) move and size THAT node.
  The first ADD NODE turns the shape as it is into nodes (a ball: one; a stretched zone: two, linked), so nothing jumps. Written as
  `nodes` / `links` and `anim` / `anim_links` beside the row's own numbers in zones.json, for the gun in hand.
- **The rows come from the game** for a game that announced itself: whatever its state file lists (up to 16), each by the game's own word
  (`"label"` per zone). The six rows written into the app stay for the six games written into it.
- **The shared half reads today's stretched zone** (`len`, `axis`: Village RE8-180) as a two-node shape, so a zone stretched in the app
  before nodes existed means the same in every game.
- **Run:** the window's self-test (4 new lines, 171 in all); on the pretend game through the test hook: a row the app never heard of is
  listed; ADD NODE twice, REMOVE NODE, the animation zone made, each read back from zones.json and from the game's state; the window
  says "the game has it" (81 of 81 with the earlier parts). A picture of the row (`tools/look_window.py --row`).
- **Not done:** nobody has SEEN a shape: the app has no picture of the nodes yet (its 3D view is the Spheres tab's), and Village's plugin
  does not take the new keys (it goes on with the ball, and the window says "this game's part does not take it yet"). Undo / redo per
  row do not cover a node's steps. The Hand poses tab's spot list is still the app's own for an announced game (FOLLOW THE HAND works:
  it goes by the state's spot).
- **Traps:** (1) a line that shows what the GAME took must be redrawn when the game's state changes, not only when the file does: the
  first build said "does not take it yet" for ever. (2) The test pressed NODE ▶ after ADD NODE and walked off the new node onto "the
  zone itself": after ADD NODE the new node IS the picked one.

### 2027-01-01 (night) · the app, every game · a game list, games that announce themselves, STAY BEHIND (RE8-371)

- Tefa: *"one ting evp needs is to work on the background, without focus"*; *"so it's possible to choose the game from the list or it
  recognizes the game that is running, and works in the background with using hotkeys if needed"*.
- **Built (`app/Games.cs`, `Half::Announce`):** a game part on the shared half writes one small file when it starts
  (`%LOCALAPPDATA%\EnhancedVRPresence\games\<id>.json`: id, name, program, folder); the window lists such games beside the six written
  in (GAME button: the running ones marked, "Follow the running game"), and uses one as `GameKind.Shared` with nothing written into the
  app for it: its folder is the data folder, its tabs and gun names come from its state file, its rows keep their own names in
  zones.json. STAY BEHIND (top row, kept in `behind.txt`): the window never takes the front; with the game in front the camera's keys
  (W A S D Z X) are read by the key watch and kept from the game, beside F, 1..0, Q / E and F1..F5, which already worked that way.
- **Run:** the window's self-test (3 new lines); the real window on the pretend game announced as a game of its own: named, rows
  opened, HAND ON held, STAY BEHIND kept and said (`tools/half_test.py --app` part C; 76 of 76 in all); a picture of the window taken
  without bringing it forward (`tools/look_window.py`).
- **NOT run:** STAY BEHIND's keys with a real game in front (no game may be started in this lane, and the keys are a person's).
- **Needed from a game:** one call, `Announce(name, program, pid)`.
- **Traps:** (1) the window follows whichever known game RUNS: a test that starts it without `--game` on a PC where a real game is up
  would write into that game's folder. Every test names its folder. (2) Why the window took the front at all: a flat game in front
  reads the mouse itself while the camera flies (Village, 2026-12-06). STAY BEHIND gives that up on purpose; it is said in its help.

### 2027-01-01 (later) · every game (no game run) · the shared half's own dock, a hand coming in by depth, the shot clock, the aim

- **Built and run on the pretend game (68 of 68, the real window included):** `Half::UseDock` (a game with no hand-on-gun code gets grip
  zones that hold: inside the zone + the grip button = on the row, sticky until let go; a real pull of the part reads the move's keys);
  a hand coming onto a row played by how far in it is, every frame; HAND APPROACH from the app; the Weapon tab's aim; the Timings tab
  for a game without a firing clip (`evp_half_shot.h`).
- **Needed from a game, new:** `GripHeld`, `NudgeHand`, `Aim`, `KickNow` and a call to `Half::Shot` when a shot leaves. `Hand` now means
  the CONTROLLER's place; the half works out where the hand is drawn.
- **Carried over unchanged:** The Darkness's shot clock, lifted whole with its 33 tests (only names and the json reader changed); Village's
  approach files (`near-<row>`, `<gun> @ ready at <spot> @ <frame>`), so the app needs nothing new for a hand coming in.
- **Did not carry over:** The Darkness's "kick laid on the gun" maths (its own gun rows): each game lays back / up / muzzle-up itself.
- **Traps:** (1) the hands were worked out only when the files were looked at (20 times a second): a hand coming in by depth would have
  moved in steps. Files at 20 a second, hands every frame. (2) A game that answers `Hand` with the DRAWN hand feeds the half its own
  nudge back: the controller's place is what is asked. (3) "the grip animation zone" is not a new mechanism: Village's HAND APPROACH
  (RE8-153) already plays a move by depth; the new zone only moves the edge. Look for the existing thing before designing a second one.

### 2027-01-01 · every game (no game run) · the shared game half, zones shaped with nodes, the grip animation zone (HR-055, RE8-368 to 370)

- **Built:** `gamehalf/evp_half.h` and `evp_half_shapes.h`: the game's side of the app once, for every game; a game fills in one class.
  `docs/SHARED-HALF.md` is the design, the side-by-side of the six game halves, and Hard Reset Redux's list.
- **Run:** 40 number checks; the app's words spoken to a pretend game (42 lines); the real window on the pretend game through its test
  hook (7 lines): it names the gun, lists the rows, HAND ON puts the pretend hand in the row's middle. 49 of 49.
- **Needed from a game:** only the class. Nothing about files, names or freshness any more.
- **Carried over into it:** Village's rules as The Darkness and Ashes had copied them (stale = gone, half-written = not yet, rows change
  without a let-go, only the end of an ease moves inside one move, the spot word per row).
- **New for every game at once:** a hand in no zone is the spot "free" with its own pose file; a row's zone rides its part by itself;
  a zone's shape is nodes and links (sphere, stretched, star); a second shape per row says how far in the hand is (the grip animation zone).
- **Traps:** (1) "fitted" in the state file means "this row can be used on this gun": the app greys a row without it. The first build
  used the word for "zones.json had a say" and the real window showed every row grey; the spoken-words test could not see that. Run a new
  game part against the real window, not only against a script. (2) The state was written with the hand's place from BEFORE the app's
  hold was applied in the same look: ask the game for the hands again after placing one. (3) A test's hand placed "beside the slide" was
  inside the second slide row: two rows may share a spot word.
- **Not done:** no game's own half was swapped; kick, body, spheres, the Weapon tab's aim and HAND APPROACH are not in the half yet;
  the app cannot show or edit nodes yet. Hard Reset Redux is not in the headset, so it cannot use any of this before its port's own steps.

### 2026-12-28 (evening) · The Darkness (b121 to b126) · the gun's shapes, lengths, solids and the held shot, built and run

- **Built and run on the pretend headset, not worn:** the gun's shapes, the body's lengths and shoulder, spheres on the body and in the world, a
  shot held on a frame with its slide, the whole game slowed. `PORTING.md` step 17.
- **Needed from the game:** the level's name (to keep a world sphere with its level); where the arm solve measures the arm; the gun's fire
  animation as a curve of its slide; the game's own time scale.
- **Carried over unchanged:** the files' formats and limits, the finger sums, the app (one info line changed).
- **Did not carry over:** Village holds the gun's firing clip and everything on it stands still, flash included. Here slide, wisps and bright
  burst are three things on three clocks; the burst is not held yet.
- **Traps:** the gun ran dry during the checks and every number after it was wrong (a check looks at the rounds first). The game's own fire animation
  was there all along: the port's stroke came on top. A counter said the flash was drawn on the held frame; the picture showed only its wisps.

### 2026-12-28 (later) · The Darkness (b118 run, b119, b120) · spheres and body run; the Timings tab built and run

- **Run:** hand spheres and body widths pass on the simulator. **Built and run:** Timings (`PORTING.md` step 16). All ten tabs answer now.
- **Needed from the game:** the moment a shot leaves, and the muzzle's matrix at that moment. Nothing about its animations.
- **Carried over from Village unchanged:** `kick.json`, its built-in kick, the straight lines between keys, the app's panel.
- **Did not carry over:** holding the gun's firing clip (Village), because the port's own clock does it; slowing the whole game.
- **Traps:** the in-game bridge's table of values was full and silent: 96 values did not exist and the tabs that need them looked broken. The game's
  own fire animation already moves most guns' slides: fill in, never add. Compare hands against the camera, not in the world.

### 2026-12-28 · The Darkness (our own port, b117 and b118) · the Spheres tab's hand spheres and the Body tab's widths, built, not run

- **Built:** the port reads `handzones.json` (hand spheres the other hand's fingers bend out of) and `body.json` (a limb's
  width, a hand's size). The port answered 7 of the app's 10 tabs before; now it lists `spheres` and `body` too. Left:
  Timings, the body's lengths, the gun's and the body's spheres, the spheres in the picture. `PORTING.md` steps 14, 15.
- **Needed from the game:** for spheres, each finger bone's two joints and the finger's bending line in the world (the
  finger collision already had both). For widths and a hand's size, the bones' local matrices writable after the hand is
  placed, their bind pivots, and a call that composes a limb again from one bone.
- **Carried over unchanged:** the two files' formats and limits; Village's finger sums (`fingermath.h`, copied whole
  again: it had grown `Arm::extra`); the rule "a file caught half-written keeps what was read"; the app, for spheres.
- **Did NOT carry over:** Village places a sphere in the joint's own axes; another engine's bone axes mean something
  else, so the port builds the frame from the hand's shape (along the bone, the bending line). Village lengthens a bone
  and lets the game's arm solve work with it; here the solve is the game's own and unread, so lengths wait.
  The Body tab's file was Village's by name in the app (`TabBody.cs`): now any game that lists the tab gets it.
- **Traps:** (1) a name taken twice: the port already had a `dkbody` namespace and `body.*` bridge values (the body's
  turn), the linker found it; the new piece is `dklimbs` / `limbs.*`. Look before naming. (2) A blanket rename of
  `body.` also renamed the FILE's name in the code: caught by reading the result, would have been a silent "no file".
  (3) Village's TILT turns a sphere's line about the joint's x, which IS the bone's line on a finger: likely no effect
  there until TURN is not 0 (filed for Village, not checked live).

### 2026-12-26 · Resident Evil Village (Visceral RE8 b317) · every control tested one by one, 17 faults found, 14 fixed

- **What was done:** an inventory of every control with an ID (`docs/TEST-LIST.md`, EVP-T-001 ...), the app alone on a stand-in
  folder, then every control against the running game (pretend headset, robot hands, three game starts): the number before,
  the change, the number after, judged in the player's own right / up / ahead. 276 lines pass, 3 fail (one fault), 25 cannot
  be done by a script. Every gun's zones (`GUN-ZONE-TABLE.md`) and what stops the hands (`COLLISION-MEASURED.md`).
- **What the app needed from the game for it:** nothing new. The proof came from what the game part already writes: its
  state file (the gun's, hands', magazine's, camera's and each zone's place; the docked spot; the fire and rack states), its
  own text files, and its log. **A game part that writes its places into the state file makes every slider checkable.**
- **New in the app, and it carries to every game:** the test hook (`--testhook <folder>`: a script reads every control and
  presses or sets one exactly), `PUPPET_CMD` and `EVP_SIM_DIR` to point the robot's and the simulator's files elsewhere,
  and the test scripts in `tools/`. A new game's port can be swept the same day.
- **Faults of the kind a new game will meet again:**
  1. **A press that is "a quarter second" for the app can be a HOLD for the game.** B PRESS opened the weapon cards (the
     mod reads B under 0.25 s as a tap). A press button needs the game's own tap time.
  2. **The app's numbers must be looked up the way the game looks them up.** The zone tuners showed the all-guns numbers
     on guns the game gives none to, and zeros where the game starts from another row; the first touch made the zone jump.
  3. **A fast file beats a slow one.** The weapon's numbers live in two files; a load wrote only the slow one and the game
     never saw it. Whatever writes one must write both.
  4. **A slider's last frame can end what it holds.** The held shot let go two frames before the clip's end.
  5. **What the app said last still stands when the game comes back.** FLY left on across a game restart made the game hang
     its holster spots from the head it had while loading. The app now lets go of everything when the game goes away.
  6. **A slider must be able to show the game's own number.** A whole-millimetre slider could not show 0.5 mm, so one
     touch changed it.
  7. **A lit button must follow the thing, not the last click.** HANDS UP let the robot's buttons go and left them lit.
  8. **Row names are per gun.** "Slide, right" on a bolt, a barrel and a drum.
- **What did NOT pass and waits:** the Spheres tab's place sliders move a sphere along its bone's or the map's own lines,
  not as the player sees it (F-685: Tefa's choice); the hand wall pushes the palm off three grip zones near the right hand
  (F-691, the mod); nothing of the game's own world stops a hand or a gun yet (RE8-229).
- **Traps for the next test run:** the scripts need the app CLOSED (both write `evp.json`); SAVE MILESTONE and SAVE COMPLETE
  pressed by a test leave pose files that would teach wrongly: take them out again; a test shot empties the gun (the test
  command `rounds:<n>` only fills what is carried: reload and rack); after a quick close-and-start the BeG0nE rider can stall.

### 2026-12-24 · Ashes 2063 (our GZDoom VR engine) · the Hand poses tab, and a reload under the slider (ASH-069), run on the pretend headset

**What was built:** the engine's half of the Hand poses tab (`evp_poses.h` in the Ashes repo, 28 checks) and the weapon's whole
reload as one move for the slider. **The app was not changed.**
**What the app needed from the game:** which spot each hand is on, its pose file's name and its 45 joint numbers; a hand it
may hold; a row with a move (`"partmoves"`).
**What carried over unchanged:** the file names and format, the keys, `"spot"` (The Darkness's word, 2026-12-22), `show_spot`.
**What did NOT:** there are no magazine or slide spots of their own here: in Ashes the player only presses B and the hands play the
reload, so it is one move from start to end instead of one per part.
**Carries over to the next game:** `PORTING.md`, Ashes step 5, items 36 and 37.
**Run the same evening with the real window** (pretend headset, n=1 each): the tab names each hand's spot and shows the game's own finger numbers;
RELOAD appears by itself on the Front Grip row; the slider holds the reload at a step with the hand on the magazine; a key made at step 15, four
fingers moved there, SAVE MILESTONE, REMOVE KEY; a pose at the front grip; GO flies to the gun. The game showed each of them at once.
**What it needed beside the app:** one icon that starts everything ("Ashes EVP test", `body/pose_session.py` in the Ashes repo), a gun list to type a
number in (the app has no gun picker for Ashes), and the poses copied to the headset launcher at the end, since the two run from different folders.
**Small things seen:** "SPOTS: in play, Village" stands on the tab in every game that sends no spot list; the slider's ends say FULLY PULLED for a reload.

### 2026-12-22 (noon) · Silent Hill 2 (our UEVR plugin sh2vr beside a Lua pack) · the link, the Game tab, the Holsters tab, the fly camera

- **What the game needed:** four small new parts in the plugin (silent-hill-2-remake-vr `dev-archive/native/src`):
  `evplink.cpp` (the two files, in `evp` beside the game's program), `gamevalues.cpp` (the MCP Game Bridge, core/bridge.c
  unchanged), `holsterfile.cpp` (the body spots were a fixed table: they got a file of their own first), `flyhold.cpp`
  (the head kept while the camera flies), and three lines in the Lua pack (the pack owns James's turn).
- **What it has now** `[verified-live 2026-12-22, OpenXR Simulator + VR Bench, n=1 each, builds 163-166]`: the status line
  reads "Silent Hill 2, in play, the shotgun / the pistol"; the Game tab lists the arms file's ten values and a step on
  the shoulders' height rewrote `sh2vr_arms.txt` and showed in the mod's log; the Holsters tab shows 5 body spots and a
  step moved the right hip spot (the right hand's distance to it 30.4 -> 30.0 cm); FLY with the camera 78 cm aside and
  turned 90 degrees: James moved 0.0 cm and turned 0.0 degrees (90 without the hold), and the robot drew the pistol
  from the held hip spot while flying.
- **Carried over unchanged:** the file names and shapes, the 2 s staleness rule, `cam_w` = `hmd_room` = the head in the
  room, gun numbers the game part chooses (1 pistol, 2 shotgun, 3 rifle), the bridge's tags (`[m lo..hi]`, `[switch]`,
  `[kept]`), the Holsters tab's naming (`holster.<spot>_right / _up / _fwd`, `holster.enter`), "a value's truth stays in
  the mod's own file", metres on the bridge.
- **New, and worth carrying to the next game:**
  1. **The state file is written only while the app is there** (its `evp.json` is fresh). A player with the app closed
     gets no file written at all; the app sees the game half a second after it opens (it writes first, into the folder
     the game part made).
  2. **A switch file made of `key numbers` lines needs an OFF that keeps its numbers**: `#key numbers`. The mod's own
     reader skips the line (an unknown first word), the bridge reads the numbers back, so a tick box can switch a key
     off and on without losing the tuning. A slider moved while the key is off must not switch it on.
  3. **A distance the game already measures is the cheapest proof of a place slider**: each spot also has a read-only
     `holster.<spot>_dist` (the right hand to that spot). No picture needed.
  4. **Where a script pack owns the body's turn, the fly hold is in three places**: the head handed out by the
     plugin (spots, shoulders), the pack's view code (no re-centre, the control rotation from the kept turn) and the
     pack's body-turn code (the head's turn it follows is not refreshed). Holding only the first two left James
     turning 90 degrees with the camera.
  5. **Build the measuring into the hold**: `fly.hold 0` flies without holding, `fly.drift` / `fly.turn` say what James
     did. The first run showed in one minute which piece was missing.
  6. **Have the new code read cold before the second build.** A second reader found five edge faults (a 50 ms "fly
     off" when the app's file is caught empty mid-rewrite; a switch file that could not be opened being replaced by one
     line; a not-a-number pose making the state file unreadable; a half-written key reading as on; two values that must
     stay in order).
- **Did not carry over:** Condemned 2's "move the picture by the real head minus the kept one" (UEVR already puts the
  real head in the picture); a thread that asks the game (here the game thread copies the poses into a locked
  snapshot and the file thread only does files).
- **Traps:** on the simulator the hands ride with the flown head unless the robot (VR Bench) pins them, so "the hand's
  distance to a spot" changes when the head flies even though the spot is held: pin the hands before reading it.
  UEVR's walk-after-the-head (roomscale) was not on in the pretend-headset start, so its switch-off while flying is
  built but unproven. The app's Hand band title reads "THE THE PISTOL" (the app adds "the" to a name that has one).
- **Not done:** grip zones, hand poses, weapon, timings, body, collision. The plan for the zones is read and written
  (silent-hill-2-remake-vr `engine-research/readers/2026-12-22-reader-evp-grip-zones.md`): the app shows rows only for
  its six fixed zone ids, and a zone's place must be in the room like `cam_w`.
- **Step by step:** `docs/PORTING.md`, "Silent Hill 2: steps 1-4".

### 2026-12-22 · Fallout (TTW VR, KUPOkinz's TTWVR; our own modlist) · the link and the fly camera, built, not run

- **What the game needed:** a game part of our own beside a VR mod that is not ours (an xNVSE add-on,
  `it-never-gets-old-vr` `evp/ngo_evp.cpp`); a shared folder OUTSIDE the game folder, because Mod Organizer's pretend
  Data folder is invisible to the app (Documents / My Games / FalloutNV / EVP); a body that stays put while the camera
  flies, because TTWVR walks the body with the head and the game's own free camera freezes the headset picture.
- **What it has now (built, not run):** the app knows the game by `FalloutNV.exe` (`GameKind.Fallout`), reads the state
  file from that folder, names the weapon by the state's own `gunname`; the add-on writes the heartbeat with
  `"tabs": ["freeze"]` and, while `fly` is on, puts a drifted player back where it stood (the game's own SetPos), with
  the drift and the number of put-backs in the state file. 162 self-checks pass.
- **Carried over unchanged:** the two file names and shapes, the 2 s "the app is gone" rule, the tabs list, Freeze as
  an OpenXR layer (to be seen loading into a 32-bit game: Hand Freeze's layer needs its 32-bit build registered).
- **Did not carry over:** "the data folder is beside the program" (four games so far): a mod manager breaks it.
  Stopping the body at its source: on our own ports the head is ours to split; here the mover is someone else's code,
  so the first version corrects after it.
- **Traps:** the status line and the "no game found" words list the games by name: a new game needs its own branch
  there, again (the same trap as Condemned 2). A weapon's number here is a form id (eight hex digits), far bigger than
  the other games' small numbers.
- **Step by step:** `docs/PORTING.md`, "Fallout (TTW VR): step 1".
- **First run (2026-12-22 afternoon, pretend headset):** the link works both ways and the body stays put while the
  app flies (12 put-backs for a 1 m head move, the player's place unchanged). **What Fallout needed that no game
  before did:** holding the body against someone else's VR mod, as a put-back after his move. **Carries over:** any
  game whose VR is not ours. Still to see: a wobble in the picture, and Hand Freeze's layer in a 32-bit game.

### 2026-12-20 (evening) · Resident Evil Village (Visceral RE8) · the pose recorder, SAVE MILESTONE and SAVE COMPLETE (RE8-213)

- Tefa: Claude only puts the hand in each zone and makes each zone's job work; **Tefa makes the poses**, and Claude learns
  from them ("ride along and see what i'm doing ... i'll always save the milestone ones by hand ... and i'll save a complete
  one separately").
- Built: `app/PoseDiary.cs`. Twice a second it looks at the pose files, tracks.json, zones.json, gunshapes.json,
  handzones.json and gripdata.txt and writes one line per change (file, gun, where each hand is, each number from -> to)
  to `hand_poser/pose_diary.jsonl`; the first look only remembers; a diary over 5 MB is put aside. Hand poses tab:
  **SAVE MILESTONE** (the pose now + the gun's moves, zones, holds) and **SAVE COMPLETE** (every pose file of the gun in hand
  + its moves, zones, shapes, holds). 9 new self-checks; 160 pass. Not tried by Tefa yet; the game was not run (Tefa had
  SH2 running in another window).
- Carries over: any game whose tuning lives in files can use the same recorder: point it at that game's files.
- Reader for Claude: visceral-re8-vr `tools/sim/posediary.py summary | keep`.

### 2026-12-17 (evening) · Resident Evil Village (Visceral RE8) · the check-up of every tab, and a gun picker

- **What was done:** every tab driven on the simulator with the robot's hands, each against a stated prediction read
  from the mod's own files (`evp_state.json`, `wall.txt`, `reload.txt`, `body.json`, `aim_live.json`, `tracks.json`) and
  its log; four faults found and fixed on the way (Game tab switches, the pose undo leftover, PLAY SLOW's frame, the
  bridge's number form), plus F-440 and the well row. Village notes: `2026-12-17-evp-check-up-every-tab.md`.
- **Carries over: a tab test that changes the person's saved tuning must put it back.** Moving a slider on a key frame
  rewrote a key the person had tuned; UNDO put it back, but HAND ON alone also added an empty track. Back up every data
  file before a check-up and compare after; restore from the saved build when the app has already written.
- **Carries over: a value the mod both writes from the app AND overwrites itself every tick is a flicker waiting to
  happen.** PLAY SLOW's frame was set from the app's slider at the top of each tick and from the clip lower down; the
  kick, reading in between, jumped to its peak. One writer per value per state.
- **Carries over: a "switch" must be 0 / 1 whatever its stored type.** The Game tab built from the game's own value list
  stepped a float switch by 0.1. Tag-driven controls need the tag to decide the step, not the type.
- **Carries over: posting clicks into wordless sliders works,** but their ends are padded: map a wanted value to a
  click position by two or three trial clicks and the slider's own label, not by the plain share of its width.
- **New for Village: a gun picker on the Weapon tab (RE8-174)**, the game's own inventory and weapon change asked by
  item number. **For another game:** find the game's "give item" and "equip" calls once (a connector or a debugger), then
  the tab's row of buttons is the same.

### 2026-12-17 · Condemned 2 (our own port, same SDK as The Darkness) · the link and the fly camera

- **What the game needed:** the same two files as The Darkness, in a folder of its own (`evp` beside
  `condemned2recomp.exe`); a head that can be split in two (the kept head for the hand IK, the real one for the
  picture). Condemned 2's hand IK lays each controller against the head along the GAME camera's turn (before the head
  turn), so freezing only the head's place for the hands was enough: the picture moves by the real head minus the kept
  one, laid along the game camera's rows, AFTER the hands took their camera.
- **What it has now:** the app finds the game by its program (`GameKind.Condemned2`), the state file names the tabs
  it answers (`freeze`, `game`), FLY works (pretend head 0.5 m aside and 40 degrees turned: the hand targets unchanged
  to 0.1 unit). The Game tab needs nothing new: the MCP Game Bridge is in the game.
- **Carried over unchanged:** the file names and shapes, the 2 s staleness rule, the room places (cam_w = hmd_room =
  the kept head, the controllers as the hands), the robot-free test (VR Bench pins the controllers in the room so they
  do not ride along with the flown head).
- **Did not carry over:** The Darkness's zones, poses, holsters (Condemned 2 has no gun model of ours yet); its
  `reframework\data\grip_zones` folder name (meaningless here).
- **Traps:** the app's status line and helpers asked "Village or The Darkness?" in a few places: a third game needs its
  own branch there (gun naming, the status line). A game whose two-handed guns have their own off-hand IK key
  (`IK ON LeftArm Weapon IK_Attach`) wants that arm back from the mod while the gun is out: the Grip zones work for
  such a game should start from the game's own socket, not a zone of ours.

### 2026-12-17 · Ashes 2063 (GZDoomVR) · a whole body on bones, driven every drawn frame

- **What the game needed:** the bone table had to carry a PLACE and a SIZE as well as a turn (a small engine
  addition, proven on test fingers: a segment sliding, a finger growing, one segment stretching); a body rig in the
  engine (head + two controllers in, joints out) and a pure header that turns the joints into a place and a turn per
  bone, relative to its parent; a stand-in body (a box figure, 53 bones) built by script through our own IQM writer.
- **What it has now:** the finger joints carry this app's names (`L_IndexF1` ... `R_Thumb3`), each curling about its
  own X with positive = closing, and the engine can write any of them each drawn frame. For now the fingers follow
  grip and trigger; pose files from the Hand poses tab are the next step.
- **Carries over:** (1) take each bone's turn as "the rig's frame now against the rig's frame of the model's rest
  pose, laid over the bone's rest turn": then no model has to follow an axis convention, only names and a rest pose.
  (2) Put every driven bone ON the rig's joint (a place, not a size): arm length per player comes free, and sizing a
  bone shears whatever hangs below a bent joint. (3) Prove the maths outside the game first: 17 numeric checks over
  2,000 random poses caught nothing in the game afterwards. (4) A test that brings the game to the front takes the
  person's keyboard; take pictures without activating the window.
- **Not established:** nothing worn; how the hand sits on a real controller is one guessed angle.

### 2026-12-16 · Ashes 2063 (GZDoomVR) · before any tab: can the engine move a bone at all?

- **Built (the game's side only, nothing in the app):** the engine could load models with bones (IQM) and play stored
  animations, but nothing could move ONE bone while playing. A small engine addition now lets script and C++ turn any
  bone by name, on top of an animation or instead of it (`ashes-2063-weapons` `engine/BONES.md`,
  `engine/gzdoomvr-bones.patch`). Proven flat on a three-joint test finger.
- **What the app will need from this game, and where it stands:** finger joints by name: yes, and the proposed
  skeleton uses the app's own names (`L_IndexF1` ... `R_Thumb3`), so pose files need no translation table
  (`body/STANDARDS.md`, proposed). A part's joint writable each frame: turning yes; MOVING a bone (a slide's travel) and
  SIZING one (arm length) not yet, same spot in the engine, next step. The link folder, the fly camera, the state file:
  nothing yet.
- **Carried over:** the joint names and their order; the idea of a local turn per bone after the arm solve (The
  Darkness's writer). **Did not carry over:** everything about how the game is reached: this engine has no
  REFramework, so the link will be the engine's own code reading the small files.
- **Traps:** a script here runs 35 times a second, the headset draws 72 to 90: hands and arms must be written from
  C++ once per drawn frame, scripts only for slow things. A game with NO skeleton of its own (the player is a camera)
  needs its body built first; the app's Body tab should be able to list bones the mod made, not only the game's.

### 2026-12-16 (late) · Resident Evil Village (Visceral RE8) · finger collision: the design and stage 1 (the Collision tab's future)

- **Built (game side only, mod b242):** every finger bone, the palm and the forearm as a tube with round ends (17 an
  arm); each finger's gap to the other arm in the state file (`fingers`). Measures only. Design and measurements:
  Village's modding-notes `2026-12-16d-finger-collision-design.md`.
- **Stage 3 the same evening (mod b243):** a finger inside the other arm bends out of the way, one frame late, as an
  extra turn multiplied into the single write each finger joint gets. Proven by numbers on the simulator, not by eye.
  Carries over: the direction rule (the joint's bending line crossed with the arm to the touched point, against the
  way out) needs only the joint's world turn and which local axis bends (Village: z).
- **Needed from the game:** finger, wrist and elbow joints by name, readable after the game's last hand solve. For
  the world later: a "nearest surface to a ball" test and a way to ask only for solid world shapes.
- **Carries over to any game:** `fingermath.h` whole (plain sums, no engine call, its own test); the rule "bend a
  finger first, push the hand second"; the rule "a finger's bend is worked out after the frame's last hand move and
  drawn one frame late, by the one part that already owns the finger joints".
- **Does not carry over:** how the world is asked. RE Engine: `via.physics.System.closestSphere` on the Character layer
  with the mask's first bit off sees only solid world shapes (measured in Village); another engine needs its own
  recipe (Unreal: a sphere overlap or sweep on the world channel).
- **Traps met:** the Default layer sees every trigger zone (sound, loading, sensors): never test on it. A mask with
  all bits set found nothing where "all but the first bit" found the wall: keep the proven recipe, do not tidy it.

### 2026-12-16 · Resident Evil Village (Visceral RE8) · the hand tuning grown: the design, and the hand band (step A)

- **Built (app only, no change on the game's side):** the HAND BAND: six sliders (left / right, down / up, back /
  front, tilt, turn, roll) under the big slider, on every tab, each with a tick box for Q / E and its own undo, redo
  and reset. They move one named thing; a line above them says which and shows its numbers read back from the file.
  The twelve small buttons that moved a key (grey off a key) are gone. `app/HandBand.cs`, `Link.SetKeyValue`.
- **Proven with no game running:** `tools/look_handband.py` starts the app against a stand-in game folder with a
  stand-in state file, presses its buttons and sliders by messages and prints what the key file holds. New switch
  `--setups <folder>` sends the app's own saves there, so a test never writes a real gun's automatic save. This
  works for ANY game's side: a tab can be built and looked at before the game can answer it.
- **Designed, not built** (Village's modding-notes, 2026-12-16b): a hold key for parts that do not move; the magazine
  in the hand and the spare from one file in the magazine's own axes; a pose for every hand spot through a list and
  SHOW; the hand across a zone as a move on how deep the hand is in the zone.
- **Later the same day (Village, mod b240, proven on the simulator with the robot's hand):** the game's side of the
  design's steps B to E. What a game must offer for each, in general words:
  - *a hold key for a part that does not move*: wherever the docked hand's target is worked out, add the key of
    `hold-<row>` (frame 0) in the gun's axes. The app's band has this case already (HAND ON on such a row).
  - *the magazine in the hand, the spare*: the game reads `magtune.json` and multiplies its own hold by the shift, in
    the MAGAZINE's axes; the shift fades to nothing at the seat. It reports `magtune` in its state file.
  - *show a spot*: the game honours `show_spot` {hand, spot} in evp.json for the fingers.
  - *the hand across a zone*: the game works out depth = 1 - distance / zone size, reads `near-<row>` at depth x steps
    and shifts a free hand; it reports `near` in its state file.
- **Needed from the game:** nothing new for the band. The later steps need: the hand's distance into a zone (every
  game that has zones already has it), a way to shift a FREE hand's target before the game's own hand collision reads
  it, the magazine's place in the hand as "a measured hold times a tunable shift".
- **Carries over to any game:** the band whole (it only writes tracks.json keys); the rule "a slider moved on a frame
  that is no key makes it a key at what is drawn there"; the rule "one place in the code decides what the sliders
  move, in a fixed order, and the window says it".
- **Does not carry over by itself:** which things a game can offer the band beyond move keys (each is one case in
  `HandTargetNow` plus a file the game reads).
- **Traps met:**
  - RE Engine's swept-ball test (`castSphere`) takes the ball's middle as an OFFSET from the path, not a place; the
    nearest-surface test (`closestSphere`) takes it as the place. Measured in Village; expect it in every RE Engine game.
  - Two parts that both place the same hand in one frame: only the first is drawn. A part that shifts a hand and must
    still let another part push it has to MOVE the target early, not ask for it late (Village: the hand wall).
  - A tuned hold of a thing that also has a fixed seat (a magazine) must fade to nothing at the seat, or it jumps
    when it is released.
  - Sliders in the gun's own axes read naturally; the controller's axes do not (the Weapon tab, 2026-12-14).
  - The app's "right" and the gun's own x run opposite ways in Village (`RIGHT_IS`): check the sign per game.

### Before this log (see the notes named)

- 2026-12-05 to 2026-12-16, Village: every tab's first build and Tefa's test rounds: Village's modding-notes from
  `2026-12-05-enhanced-vr-presence-design.md` on.
- 2026-12-06 and 2026-12-11, The Darkness (our own port): the fly camera, the zones, the Game tab: `PORTING.md`.

### 2026-12-16 (night) · Resident Evil Village · the finger bend after the first worn look

- **What the person saw that the robot could not:** a slow swing of fingers resting on the other hand. The robot's
  hands are perfectly still and only one finger of a pair could bend at the places tried, so the run read "steady".
  **Carries over:** when two things both answer the same overlap, each must take a SHARE of the correction (here 0.35
  each), worked out from its own lever, never a fixed "degrees per millimetre". Test it as a closed loop in plain
  numbers (two fingers, one overlap, the lever wrong by half and double) before any game run.
- **A body part the game hides without touching the bones:** Ethan's two lost fingers keep full-size joints; the hand
  is hidden by mesh PARTS on its own object. **Carries over:** for "is this limb really there" ask, in order: joint
  scale, bone lengths, materials on/off, mesh parts on/off, a different mesh. Each game will have its own answer; the
  shapes code takes a plain "gone" flag per finger so the game-specific check stays small.
- **Limits per finger, not one for the hand:** the thumb needed a quarter of the other fingers' limit.
- **Trap:** a state file read 4 times a second cannot show a swing of a third of a second. A proof of "no flicker"
  needs the sum or a per-frame trace, not a few readings.
- **Later the same night: the sum was right and still not the cure.** The person still saw the twitch. A per-frame
  recorder (one CSV line a frame while anything is near) found a second fault on the robot within one run: asking only
  the NEAREST shape makes a finger between two shapes step back and forth. **Carries over:** build the per-frame
  recorder WITH the first version of any reacting part, not after two failed guesses; and let every overlapping shape
  vote, weighed by depth, so opposite ones cancel.
- **What the person wants from the app:** every size, limit and distance as a slider to dial at the monitor. Ship
  first guesses as guesses; do not spend rounds polishing numbers the person will tune.

### Village, 2026-12-17 (late): finger shapes on sliders, the holster draw, the hand-tuning band's last cases

- **Collision shapes thinner than the skin cannot be seen as solid balls.** Village's balls have no see-through (measured
  2026-12-14), so the finger shapes are drawn over everything (`set_IgnoreDepth`). **Carries over:** any game whose
  marker balls are solid needs the "over everything" switch for shapes that sit inside the body.
- **A part that asks for its markers after the frame's flush** (it measures the joints as drawn) gets them shown but
  never placed unless the pool accepts last frame's asks. **Carries over:** the pool's place step takes "this frame or
  the one before".
- **A game's quick slot is a small object, not a number** (Village: `app.QuickSlotName.Value` in a static field).
  Reading the type list off the exe (tdb-read.py) settled it in minutes after four builds of guessing numbers.
  **Carries over:** read the method's real signature before passing it anything.
- **The app grew by patches drafted beside the live session** (magazine in hand / spare, the spot list with SHOW,
  HAND APPROACH, the camera row), each built and self-tested in scratch, then applied and proven against the game:
  128 self-checks, then n=1 proofs on the simulator (SHOW took "LEMI @ magazine"; a key at frame 30 moved the hand
  34 mm; the magazine moved 34 mm along itself). **Carries over:** every case in the band proves itself by reading the
  game's own state file back, not by echoing what was sent.
- **Two overlapping grip zones** switch the fingers half way into one of them (the nearest zone wins). A rule for
  which zone owns the hand during HAND APPROACH is still to be decided with the person.

### Village, 2026-12-18 (past 02:00): zone spheres as many as needed, stretched zones, colours, one mouse layout

- **The person named them**: "zone spheres", "zones" for short (never "balls"). **Carries over:** every game's tabs use
  that word.
- **Added shapes are shapes of the ARM** (a list after the built-in 17): the other hand's fingers measure them, the own
  hand's never do, so they may overlap inside a hand freely. **Carries over:** any game with finger collision takes the
  same list (`handzones.json`, a bone, an offset in that bone's own axes, a size, a length).
- **Slots that grow** instead of a fixed count: nothing is made until asked; 200 extra cost nothing measurable on the
  simulator (14.1 ms against 15.1 with 4). They appear about three a second.
- **A stretched zone is a line plus a size**: inside = within the size of the line; "nearest centre" measures to the
  line. **Carries over:** one rule for zones, collision shapes and their drawing.
- **One mouse layout for the whole app** (the person's spec): middle turns, wheel zooms, W A S D Z X fly, left =
  across and in depth, right = up / down / left / right, on whatever button is lit; FLY AROUND = the camera. Picking a
  thing switches flying on. **Carries over:** the drag is turned into the thing's own axes with the game's own turns
  (camera, gun, bone) read from the state file; proven live to 0.1 mm by writing what a drag would and reading the
  game's placed result back, without touching the real mouse.
- **Group colours in one small text file** (`colours.txt`, a line a group, `#` notes allowed), Windows' own colour
  picker in the app. **Carries over:** the same file shape for any game's spheres.

### Village, 2026-12-18 afternoon: the app's own face
- **The robot's hand moves from the camera's view**, not the body's: the hand's numbers are against the body (the head as
  it was when flying began), so a drag is turned by how far the flying camera has turned since. **Carries over:** any
  game where the robot's hands are set against the head while a free camera flies.
- **When nothing else is picked, the six sliders move the weapon in the hand** (the Weapon tab's numbers), so a knife or
  any weapon with no slide or magazine still has something to tune. **Carries over:** wherever the aim file keys weapons
  by their own number.
- **One font built into the app** (Chakra Petch, SIL Open Font License, registered for the process only), every button's
  words with capitals and drawn by the app on one line, centred; button groups apart with a gap and a thin line.
  **Carries over:** the whole app, every game.

### Village, 2026-12-19: the gun's own collision shapes, fingers that close onto the gun (RE8-198..201)
- **Collision shapes on the gun** (Collision tab): tubes riding the gun's own joints (a slide shape moves with the slide),
  one list per gun, drawn WITH depth so only the part standing out of the metal shows. **Carries over:** any game whose
  guns have named joints; the file shape (`gunshapes.json`) is the game's own.
- **The gun's surface sampled from the picture** (Village's `tools/sim/gsprobe.py`): a small ball pushed out along a line
  until its colour first shows, Ethan's hands hidden. 143 lines gave the LEMI's shape to within a millimetre. **Carries
  over:** any game where a ball can be drawn with depth and the window photographed; needs no mesh data.
- **Fingers close onto the gun while holding** and stop on its surface; let go, they ease open in a quarter second.
  **Carries over:** the maths (`fingermath.h`) is plain numbers; each game needs its finger joints and a hold.

### 2026-12-22 · Ashes 2063 (our GZDoom VR engine) · the link and the fly camera, written into the engine (ASH-066)

- **What it needed:** nothing from the app but a name: `GameKind.Ashes`, known by `gzdoomvr.exe`, the `evp` folder
  beside it, the weapon's name from the state file. Everything else is the engine's side.
- **What was different:** the engine is ours, so there is no hook and no plugin: the head enters the game in one
  call, and the picture is made in three places. Fly = the kept head put back at the first, the real head applied at
  the others. About seventy lines and one plain header with its own test.
- **Carries over:** the header (`evp_link.h`: the two files, the freshness rule, state only while the app is there,
  a pose into seven numbers, a number from a weapon's name) is plain C++ with no engine types: any engine we build
  ourselves can take it whole. The steps and the traps: `docs/PORTING.md`, the Ashes section, items 21 to 24.
- **Limit said at the start:** the whole-body pack used there (presidentkoopa's) has rigid hands with five ready-made
  poses and no finger joints; the Hand poses tab's finger work waits for our own jointed hands (ASH-053).
- **The Game tab (the same day):** the engine's own settings list offered through the bridge by name prefix (`vr_evp_groups`), a loaded pack's settings included; values owned by the game's thread go through stand-ins (`PORTING.md`, Ashes step 2, items 25 and 26).
- **Zone spheres and a body spot (the same day):** spheres drawn with the map's own particles, the grip zone from `zones.json`, the right hip as a spot measured from the head; all numbers console settings, so the Game tab has them (`PORTING.md`, Ashes step 3, items 28 to 32). Run twice on the pretend headset the same evening: the first run showed the hip on the wrong side (a sign), fixed; spheres, the grip zone from the file and the hip's weapon swap answer.
- **State:** run once on the pretend headset the same afternoon: the link, the fly camera (body still to the degree with the head 60 cm away and turned 40 degrees), 82 settings on the pipe, the app's status line. `PORTING.md`, "Ashes, the first run".
- **The grip zone holds (the same night):** one yes/no (`GripHold`: starts in the zone or by rule, the off hand's grip lets go) gates the engine's own two-handed aim and reports the off hand on the weapon for every body that draws hands; run on the pretend headset, 13 steps pass. `docs/PORTING.md`, Ashes step 4, items 33 to 35.

### 2026-12-22 · The Darkness (our own port) · Moves, built without touching the app (DRK-039)

**What the game needed:** the slide and the magazine played frame by frame from the app's slider, with the hand keyed
along them, as Village has since RE8-140.
**What carried over:** everything on the app's side. The app already plays any row the game names in `"partmoves"`, so
the port only had to say which rows move (`part` / `grip` -> `rack`, `well` -> `mag-pull`), take `move` + `step`, and
read `tracks.json` by its own gun number. The key format, the angle order and the "keys sit on how far the part is
pulled" rule are Village's, word for word.
**What was new for this game:** the magazine as an ordinary row's part (Village's is a special move tied to its
reload); the part's travel line taken from where the gun's model sits in the hand, so the drawn magazine and the hand
ride the same line.
**State:** port b088, compiled and number-tested, not run (docs/PORTING.md step 12).

### 2026-12-22 · The Darkness (our own port) · the fingers per key of a move (DRK-039, port b092, not run yet)

**What the game needed:** finger poses that change along a pull (the slide, a pump, the magazine), as Village has.
**What carried over:** the file names, the blend's rules (the posed key below and above the frame, a key with no file
skipped, a joint in only one file taken whole) and the "no ease inside a move" rule, all Village's.
**What was new for this game:** its own spot words ("magazine", "pump"), which the app did not know: the game now says
the spot in each `"partmoves"` row and the app uses it. The blend had to be written in the port's own joint angle
order (not Village's joint-frame turns), with a number test that checks the order against a matrix built separately.
**Carries over to the next game:** the `"spot"` word (any game with a part the app's list does not name), and the two
traps in `PORTING.md` step 13.

### Village, 2026-12-20: a narrow window wraps, a start-up diary (RE8-191, F-483)
- **The window wraps when it is narrower than its design** (1480 px; on a 16:9 screen SORT LAYOUT leaves it about 640):
  each row's groups of buttons (split at the gaps and the divider lines) go onto a line of their own when they do not
  fit, sliders and labels get narrower, a box's own rows wrap inside it, everything below moves down. No sideways
  scrolling on any tab at 640 or 960 px; at the design width every control is back exactly where it was built (checked
  by comparing pictures pixel for pixel). A table whose columns must stay under their titles (the finger table on Hand
  poses) lays itself out instead: one line per joint, ROTATE / SEPARATE / CURL across. **Carries over:** any game: the
  wrap reads the controls as they were built, nothing per game.
- **The start-up diary** (`evp_start.log` beside the exe, the start before kept): when the window was built and shown,
  the face, when the game first said "in play", every freeze of the window longer than a quarter second and every slow
  refresh, for the first three minutes. Written for F-483 (the app "glitching like crazy at first" once, not seen again).
  **Carries over:** every game.
