# The shared game half: one copy for every game (HR-055, 2027-01-01)

Tefa's goal, 2027-01-01: Enhanced VR Presence working on Village, The Darkness, Silent Hill 2, Hard Reset and Fallout by
21 January, in this order of need: grip zones for all guns, a hand pose saved per gun and per zone ("even in no zone is a
zone on it's own"), animations and timings, collision last.

Until now every game wrote its side of the app again. This note says what was the same code five times, what truly
differs, and what a game does from now on: take `gamehalf/evp_half.h` in unchanged and fill in one short list.

## 1. The game halves side by side `[inferred-static 2027-01-01, read from the six sources]`

| | Village | The Darkness | Silent Hill 2 | Fallout | Ashes | Condemned 2 |
|---|---|---|---|---|---|---|
| What it is | our REFramework plugin | our own port | our UEVR plugin + a Lua pack | our xNVSE add-on beside TTWVR | our GZDoom VR engine | our own port |
| The link (folder, freshness, state file) | puppet.cpp | vr_evp_link.cpp | evplink.cpp | ngo_evp.cpp | evp_link.h | its own copy |
| The small json reader | json_mini | FindBool / FindText / FindNumber | its own | its own | evp_zones.h Reader | its own |
| zones.json | leftgrip.cpp | vr_zones_link.cpp | none yet | none yet | evp_zones.h | none |
| tracks.json and the keys | partmove.cpp | vr_part_move_logic | none | none | evp_poses.h | none |
| The pose files' names and blend | handpose.cpp | vr_gun_poses + vr_pose_keys_logic | none | none | evp_poses.h | none |
| Tabs answered | all | all ten | game, holsters, freeze | freeze | zones, poses, freeze, game | game, freeze |

**The same code written again, every time:** finding and making the folder; "a file older than two seconds means the app
is gone"; "a file caught half-written is 'not yet'"; writing the state through a side file; reading yes / no, text and
numbers out of `evp.json`; `zones.json`'s layers (the gun's own over "default" over built-in, x y z together, r alone);
`tracks.json`'s keys and the straight line between them; the pose files' names and which one wins; the blend between a
move's key poses and its two traps; the 0.12 s ease; the state file's forty keys in the right spelling; the tabs list.
Each copy had its own small differences, and each difference was a fault waiting (The Darkness's first run of Moves: 15 of
19, three of the four misses were link rules Village already had).

