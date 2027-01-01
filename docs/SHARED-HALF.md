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
`gamehalf/evp_half_files.h` is its small json and file rules, `gamehalf/evp_half_shapes.h` a zone's shape (section 3); a game
includes `evp_half.h` and gets all three. A game writes ONE class:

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
| `ShowZone` | the open row's shape to draw | the zone's picture in the game |
| `Fire` | FIRE, its frame, PLAY SLOW | Timings |
| `MoreState` | extra keys for the state file | whatever a game has beyond the list |

Everything but the first four has a "does nothing" default, so a new game starts with the link and the fly camera and
grows one tab at a time; `Caps` says which tabs it answers and the state file's `"tabs"` is made from it.
The game calls `Half::Tick(seconds)` from ONE thread: its frame, or a thread of its own (then its answers must be safe
to ask from there). The half looks at the app's files every 50 ms and writes the state four times a second, only while
the app is there.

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

**Not built yet (OPUS, in this order):** `kick.json` and the kick's keys (Timings beyond FIRE); `body.json`,
`handzones.json`, `solids.json` (Body, Spheres); `aim` in zones.json (the Weapon tab); `"cmd"` / `"near_dir"` (HAND
APPROACH); `magtune`. Each is a reader plus one or two lines in `Game`; The Darkness's `vr_*_logic` files are the
tested models to lift from.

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
hand, how much of the way from the edge the hand has come). The hand's way onto the part is then a move played by that
number instead of by the slider: keys for the place and turn (`tracks.json`, move `near-<row>`, which the app's HAND
APPROACH already writes) and key poses for the fingers (`<gun> @ <spot> @ near @ <percent>`).
Tefa makes it the way he makes a rack today: drag the depth, set the hand and fingers at a few depths.

**Proven** `[verified-numerically 2027-01-01]`: sphere, stretched, tapered, star and two separate balls; depth 0 / 0.5 / 1
on each; the depth only falls walking out along a star's arm. `[verified-live 2027-01-01, the pretend game, n=1]`: a hand
7 cm along a stretched slide zone is on the slide where a ball of the same thickness would not reach; a hand 7 cm beside
the slide is in no grip zone ("free") and 0.3 deep in a 10 cm animation zone.

**Open, for the build (OPUS) and for Tefa's eye:**
- the app's side: nodes shown and dragged in the Grip zones tab (add, remove, link), in the app's own 3D view first,
  because not every game can draw a shape in its world;
- the blend from "controller" to "on the part" by depth: place, turn and fingers together, eased in time as well so a
  fast hand does not snap;
- what a real hand does at depth 1 (the grip zone takes over: nothing changes for the docked hand).

## 4. The proof with no game

`gamehalf/pretend_game.cpp` fills the list in with one pistol made of numbers (Village's LEMI and its six rows).
- `gamehalf/run_test.bat`: 40 number checks of the two headers. `[verified-numerically 2027-01-01, 40 of 40]`
- `python tools/half_test.py <work folder>`: the app's words spoken by the test, the state read back: 42 lines.
  `[verified-live 2027-01-01, the pretend game, n=2 full passes]`
- `python tools/half_test.py <work folder> --app`: the REAL window on the pretend game, through its test hook: it names
  the gun, lists the rows, a click on the slide's row hands the game that row's shape, HAND ON puts the pretend left
  hand in the row's middle. 7 lines; 49 of 49 in all. `[verified-live 2027-01-01, app 469caa8, n=1]`

No game's own half was swapped. Village's stays as it is until the others run on this one.

## 5. What each game does next

| Game | State on 2027-01-01 | The step |
|---|---|---|
| The Darkness | all ten tabs, on its own copy | nothing must change before February. Lift its tested readers (kick, body, spheres) into the half; swap its link later |
| Silent Hill 2 | link, Game, Holsters, fly | the first real user: its plugin's `Game` class: the gun's place and each gun's rows, the hand's source swap, the finger joints. Then zones, poses, moves come from the half |
| Fallout | link and fly hold | the same class in the add-on; first FO-120 (any gun in the hand on demand); the hand belongs to TTWVR, so `HoldHand` is the hard one |
| Hard Reset Redux | nothing; **not in the headset yet** | see below |
| Village | whole, on its own code | not swapped. New things (nodes, the animation zone, "free" everywhere) reach it by lifting the two headers' maths into its plugin |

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
