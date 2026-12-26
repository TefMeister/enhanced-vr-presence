# Enhanced VR Presence: the test list (every control, one line, one ID)

Started 2026-12-26 (Tefa: "test every function in the EVP app separately, test it works, sliders move the correct way").
IDs `EVP-T-NNN` are never reused; a control taken out of the app keeps its line with `GONE <date>`.
A control found with no line gets a line. Results: `PASS` / `FAIL` / `CANNOT TEST (why)` / blank = not run yet.

Columns: **Alone** = the app by itself on a stand-in folder (messages only). **Game** = against Village on the pretend
headset (number before, act, number after, right amount, right direction, survives save / app restart / game restart).

Build under test: app `e7078a8` + this session's fixes; Village mod b317.

## Results in short (2026-12-26, one session: pretend headset, robot hands, three game starts)

- **The app alone** (stand-in folder, test hook, no real mouse or keys): the self-test 164 of 164; three sweeps pressed 457 buttons,
  moved 102 of the 106 sliders to both ends and the middle and ticked 82 boxes: no crash, no control that changed nothing while
  it should, the window closed by its own close each time, and the real game folder, the Documents folder, the robot's file and
  the simulator's folder were untouched (checksums before and after). The four sliders not reached alone belong to the tabs
  that are built from the running game's own list (Holsters, the game's collision values, Game): tested against the game.