**What truly differs per game, and nothing else:**
1. where the head, the gun, the hands and a moving part are (and in which axes the engine keeps them);
2. how a hand is put somewhere (the arm solve, or a swap of the hand's source in front of the game part's own hand code);
3. how a part is moved (a joint written each frame; whether the game puts it back by itself);
4. how a finger joint is written and read back (names, angle order);
5. what a shot is (the game's animation clip, or a clock of our own);
6. each gun's rows and first numbers;
7. where the shared folder is (beside the program; under a mod manager a real folder outside the game).

## 2. The design

```
        the app  <-- small files in one folder -->  evp_half.h (unchanged, every game)  <-- struct Game -->  the game's own code
```

`gamehalf/evp_half.h` (plain C++17, no engine types, no Windows types) is the left side of the old game parts, once:
the link, freshness, the tabs list, zones, the app's hand on a row, moves and their keys, the pose files, the state file.
`evp_half_files.h` is its small json and file rules, `evp_half_read.h` its readers, `evp_half_shapes.h` a zone's shape
(section 3), `evp_half_shot.h` a shot's clock and the kick, `evp_half_body.h`, `evp_half_spheres.h`, `evp_half_fingermath.h` and
`evp_half_collide.h` the Body and Spheres tabs (section 6); a game includes `evp_half.h` and gets them all. A game writes ONE class:

| The game fills in | What for | Needed for |
|---|---|---|
| `Id`, `Caps` | its name; the tabs it answers | the link |
| `Head`, `Gun`, `Hand` | where they are, in the room | the link, the fly camera, every helper |
| `Fly` | the head must not walk the body | the fly camera |
| `Zones` | the gun in hand's rows: key, spot word, the part it rides, built-in place and size, its move | Grip zones |
| `Part` | a moving part's place in the gun's axes and how far it is pulled | rows that ride a part; Moves |
| `HoldHand` | put a hand at a place on the gun (null = back to its controller) | HAND ON, Moves |
| `PullPart` | the app pulls a part 0..1 (off = the game's own again) | Moves |
| `Fingers`, `SetFingers` | the joints as drawn; write them (null = the game's own) | Hand poses |
| `Docked`, `Trigger` | the game's own "this hand is on that row"; the trigger | spots, when the game has its own dock |
| `GripHeld` | a hand's grip button | the half's OWN dock (`Half::UseDock`): a game with no hand-on-gun code gets one |
| `NudgeHand` | shift the drawn hand from where the controller has it | a hand coming onto a row (section 3) |
| `Aim` | the Weapon tab's seven numbers | Weapon |
| `KickNow`, and a call to `Half::Shot` when a shot leaves | the kick to lay on the gun this frame | Timings, for a game with no firing clip of its own (`Half::UseShotClock`) |
| `ShowZone` | the open row's shape to draw | the zone's picture in the game |
| `Fire` | FIRE, its frame, PLAY SLOW | Timings |
| `MoreState` | extra keys for the state file | whatever a game has beyond the list |

Everything but the first four has a "does nothing" default, so a new game starts with the link and the fly camera and
grows one tab at a time; `Caps` says which tabs it answers and the state file's `"tabs"` is made from it.
The game calls `Half::Tick(seconds)` from ONE thread, EVERY FRAME: its frame, or a thread of its own that runs as often
(then its answers must be safe to ask from there). The half looks at the app's files every 50 ms and writes the state
four times a second, only while the app is there; the hands, the fingers and the kick are worked out at every call, so
a hand coming onto a part moves with the frame rate, never in steps. A hand the half places is given in the GUN's own
axes: the game lays it on the gun each frame. `Hand` answers with the CONTROLLER's place; where the hand is drawn
(held, nudged) the half works out itself for the state file.

**It works in a plugin, a port and an engine we build**, because it asks for nothing but the standard library: no
handles, no engine maths. Axes are fixed once (metres; the room +Y up; a gun's axes +x LEFT, y up, z forward, Village's
measured meaning) and each game converts at its own edge, inside its `Game` class.

**Decided, with the reason:**
- *One header, not a library:* a plugin, a 32 bit add-on and an engine patch all take a header; none of them wants a
  second build system.
- *The half never looks inside finger angles* (PORTING item 11): it reads back what the app wrote. So a pose file stays
  one game's, and no handedness is assumed.
- *Spots are decided in the half:* the row the app holds the hand on, else the game's own dock, else the row whose shape
  the hand is inside (the nearest middle wins), else **"free"**. So "in no zone" is a zone in every game without a line
  of game code (RE8-368; Village's app already had the spot, the other games did not).
- *A row's zone rides its part by itself:* a row that names a part has its middle in the part's axes; the half asks
  `Part` each time. The Darkness had to be taught this by hand, per zone.
- *The app changes rows without letting go* (item 19) is handled once, in the half.
- *"fitted" in the state file means "this row can be used on this gun"* (the app greys a row without it). Whether
  zones.json had a say is the new key `"tuned"`. Found by the run with the real window: the first build had mixed them.
- *Not in the half:* the Game tab, Holsters and Collision. They are the MCP Game Bridge's values by naming convention
  (items 6, 9, 13) and already need no code per game.

**Added the same night (2027-01-01, the second sitting):**
- *The half's own dock* (`UseDock`): a hand inside a row's grip zone with its grip button held is ON the row and stays
  there until the button is let go, wherever the controller goes. A real pull of the row's part reads the move's keys by
  how far it is pulled, place and fingers. So a game with no hand-on-gun code of its own (Silent Hill 2, Fallout) has
  working grip zones from the class alone.
- *A hand coming onto a row* (section 3): by depth, every frame.
- *The Timings tab* for a game with no firing clip: `evp_half_shot.h`, LIFTED from The Darkness's tested
  `vr_shot_clock_logic` with its own 33 tests: FIRE held on a frame, PLAY SLOW, `kick.json`.
- *The Weapon tab's aim*: zones.json `aim`, the gun's own whole, else "default"'s.
- *HAND APPROACH* from the app (`move` = `near-<row>`, `near_dir`).

**Added with the first real game (2027-01-01, Silent Hill 2):**
- *`UseFileThread`:* every file read and the state written from threads of the half's own; the game's frame takes what was last
  seen. A game whose frame is tight calls it once before the first Tick (measured: 0.62 ms a frame with the app open before, 0.06 after).
- *`CostMax`:* the longest each part of a Tick took (words, places, files, hands, fingers, state), for the game's own log.
- *A row's hand turn:* `zones.json` `tx` `ty` `tz` (degrees about the gun's x y z) added to every hold's `turnDeg`. The window's three sliders (`hand: tip / swing / roll`) write them; the state says them back per row (`zones[].turn`). The sense: the right-hand rule in the gun's axes, about x, then y, then z (+tx the top tips forward, +ty the front swings to the gun's left, +tz the top rolls right); 0 0 0 = the game's own built-in turn for that row. A game may say its drawn left hand's axes (`lhand_fingers`, `lhand_palm`: unit, gun axes) so `tools/live_turn.py` can read a hold by numbers.
- *`tools/live_test.py <game id>`:* the first test of any game on the half, against the game itself.
- *`held_reach`* (a game's own state key, b264): a held hand's hold from its shoulder in arm lengths, left and right; beyond 1 no arm gets there and the tests do not judge the hand's place.
- *`tools/live_pull.py <game id>`:* the Moves slider on a running game, row by row: the part pulled by the app, where the row went, the held hand on its hold.
- *What a row says about itself (2027-01-01, for the window's picture and spot list):* `zones[].at` and `.onpart` (its place in
  the gun's axes, or on its part), `.spot` and `.side` (the hand's spot word and whose hand); `lspot_at` / `rspot_at` while the app
  shows a spot on a hand. The Hand poses tab lists a game's spots from them: "free", each row's "ready at <spot>" and spot, and for
  the gun hand the grip, the trigger pulled and its own rows. A game's copy of the half from before this says none of it: the
  window then takes a row's spot from `partmoves[]`, else its name.
- *The gun hand's own rows:* `HoldHand(Right, ...)` on the gun that hangs on that hand chases itself. A game places it only after taking the gun off the hand (Silent Hill 2: the rifle locked to the left controller for as long as the app holds the row).

**Added in the afternoon (2027-01-01, step F):** `body.json`, `handzones.json`, `solids.json`: section 6.

**Not built yet:** `gunshapes.json` wired in (read and placed, not yet asked of a game); `"cmd"` (the magazine's let-go) and
`magtune`. The Darkness's `vr_*_logic` files are the tested models to lift, by `tools/lift_collision.py`'s way.

## 3. Shapes with nodes, and the grip animation zone (RE8-370, RE8-369)

Tefa, 2027-01-01: *"shape it how i want to, make a 3d star if i wanted to shape it with nodes that can be added or
removed. same shaping tech would be great for all zones we use in all games"*; and *"a zone i can shape on the moving
part as well and that zone to be different from the grip zone - it's centre would always be in the middle of the moving
part ... once it reaches the outer edge of - lets call it grip animation zone for now - it gracefully and naturally gets
placed on the slide"*.

**A shape is nodes joined by links.** A node is a point about the zone's middle and a thickness; a link joins two nodes
with a tube that goes from one thickness to the other. One node is today's sphere; two nodes and a link are today's
stretched zone, and it now turns freely (RE8-215 falls out of this); a middle with six linked tips is a 3D star. Inside =
inside any node or any tube. Cost: one distance per node and per link, nothing in a frame's terms. Limit: 32 nodes.

In `zones.json`, beside a row's x y z r (older game parts step over the new keys):

```
"slide": { "x": 0, "y": 0, "z": 0, "r": 0.05,
           "nodes": [ {"x": 0, "y": 0, "z": -0.06, "r": 0.02}, {"x": 0, "y": 0, "z": 0.06, "r": 0.02} ], "links": [ [0, 1] ],
           "anim":  [ {"x": 0, "y": 0, "z": 0, "r": 0.10} ], "anim_links": [] }
```

**The grip animation zone** is a second shape on the same row, about the middle of the row's PART, so it moves with
the part. It does not decide whether the hand grips (the grip zone does); it gives one number, **how far in the hand is:
0 at the outer edge, 1 at the middle**, whatever the shape (`Shape::Depth`: along the line from the middle through the
hand, how much of the way from the edge the hand has come).

**This is Village's HAND APPROACH (RE8-153) grown, not a second thing.** Village already plays a move by the depth of
the hand in a row's GRIP zone: `tracks.json` `near-<row>` for the hand's shift and turn (frame 0 at the edge, locked at
zero so crossing the edge never jumps), and the fingers from `<gun> @ ready at <spot> @ <frame>`. The half does the
same every frame, and where a row has an animation zone the depth is read in THAT shape, about the middle of the part.
So the files, the app's HAND APPROACH button and its slider stay as they are; the new zone only changes where the edge
is. Tefa makes it the way he makes a rack today: HAND APPROACH, drag the slider, set the hand and fingers at a few
frames. A row with no `near-<row>` keys and no `ready at` pose files does nothing: everything as before.

**Proven** `[verified-numerically 2027-01-01]`: sphere, stretched, tapered, star and two separate balls; depth 0 / 0.5 / 1
on each; the depth only falls walking out along a star's arm. `[verified-live 2027-01-01, the pretend game, n=1]`: a hand
7 cm along a stretched slide zone is on the slide where a ball of the same thickness would not reach; a hand 7 cm beside
the slide is in no grip zone ("free") and 0.3 deep in a 10 cm animation zone.

**Open, for the build (OPUS) and for Tefa's eye:**
- the app's side: BUILT (`app/ZoneNodes.cs`): SHAPE, NODE, ADD NODE, REMOVE NODE, LINK under the open row; the sliders move the
  picked node. **The PICTURE is built too (2027-01-01, `app/ZonePicture.cs`)**: beside the tuners, nodes as balls, links as tubes,
  the picked node white, the other shape see-through, the middle and the part's middle marked, the gun's lines with a tick a
  centimetre; still, turned by buttons; for a game on the shared half, **and for Village since its plugin took the shape maths
  (2027-01-01, step D, below)**, **and for The Darkness since its port took it (2027-01-01, step E, below)**;
- a fast hand: the shift follows the depth at once (no ease in time yet); whether that snaps is for Tefa's eye in a game;
- what a real hand does at depth 1 (the grip zone takes over: nothing changes for the docked hand).

### Village takes the maths without taking the half (2027-01-01, step D)

Village's plugin stays on its own code (section 5). The shapes reached it by LIFTING `evp_half_shapes.h` whole: a copy in the
plugin's source with one line on top saying where it came from, never a second version of the maths. Around it the plugin wrote
only what is Village's own:
- **a reader** (`zoneshape.h`) that follows `ReadShape` rule for rule on Village's own small json reader: the same keys, the same
  limits (32 nodes, 2 mm, 3 cm unsaid), the gun's own list over "default"'s whole;
- **the place** (`zonenear.h`): a point of the game world into a row's own axes and back (the gun's turn, the mirror for a gun in
  the left hand), and which shape a hand comes INTO (the animation zone about the part's JOINT, else a grip zone with nodes);
- **one `if` in the zone loop**: a row with nodes asks `Shape::Holds`; a row with none runs the sums it always ran, untouched.
  A no-game test writes the old sums out again and holds the lifted maths against them at some 4,900 points per zone.

Three things the half does that Village does differently, on purpose:
1. **Nearest zone:** the half compares the hand's distance to each zone's MIDDLE; Village compares the distance to the zone's
   middle LINE (its stretched zones, RE8-180). For a shape that is the distance to its SPINE (nodes' middles and links' middle
   lines: `zoneshape::spine`), which is Village's number for a sphere and a stretched zone, unchanged.
2. **Which point of the hand:** Village's grip zones are measured from the PALM as drawn (F-504) and the approach's depth from
   the CONTROLLER's point. The animation zone is measured from the controller's point for both "in it" and "how deep": the
   approach shifts the drawn hand, so measuring the drawn hand would feed the shift back into itself.
3. **A hand in the animation zone but not yet in the grip zone** gets the row's `ready at <spot>` fingers (Village's finger code
   took that spot only from the grip zone): only when the row has a `near-<row>` move, so a row without one still reads "free".

What Village's state file says per row is the half's own (`nodes`, `anim`, `at`, `onpart`, `spot`, `side`). **`at` is the sign the
window goes by:** a Village plugin that says it takes shapes (the picture and "the game has it"); an older build says none of it,
and the window draws no picture and says "this game's part does not take it yet".

### The Darkness takes the maths without taking the half (2027-01-01, step E)

The port stays on its own copy of the link. `evp_half_shapes.h` is in its source whole (`src/evp_half_shapes.h`); around it
`vr_zone_shapes_logic.h` (the reader by `ReadShape`'s rules on the port's own json, the place, "coming onto a row") and one `if` in
its dock. It had no HAND APPROACH: that was built with it, in the half's shape (a free hand's depth in the row's animation zone,
else its grip zone, reads `near-<row>`; the app's walk from the edge by `near_dir`). It says the six keys per row, and a left hand
in no zone is the spot "free". Where it differs from the half, on purpose:
1. **Which point of the hand:** the left CONTROLLER's, for the dock and the depth alike.
2. **The middle of a row's part:** where the port places the row before zones.json's own x y z (the model's place, a pistol's
   built-in spot), carried back with a locked slide. The port has no joint at hand for every gun.
3. **"ready at <spot>"** only for a row that has a `near-<row>` move (Village's rule), and a coming hand falls back on the free
   hand's pose files.
4. **The magazine well's own rules** (pulled out downward, B's catch at 2.5 reaches) stay on the row's r.
Nearest zone is by the middles there too: the half's own rule. Proof: the port's `tests/zone_shapes` (55 checks), its
`dk_shapes.py` on the pretend headset (33 of 33), `tools/live_darkness_shape.py` (8 of 8).

## 4. The proof with no game

`gamehalf/pretend_game.cpp` fills the list in with one pistol made of numbers (Village's LEMI and its six rows).
- `gamehalf/run_test.bat`: 46 number checks of the headers, The Darkness's 33 of the shot clock, its 32 of the body and its 57 of
  the spheres, and a compile-only check with Windows' macros there. `[verified-numerically 2027-01-01, 168 of 168]`
- `python tools/half_test.py <work folder> --app` as it stands after step F: 159 of 159, plain and with the file thread.
- `python tools/half_test.py <work folder>`: the app's words spoken by the test, the state read back: 61 lines (the link,
  the app's hand, moves and key poses, "free", the gun hand, a real hand coming in, gripping and pulling the slide,
  HAND APPROACH, a shot held and slowed, the kick, the aim). `[verified-live 2027-01-01, the pretend game, n=2 full passes]`
- `python tools/half_test.py <work folder> --app`: the REAL window on the pretend game, through its test hook: it names
  the gun, lists the rows, a click on the slide's row hands the game that row's shape, HAND ON puts the pretend left
  hand in the row's middle. 7 lines; 68 of 68 in all. `[verified-live 2027-01-01, app 469caa8, n=2]`

No game's own half was swapped. Village's stays as it is until the others run on this one.

## 5. What each game does next

| Game | State on 2027-01-01 | The step |
|---|---|---|
| The Darkness | all ten tabs, on its own copy; **nodes, the grip animation zone and the spot "free" since 2027-01-01 (step E, test copy b156, section 3)** | its link is not swapped before February. Its tested readers (kick, body, spheres) are in the half since step F. A change to `evp_half_shapes.h` is copied into its `src/` again. Still to reach it the same way: a row's hand turn (`tx` `ty` `tz`) |
| Silent Hill 2 | **on the shared half since 2027-01-01 (b264; its copy of the header is one step behind the window's picture and spot list: take `gamehalf/` in again at its next build)**: link, Game, Holsters, fly, Grip zones (a fixed hand angle per row; the gun hand on the rifle's bolt), Hand poses, Timings (b263), a part's pull on every gun (b264); six guns, seventeen rows | nothing owed to the half; next is the app's own step (a picture of a row's nodes) and Tefa's poses |
| Fallout | link and fly hold | the same class in the add-on; first FO-120 (any gun in the hand on demand); the hand belongs to TTWVR, so `HoldHand` is the hard one |
| Hard Reset Redux | nothing; **not in the headset yet** | see below |
| Village | whole, on its own code; **nodes and the grip animation zone since 2027-01-01 (step D: `evp_half_shapes.h` lifted whole into the plugin, section 3)** | not swapped. A change to `evp_half_shapes.h` is copied into Village's `native/src/` again (its no-game test runs against the copy). Still to reach it the same way: a row's hand turn (`tx` `ty` `tz`) |

### Hard Reset Redux: what it has to fill in

Redux has no headset picture yet: the plan for it waits for Tefa's yes (HR-038), and its first flat start is not done.
Enhanced VR Presence needs a head, two hands and a gun drawn by our own code before any tab can answer. So for Redux
the list is two lists:

**Before the half can do anything (the port itself):** the two-eye picture (HR-038 steps 0 to 4); the head pose into the
game's camera; our hands drawn (the 2011 game's glove models and bone names carry over); the gun hung on the hand.

**Then, the class:**
1. `Head`, `Hand`: from our OpenXR side, the room as it is. `Fly`: keep the game's camera where it stood.
2. `Gun`: the weapon's name from the game's script side (the weapon tables were read on 2026-12-17) and its place = the
   right hand's, turned into +x left / y up / z forward.
3. `Zones`: per gun, its rows. Our own guns (HR-034, built in parts with named nodes: `Muzzle_Single`, the drum, the
   magazine) carry their own anchors: a row's part is the node's name.
4. `Part`, `PullPart`: the node's place; our own models, so the joint is ours to write.
5. `HoldHand`: our own hand code, so it is a swap of the hand's source.
6. `Fingers`, `SetFingers`: the glove's finger bones, named as the app names them (HR-008).
7. `Fire`: a clock of our own, as in The Darkness (we draw the gun ourselves).

Sizes: 2 to 7 are days once the port's own list is done; the port's own list is the open question for 21 January.

## 6. The Body tab and the Spheres tab in the half (step F, 2027-01-01)

`body.json`, `handzones.json` and `solids.json` are read by the half for every game (`gamehalf/evp_half_collide.h`). The sums are
The Darkness's, LIFTED by `tools/lift_collision.py` with their tests (`evp_half_body.h`, `evp_half_spheres.h`, `evp_half_fingermath.h`);
`python tools/lift_collision.py <the-darkness-vr repo> --check` says whether they still are what a lift gives.

| The game fills in | What for | File |
|---|---|---|
| `Body` | the Body tab's numbers, told when the file changes (null = the game's own body). `limbs::ArmOf` / `LegOf` give a limb's factors. An arm's LENGTHS are shown to the arm solve BEFORE it (`limbs::MovesOf`); widths and a hand's size are laid on AFTER the hand is placed (`limbs::ScaleChain`, `limbs::KeepSize`) | body.json |
| `ArmShapes` | an arm's 17 shapes and each finger's bending line, in the room; the signs of a sphere's axes on that hand | handzones.json |
| `HandSpheres` | that arm's added spheres this frame, in the room: the other hand's fingers meet them (`fm::measure`) | handzones.json |
| `BodyJoint` | one of the app's fifteen body parts: its place and its right, up and front | solids.json |
| `RoomInWorld`, `Level` | where the room stands in the game's world, and the level's name ("" = not known: no world sphere placed). Not filled in = the room is the world | solids.json |
| `PushHand` | a free hand's target moved out of the deepest shape (room metres), before the game's arm solve; null = not pushed | solids.json |

**Decided, with the reason:**
- *The half tells, the game lays on.* Only the game knows its bones and when its arm solve runs, so the half hands over numbers and ready
  sums and never writes a bone.
- *The push is the last step* of a Tick (after a row's hold and a nudge), and a hand held on a row is not pushed: it is where the gun is.
- *A world sphere is kept in the world:* its place and the room's axes of the moment it was first seen go to `solids_world.txt` beside the
  app's files, under the level's name. Only places within 8 m of the head are looked at.
- *What stayed in The Darkness:* the sums through its view buffer and its gun's place in the hand. The half asks `RoomInWorld` instead.
- *The gun's own shapes (`gunshapes.json`)* are read and placed by the lifted code (`spheres::GunShapesFrom`, `PlaceGunShape`) but NOT
  wired into the half yet: which way each game's gun parts turn their axes needs a look in a game.

The state file says `"body"` (`file`, `not_yet`, each arm's six factors, each leg's two), `"handzones"` and `"solids"` (The Darkness's own
pieces, letter for letter). **Proven on the pretend game only** `[verified-live 2027-01-01, the pretend game, n=2]`; no real game has
taken it. Each game takes it in its own window, at its own next build.