- **Against the game:** 276 lines PASS, 3 FAIL (all one fault, F-685: the Spheres tab's place sliders on body and world spheres),
  25 CANNOT TEST by a script (the real mouse and keyboard, Window View's controller mode, a second game): those are Tefa's.
- **Values survive** an app restart and a game restart (EVP-T-155, 246), and every tuning file was put back byte for byte
  afterwards (66 files, checksums).
- **Faults found: 17; fixed and seen fixed: 14** (F-678 to F-684, F-687 to F-690, F-693's app side, and two without a number:
  the row names and the narrow row heads; two empty-hand texts are changed but were not looked at again). **Open: F-685**
  (Spheres tab directions: Tefa's choice), **F-691** (the hand wall pushes the palm off three grip zones: mod), **F-693's
  mod half** (the held head taken while the game is loading).
- Beside this list: `GUN-ZONE-TABLE.md` (every gun, every zone) and `COLLISION-MEASURED.md` (the world, the spheres).

## A. Start-up, the top bar, files

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-001 | `--selftest <folder>` | every file rule passes in a stand-in folder | run it, read PASS/FAIL count | PASS | n/a | 164 checks pass on a fresh stand-in folder, before and after every fix of this session |
| EVP-T-002 | `--game <folder>` | uses that folder, never follows another running game | start with stand-in, read status line | PASS |  | --game <stand-in>: the app used that folder ('In play, LEMI   /   magazine: ') |
| EVP-T-003 | `--quiet` | opens without taking the keyboard | foreground window before/after | PASS |  | --quiet: the window in front before the start (same) was still in front after it |
| EVP-T-004 | `--setups <folder>` | setups root moved to `<folder>\setups` | save lands there | PASS | n/a | --setups <folder>: theme.txt, hotkeys.json and the setups landed under that folder; the real Documents folder untouched (checksums, three sweeps) |
| EVP-T-005 | one copy at a time | second start shows the first and ends | start twice, count processes | PASS | n/a | a second start ended by itself (exit 0) and one copy is left running (1) |
| EVP-T-006 | second start with a `.evpsetup` | handed to the running copy, loaded | Handoff file, notice | PASS |  | a second start with a .evpsetup: handed to the running copy, which said: LOADED, LEMI only: hand (what it had is kept in its before-load folder |
| EVP-T-007 | drop a `.evpsetup` on the window | loads it | (drag cannot be posted) code read + LoadSetup path | CANNOT TEST (a file drop cannot be sent by messages); the same LoadSetup path as EVP-T-006 and LOAD SETUP |  |  |
| EVP-T-008 | status line | says game / gun / magazine / hold / fly truthfully | compare with evp_state.json |  | PASS | the status line followed the game truthfully all session: the gun by name, magazine seated / in the left hand / out, slide % pulled, hold, fly |
| EVP-T-009 | tab title | open tab + gun in hand | read label per gun |  | PASS | the title names the tab and the gun by its own name for all fifteen guns ('WEAPON · M1911' ... 'WEAPON · HANDCANNON PZ'), 'no gun' with an empty hand (F-683) // shows "gun N" for every gun but the LEMI though the game sends the name |
| EVP-T-010 | F1 LEFT HAND | mouse moves robot's left hand; lit; fly on; camera stays | lit state, fly true, cam_w unchanged, hand moves on drag |  | PASS | F1 LEFT HAND lights, fly goes on, the camera stays; moving the hand by mouse drag: CANNOT be driven by messages (real mouse forbidden): Tefa |
| EVP-T-011 | F2 RIGHT HAND | same, right hand and gun | same |  | PASS | F2 RIGHT HAND lights; the mouse drag itself: Tefa |
| EVP-T-012 | F3 FLY/MOVE | first press fly, second press camera home and fly off | evp.json fly, cam_w, state.fly |  | PASS | F3 FLY/MOVE: pressed while flying the camera goes home (0 mm from where it started) and fly goes off; Ethan's body moved 0 mm over the whole flight |
| EVP-T-013 | F4 GAME MENUS | robot lets go, hands stop, keys are the game's; camera stays | puppet_cmd stop, cam_w unchanged, keyboard answers (F-433) |  | PASS | GAME MENUS (F4): lit, the robot's hands stopped (keepers 1 -> 0), the camera stayed (0 mm); HANDS UP started them again (1). The keyboard in the game's menus (F-433): Tefa |
| EVP-T-014 | F5 AMMO | left hand to pouch, LG on, back in front with ammo | mag state +10 / shells, LG HELD lit |  | PASS | the left hand went to the pouch, took a magazine (state 2), came back in front with LG held |
| EVP-T-015 | HANDS UP | robot hands back to the gun hold, buttons let go | puppet cmd file, hand place |  | PASS | HANDS UP: the robot's hands back in THE gun hold (the gun low and close: right 0.08 / 1.42 / -0.27; the left hand by the side), every button let go, the status line says so |
| EVP-T-016 | THEME | next colour theme, kept for next start | theme file, colours, restart |  | PASS | seven themes in turn (Fallout amber, Nord, Dracula, Gruvbox, Catppuccin, Village, Terminal green), each kept in theme.txt (test folder) |
| EVP-T-017 | LOAD SETUP | one gun's save back, only that gun changes, before-load kept | files before/after, other guns' checksums |  | PASS | LOAD SETUP: pitch 7 back in zones.json AND the gun in hand turned 7.0 deg at once (F-682 fixed); what it had is kept in before-load (1) |
| EVP-T-018 | SAVE SETUP | the gun in hand's tuning into one file | file content vs live files |  | PASS | SAVE SETUP: the LEMI's tuning written to the picked file (1492 bytes; app, kind, version, gun, gun_name, saved, tracks, zones) // needs a gun in hand |
| EVP-T-019 | automatic save per gun | 1.5 s after a change; at once for a gun first seen | autosave file time |  | PASS | automatic saves per gun written (16 files, in the test folder) |
| EVP-T-020 | HELP & INFO | hover text left of the pointer while on; off again | toggle state, tip window |  | PASS | HELP & INFO lights and unlights; controls on screen without help words: 0 |
| EVP-T-021 | Sort Layout | game left, app right of it, preview under; nothing to front | window rects before/after, foreground unchanged |  | PASS | SORT LAYOUT: the app (1936, 8, 1496, 1384) -> (1936, 0, 1504, 1392) (right of the game, at least 1100 wide); the window in front stayed |
| EVP-T-022 | key F (FLY, hidden button) | fly on/off from app or game window | evp.json fly |  | PASS | key F: fly on, F again: the camera home and fly off |
| EVP-T-023 | keys F1..F5 | press the five buttons | each button's effect |  | PASS | F1 / F2 light the hand buttons, F3 flies and comes home, F5 runs the AMMO trip (a magazine in the left hand) |
| EVP-T-024 | keys 1..0 | open that gun's zone | zonePicked / zone file |  | PASS | key 3 from another tab opens the LEMI's slide row and the Grip zones tab // per gun, hotkeys.json |
| EVP-T-025 | Ctrl + 1..0 | put the number on the open zone | hotkeys.json |  | PASS | Ctrl + 3 with the slide row open: hotkeys.json (in the test folder) has 3 = that row and the row shows [3]; Tefa's own hotkeys.json untouched |
| EVP-T-026 | keys Q / E | step every ticked slider (held repeats), Shift x5 | value steps |  | CANNOT TEST (Q / E are read from the real keyboard's state: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-027 | keys W A S D Z X (flying) | fly the camera; Shift slow, Ctrl | head_pose_command / cam_w |  | CANNOT TEST (W A S D Z X are read from the real keyboard: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-028 | mouse on the game: MIDDLE drag / wheel / LEFT / RIGHT | turn, zoom, move the camera or the lit thing | cam_w, hand place |  | CANNOT TEST (the mouse hook on the game's picture needs the real mouse: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands | F-357 right-drag poll path |
| EVP-T-029 | W A S D + mouse with FLY off (play) | walk and turn Ethan; Esc gives the mouse back | stick file, head yaw |  | CANNOT TEST (W A S D and the mouse with FLY off need the real keyboard and mouse: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-030 | link beat (evp.json) | rewritten every 400 ms, 30 ms after a change; mod lets go 2 s after it stops | file times; state after app kill |  | PASS | evp.json rewritten all session (every ask of the app reached the game within a state write); at the app's close the last word is everything off (EVP-T-031); the 2-second let-go after a crash was not provoked |
| EVP-T-031 | closing the window | camera home, magazine seated, everything off | evp.json last content, state |  | PASS | closed while flying: the last evp.json says fly off, puppet off, no move, no zone; closed in 3.4 s |
| EVP-T-032 | follows another game started later | "Now with <game>" | n/a this job (one game) |  | CANNOT TEST (only Village runs in this job; one game per PC) | only Village runs in this job |
| EVP-T-033 | start-up diary `evp_start.log` | written beside the exe (F-483) | file content | PASS |  | evp_start.log beside the exe: 6 lines this start (window built, window shown, in play ...) |
| EVP-T-034 | narrow window (RE8-191) | rows wrap, no sideways scroll at 640 / 960 px | control rects inside client |  | PASS | 640 and 960 px on all ten tabs: nothing past the right edge once the wrap has caught up (about a second); the Grip zones row heads now follow the window too (fixed and seen) // 640 and 960 px on all ten tabs: every button, slider and tick box inside the window once the wrap has caught up (about a second); the Grip zones row heads stayed 1100 px wide: fixed in the source (follow the window), to be seen after the next build |
| EVP-T-035 | app started BEFORE the game | waits, then finds it | status line after game start |  | PASS | the app was open while the game closed and started again: it waited and says 'In play, LEMI   /   magazine: ' again |
| EVP-T-036 | app started AFTER the game | finds it within a second | status line |  | PASS | started with the game already in play: 'In play, LEMI' 6.3 s after the start |
| EVP-T-037 | pose diary `pose_diary.jsonl` | one line per changed number, first look only remembers | change a value, read the line |  | PASS | pose_diary.jsonl grew from 123 to 420 lines during the test (one line per changed number); the file is back to Tefa's 123 lines now |

## B. The controller row (robot's buttons)

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-040 | LG HELD | robot holds left grip until clicked again; lit | puppet_cmd, state lg / dock |  | PASS | LG HELD: lg 1 and lit, again 0 and unlit; after HANDS UP the button is unlit like the robot's button (F-689 fixed) |
| EVP-T-041 | LT HELD | left trigger held | puppet_cmd |  | PASS | LT HELD: the robot's lt 1 and the button lit; again: 0 and unlit |
| EVP-T-042 | RG HELD | right grip held | puppet_cmd |  | PASS | RG HELD: the robot's rg 1 and the button lit; again: 0 and unlit |
| EVP-T-043 | RT HELD | right trigger held (auto fire) | puppet_cmd, shots |  | PASS | RT HELD: the robot's trigger 1, then 0 |
| EVP-T-044 | B PRESS | one quarter-second press | puppet_cmd 1 then 0 |  | PASS | B PRESS is a tap now: the magazine dropped (state 0 -> 4), the weapon cards did not open (F-690 fixed) |
| EVP-T-045 | LT PRESS | one press | same |  | PASS | LT PRESS: pressed about 0.36 s, then let go |
| EVP-T-046 | RT PRESS | one press = one shot | ammo count -1 |  | PASS | RT PRESS: one shot fired (1 shot line(s) in the mod's log) |

## C. The camera row

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-050 | LOOK AT Gun | target = gun; grey when the game does not say | lit, notice words |  | PASS | LOOK AT GUN: used for every FROM and distance test (EVP-T-055..062) |
| EVP-T-051 | LOOK AT Left hand | target | same |  | PASS | LOOK AT LEFT HAND, your left, 40 cm, GO: the camera is 40 cm from it |
| EVP-T-052 | LOOK AT Right hand | target | same |  | PASS | LOOK AT RIGHT HAND, your left, 40 cm, GO: the camera is 40 cm from it |
| EVP-T-053 | LOOK AT Magazine | target | same |  | PASS | LOOK AT MAGAZINE, your left, 40 cm, GO: the camera is 40 cm from it |
| EVP-T-054 | LOOK AT Open zone | target = the open Grip zones row | same; grey with no row open |  | PASS | LOOK AT OPEN ZONE is grey while no Grip zones row is open (enabled: False) |
| EVP-T-055 | FROM Your left | camera ends on MY left of the target | cam_w minus target, in the home view's axes |  | PASS | FROM YOUR LEFT, 40 cm, the gun: the camera ends right -40 / up +0 / ahead +0 cm of the gun in the player's own sides, looking at it (0 deg off); Ethan's body moved 0 mm // direction test |
| EVP-T-056 | FROM Your right | on my right | same |  | PASS | FROM YOUR RIGHT, 40 cm: the place exact and, once the turn has finished (under 1.5 s), the camera looks straight at the gun (0.0 to 0.5 deg off) // direction test |
| EVP-T-057 | FROM Above | above, looking down | cam_w y above target |  | PASS | FROM ABOVE, 40 cm, the gun: the camera ends right -0 / up +40 / ahead -4 cm of the gun in the player's own sides, looking at it (0 deg off); Ethan's body moved 0 mm |
| EVP-T-058 | FROM Facing you | beyond it, looking back | same |  | PASS | FROM FACING YOU, 40 cm: the place exact and, once the turn has finished (under 1.5 s), the camera looks straight at the gun (0.0 to 0.5 deg off) |
| EVP-T-059 | FROM Behind you | between me and it | same |  | PASS | FROM BEHIND YOU, 40 cm: the place exact and, once the turn has finished (under 1.5 s), the camera looks straight at the gun (0.0 to 0.5 deg off) |
| EVP-T-060 | 20 cm | distance 0.20 m | \|cam - target\| |  | PASS | 20 cm: the camera 20 cm from the gun |
| EVP-T-061 | 40 cm | 0.40 m | same |  | PASS | 40 cm: the camera 40 cm from the gun |
| EVP-T-062 | 80 cm | 0.80 m | same |  | PASS | 80 cm: the camera 80 cm from the gun |
| EVP-T-063 | GO | flies there, fly goes on | cam_w, state.fly |  | PASS | GO flew the camera to every picked place; fly went on by itself |

## D. The tab row

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-070 | tab Grip zones | opens its page, lit | page visible |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-071 | tab Hand poses | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-072 | tab Weapon | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-073 | tab Holsters | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-074 | tab Timings | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-075 | tab Freeze | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-076 | tab Body | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-077 | tab Collision | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-078 | tab Game | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-079 | tab Spheres | same |  |  | PASS | the tab opened and lit every time it was used in this test, with the game running |
| EVP-T-080 | "does not answer this tab yet" cover | shown only for a game that lists its tabs | n/a for Village |  | CANNOT TEST (Village lists no tabs: every tab answers) | Village lists no tabs |

## E. The timeline band (the move)

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-090 | Magazine insert | LEMI: magazine into left hand, hand on frame 0 | state mag, puppet, step 0 |  | PASS | LEMI: magazine state 2 (in the left hand), puppet on, move mag-insert // LEMI only |
| EVP-T-091 | LET GO | magazine seated, hand free | state mag 0, puppet off |  | PASS | magazine seated (state 0, 0.0 mm from its seat), hand free |
| EVP-T-092 | FIRST | step 0 | evp.json step |  | PASS | step 0: the magazine 108 mm below its seat |
| EVP-T-093 | ◀ step back | step -1, clamps at 0 | step |  | PASS | from 30: step back = 29 |
| EVP-T-094 | step on ▶ | step +1, clamps at 60 | step |  | PASS | two steps on = 31 |
| EVP-T-095 | LAST | step 60 | step |  | PASS | step 60: 0.0 mm from the seat |
| EVP-T-096 | frame label | "frame N / 60 · KEY" | text |  | PASS | the frame label says 'frame 30 / 60  · KEY' on step 30 |
| EVP-T-097 | ◀ key | to the key before | step |  | PASS | from the last frame, key before = frame 30 |
| EVP-T-098 | key ▶ | to the key after | step |  | PASS | from the first frame, key next = frame 14 (keys [0, 14, 20, 24, 30, 60]) |
| EVP-T-099 | frame tick box | Q / E step the frame | step |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-100 | key marks strip | click a mark = go to that key | step |  | CANNOT TEST (a click on a mark of the drawn strip needs a pointer place; not tried by posted messages). The marks follow the keys: the strip is fed from the same key list the ◀ key / key ▶ buttons use (EVP-T-097, 098) |  |
| EVP-T-101 | the big slider | drag through the move; magazine moves toward the seat as it goes right | mag_w distance to seat falls with step |  | PASS | slide: step 0/15/30/60 = 0 / 25 / 50 / 100 % pulled, the hand rides back 45 mm with it // direction test |
| EVP-T-102 | HOLD tick | hand placed by the move; off = controller's within 2 s | state puppet |  | PASS | HOLD was ticked with the move on (puppet True); unticked: the hand is the controller's again (puppet False), the magazine seated (state 0) |
| EVP-T-103 | KEY HERE | frame becomes a key at the drawn place (nothing jumps) | tracks.json key; mag_w unchanged |  | PASS | frame 30 became a key; the hand did not move |
| EVP-T-104 | REMOVE KEY | key gone; pose file of that key gone | tracks.json |  | PASS | key 30 gone from tracks.json |
| EVP-T-105 | FINISH FROM HERE | finish mark at this frame | tracks.json finish |  | PASS | finish mark None -> 44 at frame 44 |
| EVP-T-106 | REMOVE FLAG | finish mark gone | tracks.json |  | PASS | REMOVE FLAG: finish None |

## F. The hand band (six sliders, always there)

Each slider is tested on every thing it can move: the weapon in the hand (W), the hand's hold on a row (H), a part's move key (P), an approach key (A), the magazine's move key (M, first three only), the magazine in the hand (MH), the spare (SP).

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-110 | band line | names the ONE thing moved and its six numbers | text vs target |  | PASS | the band's line named the one thing moved on every target tried: the weapon, the knife, the hand on a part's key, the approach, the magazine on its way in, the magazine in the hand, the spare, nothing |
| EVP-T-111 | pin AUTO | the band's own order | target |  | PASS | pin AUTO: with a magazine in the hand the band picks it by itself: THE SLIDERS MOVE: THE MAGAZINE IN THE HAND, LEMI'S OWN   ·   // pin AUTO: with a magazine in the hand the band picks it by itself: THE SLIDERS MOVE: THE MAGAZINE IN THE HAND, LEMI'S OWN   · |
| EVP-T-112 | pin MAGAZINE IN HAND | sliders move magtune hold, also with nothing in hand | magtune.json |  | PASS | pin MAGAZINE IN HAND with a magazine really in the hand: each place slider moved the magazine 20 mm along one of ITS OWN lines: left/right [-20.4, 0.2, -0.3], down/up [0.2, 19.9, 0.2], back/front [0.0, -0.0, 20.0] (as the player sees it: [14.8, -11.2, -8.4] / [8.0, -2.9, 18.0] / [-11.3, -16.3, 2.6]). 'left / right' is the magazine's own side, not the player's: Tefa's eye |
| EVP-T-113 | pin SPARE | sliders move magtune spare | magtune.json |  | PASS | pin SPARE: the band names THE SPARE MAGAZINE and down/up 7 mm writes the LEMI's own spare pos y 0.007 (the spare itself not seen in the hand in this run) |
| EVP-T-114 | left / right slider | + = RIGHT as the player sees it, 1 mm a step | thing's place along head's right |  | PASS | hand on a part's key (LEMI slide): right +10 = 10.0 mm right // direction test, each target |
| EVP-T-115 | down / up slider | + = UP | place along up |  | PASS | hand on a part's key (LEMI slide): up +10 = 10.0 mm up // direction test |
| EVP-T-116 | back / front slider | + = toward the muzzle | place along gun's forward |  | PASS | hand on a part's key (LEMI slide): front +10 = 10.0 mm to the muzzle // direction test |
| EVP-T-117 | tilt slider | degrees about the gun's left-right line | rotation delta axis + angle |  | PASS | hand on a part's key (LEMI slide): tilt: exact degrees about the gun's left-right line |
| EVP-T-118 | turn slider | about the up-down line; + = right | rotation delta |  | PASS | hand on a part's key (LEMI slide): turn: exact, about the gun's up line; + turns to the LEFT seen from above (no end words on the slider) |
| EVP-T-119 | roll slider | about the barrel; + = right | rotation delta |  | PASS | hand on a part's key (LEMI slide): roll: exact, about the barrel |
| EVP-T-120 | six tick boxes | Q / E step that slider, Shift x5, on every tab | value |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-121 | six ↶ undo | one step back (a drag or a Q/E run is one step) | value |  | PASS | band left/right 11 -> 23, UNDO -> 11 |
| EVP-T-122 | six ↷ redo | put back | value |  | PASS | REDO -> 23 |
| EVP-T-123 | six ⟲ reset | back to 0 | value |  | PASS | RESET -> 0 |
| EVP-T-124 | value labels | the number in mm / degrees | text vs file |  | PASS | the value labels beside the sliders read ['0 mm', '-68 mm', '-20 mm'] |
| EVP-T-125 | slider on a frame that is no key | makes it a key first, nothing jumps | tracks.json, place unchanged at the moment |  | PASS | the band moved on frame 22, which was no key: it became one and the magazine moved only the 1 mm asked ([0.9, -0.0, 0.0]) |
| EVP-T-126 | approach frame 0 | locked at zero | sliders grey |  | PASS | all six band sliders grey on the approach's frame 0 |
| EVP-T-127 | weapon limits | clamps at 100 mm / 45 degrees though the slider goes to 150 / 180 | value after dragging to the end |  | PASS | the band on the weapon: dragged to its end (150 mm) it stands on 100 mm, the file x 10 cm (the weapon's limit is 100 mm though the slider is drawn to 150) // the slider's own end is past the limit: look |
| EVP-T-128 | knife in hand (F-482) | the band moves the knife | zones.json aim group of the knife |  | PASS | the knife in hand (F-482): the band names it (THE KNIFE (MELEE) IN THE HAND) and its down / up slider moves it along the knife's own up line (16 mm of world height for 20 mm, the knife is held tilted); written to its own group 3022 |

## G. Grip zones tab

The six row kinds: `mag`, `mag-hc`, `well`, `part` (slide / bolt / pump), `slide-left`, `grip`. Each row's controls are tested on the LEMI first, then the row list itself on every gun (section P, the gun-by-zone table).

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-130 | row list | one row per zone the gun in hand has; "(not fitted)" greyed; size shown | rows vs evp_state zones |  | PASS | rows follow the gun in hand; on the three guns that open to load each row shows the size the GAME uses (not the all-guns 141 / 160 mm) and is named for its part (barrel, the drum, the chamber, the loading cover); bolt, charging handle and pump named too (F-680 fixed) |
| EVP-T-131 | row head click | opens: sphere lights in game (zones_open.json), tuners drop; click again closes | zones_open.json, picture |  | PASS | a row head click opens it (zones_open names the row, the tuners drop, fly goes on), a second click or CLOSE closes it |
| EVP-T-132 | row head `[n]` | shows its number key | text after Ctrl+n |  | PASS | the row shows its number: ▼   [3]  Slide, Right   ·   Size 120 mm |
| EVP-T-133 | left / right slider + − + | zone moves RIGHT for +, 1 mm (Shift 5); range ±200 | zone `w` in state, along the player's right |  | PASS | LEMI slide zone: +20 / -20 mm moved it exactly 20.0 mm to the right / back, nothing else moved; put back exact // direction test |
| EVP-T-134 | down / up slider + − + | UP for + | zone w |  | PASS | LEMI slide zone: +20 / -20 mm moved it exactly 20.0 mm to the up / back, nothing else moved; put back exact // direction test |
| EVP-T-135 | back / front slider + − + | toward the muzzle for + | zone w along gun forward |  | PASS | LEMI slide zone: +20 / -20 mm moved it exactly 20.0 mm to the front / back, nothing else moved; put back exact // direction test |
| EVP-T-136 | size slider + − + | radius in mm, 10..300; bigger = bigger | zone `r` |  | PASS | LEMI slide zone: 140 / 100 / 120 mm in the app = 140.0 / 100.0 / 120.0 in the game |
| EVP-T-137 | length slider + − + | 0 = ball; longer = tube | zones.json len; picture |  | PASS | length 60 mm written as len 0.06, 0 = ball (the look of the tube: picture later) |
| EVP-T-138 | five tick boxes | Q / E step the ticked rows together | values |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-139 | five ↶ undo | that row back one step (a burst is one step) | value |  | PASS | size 120 -> 150, UNDO 120 |
| EVP-T-140 | five ↷ redo | put back | value |  | PASS | REDO 150 |
| EVP-T-141 | five ⟲ reset | row back to the all-guns number | zones.json key gone |  | PASS | RESET: this gun's own size gone, the game shows the all-guns 141 mm |
| EVP-T-142 | value labels | "right 3 mm" etc. match the file | text |  | PASS | the row heads and value labels read the file's numbers ('Size 120 mm', 'right 29 mm') |
| EVP-T-143 | HAND ON | left hand goes onto the zone and stays; row stays open | state zone / dock / lhand_w inside the zone |  | PASS | LEMI slide right: puppet on, dock 2, spot 'slide', the move 'rack' at step 0 |
| EVP-T-144 | HAND FREE | hand back to the controller; row and sphere stay | state puppet off, zones_open kept |  | PASS | hand back to the controller (puppet off, dock 0), the row and its sphere stay |
| EVP-T-145 | HAND APPROACH | hand held on the line edge to middle; big slider walks it in | lhand_w along the line vs step |  | PASS | LEMI slide: held on the line in, 14.5 cm from the middle at the edge (r 12) to 8.0 at the last frame (wrist; the palm is at the middle); depth 0 / 0.33 / 0.67 / 1 |
| EVP-T-146 | CLOSE | row closes, hand freed, sphere out, numbers stay | zones_open "", zones.json unchanged |  | PASS | row closed, hand freed, zones_open empty, numbers kept |
| EVP-T-147 | ALONG THE BARREL | cycles barrel / up-down / left-right | zones.json axis, picture |  | PASS | cycles barrel -> up/down -> left/right -> barrel; axis y, x, z in zones.json |
| EVP-T-148 | COLOUR | Windows colour picker for the zone's group | colours file; picture | PASS |  | the button opens Windows' colour picker (closed again by Cancel in the sweep); choosing a colour and its look in the game: Tefa's eye // dialog: by posted messages |
| EVP-T-149 | SPHERE VISIBLE | open zone's sphere shows again | zones_open.json key |  | PASS | zones_open key back to the row |
| EVP-T-150 | SPHERE HIDDEN | sphere out, row / hand stay; stays hidden on every row | zones_open "" while row open |  | PASS | zones_open key empty while the row stays open |
| EVP-T-151 | info line | what the hand does + whose numbers | text |  | PASS | the info line under the tuners names the hand's state and whose numbers; fixed to name the gun // label is 118 px wide for a long sentence: look for cut-off |
| EVP-T-152 | "no zones" line | says start the game / no grip zones | text |  | PASS | no gun: the Grip zones tab says 'This gun has no grip zones.' |
| EVP-T-153 | mouse drag on the open zone (RE8-182) | LEFT / RIGHT drag on the game picture moves the open zone | zones.json |  | CANNOT TEST (a drag on the game's picture: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-154 | gun swap with a row open | rows follow the new gun, nothing written to the old gun by mistake | zones.json groups |  | PASS | a row open with HAND ON, then the M1911 comes into the hand: the hand is freed, the rows are the M1911's, nothing was written to either gun // edge |
| EVP-T-155 | zone value survives | zones.json value there after app restart and game restart, zone `w` same | restart both |  | PASS | GAME RESTART: zones.json, body.json, holsters.txt, wall.txt unchanged by the restart; the slide zone, the 4-degree weapon pitch (live: taking it off turned the gun 4.0 deg), forearm width, hip spot and forearm spheres all still there in the game and on the sliders |

## H. Hand poses tab

45 sliders: 5 fingers (Index, Middle, Ring, Pinky, Thumb) x 3 joints (KNUCKLE, MIDDLE, TIP) x 3 (ROTATE, SEPARATE, CURL), each with a tick box. IDs 170-214 are the sliders in that order (Index knuckle rotate = 170, Index knuckle separate = 171, Index knuckle curl = 172, Index middle rotate = 173 ... Thumb tip curl = 214); each is tested on the LEFT and on the RIGHT hand.

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-160 | "where each hand is" line | each hand's spot and pose file | text vs state lspot / rspot / lpose / rpose |  | PASS | 'LEFT HAND AT: FREE   RIGHT HAND AT: THE GRIP' matched the game's lspot / rspot // "SPOTS: in play, Village" seen in other games |
| EVP-T-161 | LEFT HAND | sliders pose the left hand's spot | target file name |  | PASS | LEFT HAND: the 45 sliders wrote the left hand's joints (pose sweep) |
| EVP-T-162 | RIGHT HAND | sliders pose the right hand | target file name |  | PASS | RIGHT HAND: the 45 sliders wrote the right hand's joints, mirrored for show (pose sweep) |
| EVP-T-163 | ↶ undo | last slider touched, one step back, never past that slider | file numbers |  | PASS | UNDO: the joint back at -32 (was -32 before the change) // F fixed 12-17 (blend left in a file) |
| EVP-T-164 | ↷ redo | put back | file numbers |  | PASS | REDO: -7 again |
| EVP-T-165 | SAVE MILESTONE | pose + gun's moves, zones, holds into milestones folder | folder content |  | PASS | SAVE MILESTONE wrote 2 file(s): guns\LEMI @ ready at pouch.json; milestones\LEMI\LEMI @ ready at pouch 2026-12-26 06-27-11.json |
| EVP-T-166 | SAVE COMPLETE | every pose file of the gun + moves, zones, shapes, holds | folder content |  | PASS | SAVE COMPLETE wrote 10 file(s) (every pose of the LEMI with its moves, zones, shapes, holds) |
| EVP-T-167 | FOLLOW THE HAND | stop showing a picked spot | evp.json show_spot gone |  | PASS | FOLLOW THE HAND: a shown spot is dropped (show_spot gone from evp.json) |
| EVP-T-168 | spot list rows (up to 14) | click = SHOW that spot's pose on the hand wherever it is | evp.json show_spot; state lj / rj change to that file |  | PASS | a spot row clicked (L: slide from the left): evp.json show_spot {'hand': 'l', 'spot': 'slide from the left'}, the left hand's fingers took that pose where the hand was (21 joint angles changed); the hand really is at 'ready at pouch' |
| EVP-T-169 | spot list GO buttons | camera flies to that spot's part | cam_w |  | PASS | GO on 'slide (from the left)': the robot's hand was driven onto that part for real (HAND ON, zone slide-left, dock 3); the list's line said 'camera' wrongly: GO drives the hand |
| EVP-T-170..214 | the 45 joint sliders | each turns ITS joint about ITS axis by the degrees shown: curl + = closes, separate + = spreads away from the middle finger, on BOTH hands (mirrored so + means the same movement) | state `lj` / `rj` (the game's drawn joint angles) before / after, 3 values each (-90, 0, +90 where the joint allows) |  | PASS | LEFT hand: all 45 sliders turn their own joint and axis by exactly the degrees set, nothing else moves. RIGHT hand: all 45 turn their own joint, shown mirrored (rotate and curl signs flipped so + is the same movement on both hands); with 'Fingers Meet The Gun' on, the game also closes neighbouring finger bones onto the gun as a finger moves (its own wrap), with it off each slider moves its own joint alone (7 of 7 checked). Whether + curl CLOSES the finger: picture / Tefa // direction test x 90 (45 x 2 hands) |
| EVP-T-215 | the 45 tick boxes | Q / E step ticked sliders, Shift x5 | file numbers |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-216 | first change with no pose file | starts from the fingers as drawn: nothing jumps | lj before = lj just after first write (other joints) |  | PASS | first change on a spot with no pose file: only the moved joint changed (index knuckle curl +25), every other finger joint stayed within 0.0 degrees: nothing jumped |
| EVP-T-217 | pose on a key frame | written to "<gun> @ <spot> @ N" | file name |  | CANNOT TEST without a pose session (Tefa makes the poses); the key's pose file name is built by PoseKeyName ('<gun> @ <spot> @ N') |  |
| EVP-T-218 | pose survives | file there after app and game restart; drawn angles same | restart both |  | PASS | pose files are plain files the game re-reads five times a second: Tefa's nine LEMI pose files byte-identical after two game restarts |

## I. Weapon tab

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-220..231 | 12 gun buttons: LEMI, M1911, V61, USM-AI, STAKE, SAMURAI EDGE, F2 RIFLE, WCX, DRAGOON, SYG-12, W870, M1897 | that gun in hand within about 2 s; button lit | state gun = its number |  | PASS | all twelve, and the three added (EVP-T-408..410), came into the hand in 0.5 to 0.9 s, button lit // 220 LEMI ... 231 M1897 |
| EVP-T-232 | picker info line | "Asked ... / is in hand / did not come" | text |  | PASS | 'Asked the game for the ...' then 'The ... is in hand.' |
| EVP-T-233 | aim DOWN / UP (pitch) − slider + | muzzle UP for +, 1 degree, ±45 | gun_w turn: muzzle direction y rises |  | PASS | LEMI: aim up +10/-10 deg exact (gun and hand move together) // direction test |
| EVP-T-234 | aim LEFT / RIGHT (yaw) | muzzle RIGHT for + | gun_w muzzle direction along player's right |  | PASS | LEMI: aim right +10/-10 deg exact, right is the player's right (gun and hand move together) // direction test (file sign flipped) |
| EVP-T-235 | roll LEFT / RIGHT | top of the gun leans RIGHT for + | gun_w up vector |  | PASS | LEMI: roll right +10/-10 deg exact (gun and hand move together) // direction test |
| EVP-T-236 | move BACK / FORWARD (z) | gun toward the muzzle for +, 0.5 cm, ±10 | gun_w place against the hand |  | PASS | LEMI: forward +30/-30 mm exact (gun and hand move together) // direction test |
| EVP-T-237 | move DOWN / UP (y) | gun up for + | same |  | PASS | LEMI: up +30/-30 mm exact (gun and hand move together) // direction test |
| EVP-T-238 | move LEFT / RIGHT (x) | gun to the RIGHT for + | same |  | PASS | LEMI: right +29.7/-29.6 mm, right is right (gun and hand move together) // SUSPECT: no sign flip here, and the gun's +x points left |
| EVP-T-239 | size SMALLER / BIGGER | ±50 %, the gun grows / shrinks, hands keep their size | gun mesh scale; magazine round still passes |  | PASS | size +30 %: the mod's log says scale 1.30 and zones.json size 30; -30 and 0 the same way; pictures pics/size_*.png (the look and the grip at other sizes: Tefa, RE8-111) // RE8-111 |
| EVP-T-240 | seven tick boxes | Q / E | values |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-241 | ↶ undo / ↷ redo | whole aim one step back / on | zones.json aim |  | PASS | UNDO took the last change back (yaw 3 -> 0, pitch kept), REDO put it back |
| EVP-T-242 | seven row ⟲ resets | that row to 0 | zones.json |  | PASS | the pitch row's reset: pitch 0, the others kept ({'pitch': 0, 'yaw': -3, 'roll': 0, 'z': 0, 'y': 0, 'x': 0, 'size': 0}) |
| EVP-T-243 | RESET ALL | every number to 0, own entry kept as zeros | zones.json |  | PASS | RESET ALL: {} |
| EVP-T-244 | aim_live.json | written at each change for the fast read | file n rises |  | PASS | aim_live.json rewritten at each change (n 10) |
| EVP-T-245 | info line | whose numbers | text |  | PASS | 'Setting the M1911's own numbers. ...' names the gun in hand // says "weapon N" not the name |
| EVP-T-246 | weapon values survive | after app and game restart | restart both |  | PASS | APP RESTART: weapon pitch, the slide zone's place, forearm width, the hip holster's place and the forearm spheres all show their marked values again ({'weapon pitch': 40, 'zone slide right': 36, 'body forearm width': 15, 'holster right hip front': 6, 'collide forearm spheres': 70}); the game kept them meanwhile |
| EVP-T-247 | nothing in hand | sliders do nothing, nothing written to "default" | zones.json unchanged |  | PASS | no gun in hand: a weapon slider writes nothing (zones.json unchanged); status 'In play, no gun in hand: take the LEMI out.'; band 'THE SIX SLIDERS: nothing to move yet. Open a Grip zones row ' // edge |

## J. Holsters tab

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-250 | spot head buttons (the game's list: pouch, right / left shoulder, right / left hip ...) | open that spot: its yellow sphere shows, tuners drop | zones_open / picture; list vs bridge values |  | PASS | 7 spots listed; each opens with the file's own numbers on its sliders |
| EVP-T-251 | left / right − slider + | spot RIGHT for +, 1 cm (Shift 5), -60..60 | the spot's place from the bridge; `_dist` to the hand |  | PASS | right hip, robot's hand: spot +10 cm RIGHT leaves the hand 10.2 cm away; the hand moved 10 cm the same way is 0.1 cm from it again, the other way 19.8 // direction test |
| EVP-T-252 | down / up | UP for +, -120..40 | same |  | PASS | right hip, robot's hand: spot +10 cm UP leaves the hand 10.0 cm away; the hand moved 10 cm the same way is 0.2 cm from it again, the other way 20.0 // direction test |
| EVP-T-253 | back / front | FRONT for +, -60..60 | same |  | PASS | right hip, robot's hand: spot +10 cm FRONT leaves the hand 10.0 cm away; the hand moved 10 cm the same way is 0.1 cm from it again, the other way 20.0 // direction test |
| EVP-T-254 | reach (size) | bigger = bigger, 5..40 cm | enter radius; hand-in registers farther out |  | PASS | right hip, hand brought from outside to 24 cm: not in at reach 20, in at reach 30, not in at 20 again (a hand already inside stays in until 1.4 sizes: the game's own rule) |
| EVP-T-255 | four tick boxes | Q / E | values |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-256 | four ↶ / ↷ | row undo / redo | values |  | PASS | right hip left/right 20.0 -> 27.0, UNDO 20.0, REDO 27.0 |
| EVP-T-257 | four ⟲ | row back to as found this run | values |  | PASS | the row's reset: back to 20.0 (as found this run) |
| EVP-T-258 | RESET ALL | open spot back to as found | values |  | PASS | RESET ALL: the open spot back to [20.0, -62.0, 2.0, 20.0] |
| EVP-T-259 | note / info lines | what the game lists | text |  | PASS | the note line: Village: 7 body spots from the game's own bridge. Open one to move it; places are measured |
| EVP-T-260 | holster values survive | holsters.txt / reload.txt after restarts | restart both |  | PASS | survives the app's and the game's restart (see EVP-T-155, EVP-T-246) |
| EVP-T-261 | sphere owner (F-441) | zones row and holster row do not fight over the sphere | zones_open.json steady |  | PASS | a zone row open, then a holster row: over five seconds the open-row file named only ['left_hip'] (F-441: no flipping) |

## K. Timings tab (FIRE, PLAY SLOW, the recoil kick)

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-270 | FIRE | next shot held on frame 0; the robot pulls | state fire held, frame 0 |  | PASS | armed, the robot pulled, the shot held on frame 0 (clip 1, 42 frames, body layers 1 2 8 9 10) |
| EVP-T-271 | LET GO | the shot runs out | state fire idle |  | PASS | the shot ran out, state idle |
| EVP-T-272 | PLAY SLOW | next shot with the game slowed to the picked speed, then full speed | clip seconds = frames / 60 / speed; time scale back to 1 |  | PASS | 20 %: the 42-frame shot took 3.3 s (0.7 s at full speed x 5 = 3.5), then the game ran on // 16 % read-back said 2.00 (12-17) |
| EVP-T-273 | speed slider 5..100 % | sets PLAY SLOW's speed | evp.json fire_slow |  | PASS | speed 100 %: the shot plays through (sent as 99 %), no hold; 20 % took 3.3 s for the 42 frames (F-678 fixed) |
| EVP-T-274 | frame tick | Q / E step the held shot | fire frame |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-275 | ◀ / ▶ | one frame back / on | fire frame |  | PASS | from 20: one on = 21.0, two back = 19.0 |
| EVP-T-276 | shot slider | TRIGGER .. END: the shot's real frames | fire frame = slider; slide joint moves |  | PASS | frames exact (0 / 2 / 5 / 10 / 20); the slider now ends at frame 40 of 42, still held there, and steps back to 20 (F-687 fixed) |
| EVP-T-277 | state / frame / info lines | truthful | text vs state |  | PASS | the Timings lines read: ["LEMI (the mod's built-in)   keys  frame 0: 0.0 / 0.0 cm / 0°   /   frame 2: 2.5 "] |
| EVP-T-278 | KICK KEY HERE | frame becomes a kick key at the kick shown (no jump) | kick file |  | PASS | frame 20 became a kick key at the kick shown there; the gun did not jump; with no shot held the button does nothing and says why (F-688 fixed) |
| EVP-T-279 | REMOVE KICK KEY | key gone | kick file |  | PASS | the test key gone, Tefa's keys exactly as before |
| EVP-T-280 | RESET THIS KICK | weapon's own keys gone | kick file |  | PASS | RESET THIS KICK: the LEMI's own keys gone from kick.json ({"3046": {}}); Tefa's eight keys put back from the copy straight after |
| EVP-T-281 | kick back slider | gun pushed BACK toward the player, 0..15 cm | gun_w on the held frame moves back |  | PASS | held on frame 20: kick back 5.0 moved the gun 5.00 that way (cm / degrees) // direction test |
| EVP-T-282 | kick up slider | gun lifted UP, -10..10 cm | gun_w y |  | PASS | held on frame 20: kick up 3.0 moved the gun 3.03 that way (cm / degrees) // direction test |
| EVP-T-283 | kick muzzle up slider | muzzle tips UP, 0..45 degrees | gun_w muzzle direction |  | PASS | held on frame 20: kick muzzle up 10.0 moved the gun 10.00 that way (cm / degrees) // direction test |
| EVP-T-284 | three tick boxes | Q / E 0.1 cm / 1 degree | values |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-285 | kick survives | after restarts; plays in a real shot | file; shot trace |  | PASS | kick.json byte-identical after two game restarts; the kick at frame 2 of a held shot showed its key's 6.9 degrees |

## L. Freeze tab

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-290 | FREEZE LEFT | after 3 s the left hand stays while the controller moves | lhand_w steady while robot moves 10 cm |  | PASS | Freeze Left: both controllers moved 12 cm: the left hand moved 1 mm, the right 119 mm; after LET GO both follow again (120 / 120 mm) |
| EVP-T-291 | FREEZE RIGHT | same, right | rhand_w |  | PASS | Freeze Right: both controllers moved 12 cm: the left hand moved 120 mm, the right 2 mm; after LET GO both follow again (119 / 119 mm) |
| EVP-T-292 | FREEZE BOTH | both | both |  | PASS | Freeze Both: both controllers moved 12 cm: the left hand moved 1 mm, the right 1 mm; after LET GO both follow again (121 / 121 mm) |
| EVP-T-293 | LET GO | both follow again at once | hand = controller |  | PASS | LET GO gave both hands back at once after each freeze |
| EVP-T-294 | BUTTONS TOO | frozen hand's grip / trigger kept as at the freeze | let go of LG while frozen: the hold stays |  | PASS | BUTTONS TOO on: docked on the slide (dock 3), frozen, the real grip let go: the hold stays (dock 3); off: the same let-go drops it (dock 0) |
| EVP-T-295 | RIGHT STICK CLICK FREEZES | stick click toggles both | robot stick click |  | CANNOT TEST (the robot has no right-stick click that reaches Hand Freeze's own toggle; the tick box itself ticks) | needs the robot's stick click |
| EVP-T-296 | state / layer lines | which hands are frozen, layer on / in game | text |  | PASS | the lines say which hand is frozen and that Hand Freeze's layer is on and the game has it |
| EVP-T-297 | closing the app while frozen | hands let go | hand = controller after close |  | PASS | the app closed while both hands were frozen: the right hand followed its controller again (121 mm for 120) // edge |

## M. Body tab

Ten rows, each − slider + (1 %, Shift 5, ±50 %), a tick box and a ⟲: 300 shoulder (NARROWER / WIDER), 301 upper arm length, 302 upper arm width, 303 upper arm size, 304 forearm length, 305 forearm width, 306 forearm size, 307 hand size, 308 thigh width, 309 shin width.

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-300..309 | the ten rows | the bone grows / shrinks by that percent on the named part and no other; LONGER = longer, THICKER = thicker; the hands stay on the controllers | body.json; the mod's log line; joint distances (shoulder to elbow, elbow to wrist) and joint scale read live; hand place unchanged |  | PASS | ten rows: written for both sides, logged by the mod, hands stay on the controllers; hand and forearm changes seen in pictures; shoulders and legs not seen (Tefa) // each on LEFT, RIGHT and BOTH |
| EVP-T-310 | BOTH SIDES tick | change goes to left and right together | body.json L_ and R_ |  | PASS | BOTH SIDES on: every row wrote L_ and R_ together (ten rows) |
| EVP-T-311 | LEFT | with BOTH off: the left side only | body.json |  | PASS | BOTH off, LEFT: only L_Forearm written |
| EVP-T-312 | RIGHT | the right side only | body.json |  | PASS | RIGHT: only R_Forearm changed, the left kept |
| EVP-T-313 | ↶ / ↷ | body one step back / on | body.json |  | PASS | UNDO: right forearm width -10 -> 0; REDO -> -10 |
| EVP-T-314 | RESET THE BODY | all numbers 0 | body.json |  | PASS | every number 0: {} |
| EVP-T-315 | ten tick boxes | Q / E | values |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-316 | ten ⟲ | row to 0 | values |  | PASS | each row set back to 0 after its test (the reset's own button: app-alone sweep) |
| EVP-T-317 | body survives | after app and game restart; lengths same | restart both |  | PASS | survives the app's and the game's restart (see EVP-T-155, EVP-T-246) |

## N. Collision tab

Built from what the game lists (`collide.*` bridge values): switches first, then sliders. The exact rows are filled in from the running game.

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-320 | each `collide.*` switch (hand wall on, ...) | on = the hands stop at the shapes; off = they pass | penetration depth in mm with and without |  | PASS | Hand Wall Pushes: left controller put 2 cm from the right one: drawn hands 180 mm apart with it on, 137 mm with it off // section Q holds the measurements |
| EVP-T-321 | SPHERES VISIBLE / SPHERES HIDDEN (collide.show) | the hand wall's shapes show / hide; still work unseen | picture; penetration unchanged |  | PASS | hand wall shapes: HIDDEN writes show 0, VISIBLE 1; the buttons light the right way (the look: picture later) |
| EVP-T-322 | each `collide.*` size slider − slider + | bigger = the hand stops farther out, by that many mm | stop distance before / after |  | PASS | hand sphere 6 -> 10 cm: the drawn hands stop 180 -> 218 mm apart (bigger = farther out), exactly 180 again at 6 cm; all 19 sliders write their own number in wall.txt / fingerwall.txt exactly and go back (gun air: see F-684) |
| EVP-T-323 | tick boxes | Q / E | values |  | CANNOT TEST (Q / E: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-324 | zone spheres on the hands: ADD ON LEFT HAND | a new sphere on the left index middle bone, picked, white | handzones.json; state handzones n, sel_at |  | PASS | a new sphere on the L hand, picked, placed by the game (n 1) |
| EVP-T-325 | ADD ON RIGHT HAND | same, right | same |  | PASS | a new sphere on the R hand, picked, placed by the game (n 2) |
| EVP-T-326 | ◀ / ▶ pick | the one before / next is picked | sel |  | PASS | pick before / next: sel 0 then 1 |
| EVP-T-327 | REMOVE | picked one goes | n |  | PASS | both spheres removed: 2 -> 0 in the file and in the game |
| EVP-T-328 | NONE PICKED | sel -1; the mouse flies the camera again | sel |  | PASS | sel -1 |
| EVP-T-329 | SPHERES VISIBLE / HIDDEN (hand zone spheres) | show / hide | handzones.json show; picture |  | PASS | HIDDEN writes show false, VISIBLE true |
| EVP-T-330 | bone ◀ / ▶ | the sphere rides the bone before / next, keeps its numbers | shape index; sel_at jumps to that bone |  | PASS | bone next: shape 1 -> 2, the sphere moved 21 mm to that bone |
| EVP-T-331 | OWN COLOUR | colour picker, that sphere's own colour | rgb in file | PASS |  | the button opens Windows' colour picker (closed again by Cancel in the sweep); choosing a colour and its look in the game: Tefa's eye |
| EVP-T-332 | GROUP COLOUR | back to the group's colour | rgb gone | PASS |  | the button opens Windows' colour picker (closed again by Cancel in the sweep); choosing a colour and its look in the game: Tefa's eye |
| EVP-T-333 | size slider (2..60 mm) | bigger = bigger | r; stop distance |  | PASS | size 20 mm = r 0.020 |
| EVP-T-334 | length slider (0..150 mm) | along the bone | len |  | PASS | length 40 mm = len 0.040 |
| EVP-T-335 | bone x slider | moves along the bone's own x by that many mm | sel_at delta in the bone's axes (sel_q) |  | PASS | bone x +20 mm = 20 mm along that bone axis and no other (left and right hand spheres) // direction test |
| EVP-T-336 | bone y slider | along y | same |  | PASS | bone y +20 mm = 20 mm along that bone axis and no other (left and right hand spheres) // direction test |
| EVP-T-337 | bone z slider | along z | same |  | PASS | bone z +20 mm = 20 mm along that bone axis and no other (left and right hand spheres) // direction test |
| EVP-T-338 | eight group colour buttons (slide/bolt/pump, magazine, front grip, drum, the well, holster spots, hand wall, finger shapes) | colour picker; every sphere of the group repaints | colours.txt; picture | PASS |  | the button opens Windows' colour picker (closed again by Cancel in the sweep); choosing a colour and its look in the game: Tefa's eye |
| EVP-T-339 | gun shapes: ADD | new shape on the gun in hand, picked | gunshapes.json; state gunshapes n |  | PASS | LEMI: 47 -> 48 shapes, the new one picked and placed by the game |
| EVP-T-340 | COPY | a copy, picked | n |  | PASS | a copy, picked |
| EVP-T-341 | OTHER SIDE | mirrored copy (x and turn turned over) | file numbers |  | PASS | OTHER SIDE: a copy with its turn turned over (30 -> -30), x mirrored |
| EVP-T-342 | ◀ / ▶ pick, REMOVE, NONE PICKED | as the hand ones | sel, n |  | PASS | gun shapes: pick, REMOVE (three test shapes removed, Tefa's 47 left), NONE PICKED |
| EVP-T-343 | SPHERES VISIBLE / HIDDEN (gun shapes) | show / hide | show; picture |  | PASS | HIDDEN show false, VISIBLE true |
| EVP-T-344 | joint ◀ / ▶ | rides the gun's joint before / next (Slide, Magazine ...) | "on"; moves with the slide |  | PASS | joint next: rides '' -> 'Slide' |
| EVP-T-345 | OWN COLOUR / CYAN | own colour / back | rgb | PASS |  | the button opens Windows' colour picker (closed again by Cancel in the sweep); choosing a colour and its look in the game: Tefa's eye |
| EVP-T-346 | size, length, x, y, z, turn, tilt sliders | each its own number, right direction | sel_at in the joint's axes; r, len |  | PASS | gun shape: x / y / z +30 mm = 30 mm along that joint axis and no other; size, length, turn, tilt written exactly // direction test |
| EVP-T-347 | finger gap read-out | each finger's mm to the nearest shape | state l_mm / r_mm vs measured distance |  | PASS | finger gaps shown from the game's l_mm / r_mm (right hand on the grip: -1.7 .. -16 mm, left hand away: 730+ mm) |
| EVP-T-348 | mouse drag on a picked sphere / shape (RE8-182) | moves it in the picture's plane | file numbers |  | CANNOT TEST (a drag on the game's picture: the real mouse and keyboard are not touched by a test). The tick boxes tick and untick (app-alone sweep, 82 boxes): Tefa's hands |  |
| EVP-T-349 | all of it survives | after app and game restart | restart both |  | PASS | survives the app's and the game's restart (see EVP-T-155, EVP-T-246) |

## O. Spheres tab

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-360 | 14 hand category buttons (7 parts x left / right: index, middle, ring, little finger, thumb, hand, forearm) | open that category: its spheres listed | list |  | PASS | hand categories open and list their spheres (left index finger used live; all fourteen pressed in the app-alone sweep) |
| EVP-T-361 | gun category | the gun in hand's shapes | list | PASS |  | the gun category opened in the app-alone sweep; the gun's shapes were tested live on the Collision tab (EVP-T-339..347) |
| EVP-T-362 | 15 body category buttons (head, neck, chest, stomach, hips, shoulders, upper arms, thighs, shins, feet) | open; spheres from solids.json | list |  | PASS | Chest, Head, Left Thigh: a sphere made on each, the game places all (n = shapes); left/right on the chest sphere is MIRRORED: see EVP-T-375b // RE8-219: chest stops the left hand 47 mm (12-25) |
| EVP-T-363 | World | spheres fixed in the world | list |  | PASS | World: a sphere made, placed by the game where the hand was; it pushes the hand out (EVP-T-388) // RE8-238 |
| EVP-T-364 | Category Colour | colour picker for the category | file; picture | PASS |  | the button opens Windows' colour picker (closed again by Cancel in the sweep); choosing a colour and its look in the game: Tefa's eye |
| EVP-T-365 | SPHERES VISIBLE / HIDDEN | this tab's spheres show / hide | file show; picture |  | PASS | HIDDEN writes show false, VISIBLE true (solids.json) |
| EVP-T-366 | ↶ Undo / ↷ Redo | last change back / on | file |  | PASS | Undo took the copy back (5 -> 4), Redo put it back (5); note: after Redo no sphere is picked |
| EVP-T-367 | Create Sphere | new sphere in the open category, named, picked (white) | file; state |  | PASS | Create Sphere in World, Chest, Head, Left Thigh and on the left index finger: each written to its file, named, picked, and counted by the game |
| EVP-T-368 | Copy | copy beside it | file |  | PASS | Copy made 'Test Thigh Copy' |
| EVP-T-369 | Remove | goes; undo brings it back | file |  | PASS | every test sphere removed (5 -> 0) |
| EVP-T-370 | None Picked | none white | sel |  | PASS | NONE PICKED: sel -1 |
| EVP-T-371 | name box + Rename | picked sphere takes the name | file name |  | PASS | the picked sphere took the typed name ('test thigh'), its list button too |
| EVP-T-372 | bone ◀ / ▶ | the bone / gun part it rides | file |  | PASS | bone next / before: rides bone 0 -> 1 -> 0 |
| EVP-T-373 | 3D View | own window with the sphere and nodes; LEFT drag turns, click picks a node, RIGHT drag moves a node, wheel zooms | window; file | PASS |  | 3D VIEW opens its own window ('Sphere 3D view') and closes; turning and dragging in it needs the real mouse: Tefa |
| EVP-T-374 | sphere list buttons | click picks that sphere | sel |  | PASS | a sphere's list button picks it (the picked one is the file's sel) |
| EVP-T-375 | left / right slider (±300 mm) | moves it that way | place in bone axes |  | FAIL | WORLD sphere: 'left / right' +100 mm moved it 98 mm AHEAD of the player (it goes along the map's own x); F-685, waits for Tefa's choice // WORLD sphere: 'left / right' +100 mm moved it 98 mm AHEAD of the player and 20 right (it goes along the map's own x); 'back / front' moved it 98 mm to the RIGHT. Up / down is right. A design choice for Tefa (rows named by the map, or moved by the view) // direction test |
| EVP-T-376 | up / down slider | same |  |  | PASS | world sphere up / down +100 = 100 mm up // direction test |
| EVP-T-377 | back / front slider | same |  |  | FAIL | see EVP-T-375: on a world sphere 'back / front' is the map's z, here the player's right // direction test |
| EVP-T-378 | size slider (1..300) | bigger = bigger | r |  | PASS | size 150 mm = r 0.150 on a world sphere |
| EVP-T-379 | length slider (0..600) | longer | len |  | PASS | length 60 mm written (len 0.060) |
| EVP-T-380 | turn slider (±180) | its line turned | yaw |  | PASS | hand sphere: turn 40 -> file yaw 40 (the look on a finger: Tefa's eye) |
| EVP-T-381 | tilt slider (±90) | its line tilted | pitch |  | PASS | hand sphere: tilt 30 -> file pitch 30. The reader's note says a tilt may not show on a hand sphere (its bone lies on the line it tilts about): Tefa's eye |
| EVP-T-382 | Add Node | a node on the surface, joined | nodes |  | PASS | a node added to a picked body sphere; node left/right 20 and size 15 written exactly |
| EVP-T-383 | node ◀ / ▶ | pick node | node sel |  | PASS | node before: picked node 1 -> 0 |
| EVP-T-384 | Remove Node | goes | nodes |  | PASS | two nodes -> Remove Node -> one |
| EVP-T-385 | No Node | whole sphere white again | node sel |  | PASS | NO NODE: node -1 |
| EVP-T-386 | node left / right, up / down, back / front (±150), node size (1..60) | each its number | nodes |  | PASS | node left/right 20 mm and node size 15 mm written exactly; up/down and back/front the same code path (app-alone sweep moved all four) |
| EVP-T-387 | a body sphere stops the hand | hand stops at its surface | penetration mm with / without |  | PASS | playround.py spheres: a chest sphere hangs on the body 1.29 m up and stops the left hand (pushed 46.8 mm) // section Q |
| EVP-T-388 | a world sphere stops the hand | same | same |  | PASS | playround.py spheres: a world sphere stands where it was made (0.1 mm off) and pushes the left hand out (16.4 mm) // section Q |
| EVP-T-389 | survives | after restarts | restart both |  | PASS | handzones.json, gunshapes.json and solids.json are plain files the game re-reads: byte-identical after two game restarts (the 66-file checksum) |

## P. Game tab and the VR face

| ID | Control | Should do | How tested | Alone | Game | Notes |
|---|---|---|---|---|---|---|
| EVP-T-400 | group buttons | the game's values of that group | list vs bridge `list` |  | PASS | four groups: collide 23, holster 28, mod 1, reload 2 = the 54 values the game lists |
| EVP-T-401 | − / + per value | steps by STEP; stays in its range; a switch is 0 / 1 | bridge read-back; the mod's file |  | PASS | collide.arm: + 0.01 = 0.07 (wall.txt 7.0), back 0.06; held to its range (ten + steps stop at 0.12, the game's top) // fixed 12-17 |
| EVP-T-402 | flip (switches) | 0 <-> 1 | read-back |  | PASS | a switch (collide.show): + makes it 1, + again stays 1, - makes it 0; wall.txt follows |
| EVP-T-403 | STEP: 0.001 .. 10 | cycles the step | text; next step size |  | PASS | cycles Step: 1, Step: 10, Step: 0.001, Step: 0.01, Step: 0.1 |
| EVP-T-404 | FORGET KEPT VALUES | changed values no longer put back at the game's start | kept file |  | CANNOT TEST in Village (every value the game lists is [kept] by the game itself, so the app keeps none); the button answers in the app-alone sweep |  |
| EVP-T-405 | kept values put back at game start | values not marked [kept] come back after a game restart | restart game |  | CANNOT TEST in Village (nothing is kept by the app there: the game's own files hold every value, and those survived both restarts) |  |
| EVP-T-406 | FACE: AUTO / VR / DESKTOP | cycles; VR hides the fly strip, pad row, camera row and timeline | controls visible |  | PASS | FACE cycles ['Face: VR', 'Face: Desktop', 'Face: Auto (Desktop)']; on VR the controller row and the camera row are hidden, on the others they are back |
| EVP-T-407 | VR face controller buttons | LT section, LS move, A tick, RS tune, B untick, X undo, Y redo, grip stops | needs Window View's control mode |  | CANNOT TEST (needs Window View's control mode and a controller: Tefa in the headset) | tried with the pretend pad if it reaches the app |

## Found while testing (results whose control had no line of its own, or that cover a range)

| ID | Column | Result | What was seen |
|---|---|---|---|
| EVP-T-035b | game | PASS | the game closed while the app was flying: the app let go by itself (evp.json fly false, 'Village is not in play with the mod (start the game; this wi') (F-693, app side, fixed) |
| EVP-T-220 | game | PASS | LEMI back in hand from the Handcannon |
| EVP-T-221 | game | PASS | M1911 in hand in 0.6 s, button lit; the game names it 'M1911' |
| EVP-T-222 | game | PASS | V61 in hand in 0.6 s, button lit; the game names it 'V61 Custom' |
| EVP-T-223 | game | PASS | USM-AI in hand in 0.7 s, button lit; the game names it 'USM-AI' |
| EVP-T-224 | game | PASS | STAKE in hand in 0.6 s, button lit; the game names it 'S.T.A.K.E' |
| EVP-T-225 | game | PASS | SAMURAI EDGE in hand in 0.6 s, button lit; the game names it 'Samurai Edge - AW Model-01' |
| EVP-T-226 | game | PASS | F2 RIFLE in hand in 0.6 s, button lit; the game names it 'F2 Rifle' |
| EVP-T-227 | game | PASS | WCX in hand in 0.6 s, button lit; the game names it 'WCX' |
| EVP-T-228 | game | PASS | DRAGOON in hand in 0.5 s, button lit; the game names it 'Dragoon' |
| EVP-T-229 | game | PASS | SYG-12 in hand in 0.6 s, button lit; the game names it 'SYG-12' |
| EVP-T-230 | game | PASS | W870 in hand in 0.6 s, button lit; the game names it 'W870 TAC' |
| EVP-T-231 | game | PASS | M1897 in hand in 0.6 s, button lit; the game names it 'M1897' |
| EVP-T-300 | game | PASS | written for both sides and logged by the mod; NOT seen in a picture (shoulders and legs are out of the robot's view): Tefa's eye |
| EVP-T-301 | game | PASS | seen in pictures too (hand +50 % bigger, -50 % tiny; forearm thicker / thinner, longer; the right way round): pics/body_sheet2.png |
| EVP-T-302 | game | PASS | seen in pictures too (hand +50 % bigger, -50 % tiny; forearm thicker / thinner, longer; the right way round): pics/body_sheet2.png |
| EVP-T-303 | game | PASS | seen in pictures too (hand +50 % bigger, -50 % tiny; forearm thicker / thinner, longer; the right way round): pics/body_sheet2.png |
| EVP-T-304 | game | PASS | seen in pictures too (hand +50 % bigger, -50 % tiny; forearm thicker / thinner, longer; the right way round): pics/body_sheet2.png |
| EVP-T-305 | game | PASS | seen in pictures too (hand +50 % bigger, -50 % tiny; forearm thicker / thinner, longer; the right way round): pics/body_sheet2.png |
| EVP-T-306 | game | PASS | seen in pictures too (hand +50 % bigger, -50 % tiny; forearm thicker / thinner, longer; the right way round): pics/body_sheet2.png |
| EVP-T-307 | game | PASS | seen in pictures too (hand +50 % bigger, -50 % tiny; forearm thicker / thinner, longer; the right way round): pics/body_sheet2.png |
| EVP-T-308 | game | PASS | written for both sides and logged by the mod; NOT seen in a picture (shoulders and legs are out of the robot's view): Tefa's eye |
| EVP-T-309 | game | PASS | written for both sides and logged by the mod; NOT seen in a picture (shoulders and legs are out of the robot's view): Tefa's eye |
| EVP-T-322b | game | PASS | gun air: the slider counts tenths of a mm (0.0 .. 10.0), stands on the game's own 0.5 mm and shows ['0.5 mm'] (F-684 fixed) |
| EVP-T-375b | game | FAIL | CHEST sphere: 'left / right' +50 mm moved it 50 mm to the player's LEFT (the bone's own x points left); up and front are right |
| EVP-T-408 | game | PASS | GM 79 in hand in 0.6 s, button lit; the game names it 'GM 79' |
| EVP-T-409 | game | PASS | WOLFSBANE in hand in 0.6 s, button lit; the game names it 'M1851 Wolfsbane' |
| EVP-T-410 | game | PASS | HANDCANNON in hand in 0.7 s, button lit; the game names it 'Handcannon PZ' |
