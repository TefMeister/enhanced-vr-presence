# Collision, measured: what stops the hands and the gun today (Village b317, 2026-12-26)

Robot run on the pretend headset, `visceral-re8-vr` `tools/sim/worldround.py` (it asks the game's own physics where the
world's surfaces are, then walks a hand or the gun's muzzle from 15 cm outside to 15 cm inside in 1 cm steps and reads where
the DRAWN hand really is) and `playround.py spheres`. `[measured 2026-12-26, simulator, n=1 each]`

## In one line

**Nothing of the game's own world stops a hand or a gun today**: walls, the door, the porch railing: both hands and the
muzzle go the full 15 cm in, hand wall on or off. What does stop a hand: the other arm (the hand wall), spheres placed on
the body and spheres placed in the world by hand. Hands at world walls (RE8-229) is still to be built.

## The world, four places

| Place | Surface | Left hand | Right hand | Gun's muzzle | Hand wall off |
|---|---|---|---|---|---|
| 1. Typewriter house, at the desk | wall (the house's shell) | 150 mm in: passes | 150 mm in: passes | 150 mm in: passes | the same |
| 2. Typewriter house, by the door | wall | 158 mm: passes | 150 mm: passes | 150 mm: passes | the same |
| 2. | the wooden door | held back 82 mm short, **by the right arm** (the hand wall), not by the door | 151 mm: passes | 151 mm: passes | left hand 152 mm: passes |
| 3. Porch (outdoors) | floor only in reach | not reached | not reached | not reached | - |
| 4. Porch railing (outdoors) | the rail's face, 0.5 m ahead | 150 mm: passes | 150 mm: passes | 150 mm: passes | not run |
| 4. | the rail's top, 0.9 m high (a flat top like a sill or a table) | 150 mm down: passes | 150 mm: passes | 150 mm: passes | not run |

- "Passes" = the drawn hand followed the robot's controller one for one all the way to the test's end (15 cm inside).
- **The floor could not be tested**: standing, the robot's drawn hand stops about 43 cm above it (the arm's reach), so it
  never got there. That is not the floor stopping it.
- Tables and window sills: the desk in the house does not answer the physics question the script asks (only the
  building's shell and the door do), so no table top was found indoors; the railing's top stands in for a flat top.
- The gun has no collision shape of its own in the game on any layer tried; "the gun" here is its muzzle point.

## What does stop a hand

| What | Switch | Measured |
|---|---|---|
| The hand wall (a hand against the other hand and forearm) | Collision tab: HAND WALL PUSHES | left controller put 2 cm from the right one: the drawn hands stay 180 mm apart with it on, 137 mm with it off |
| ... its size | hand sphere slider | 6 -> 10 cm: 180 -> 218 mm apart; exactly 180 again at 6 cm |
| A sphere on the body (Spheres tab, chest) | made by hand | hangs on the body 1.29 m up; the left hand is pushed out 46.8 mm |
| A sphere in the world (Spheres tab, World) | made by hand | stays where it was made (0.1 mm off); the left hand is pushed out 16.4 mm |
| The gun's shapes against the fingers | FINGERS MEET THE GUN | the right hand's fingers sit 1.3 to 16 mm into the LEMI's shapes on the grip (the game closes them on it); with it off each finger joint moves alone |

Limits read in the mod's code (not measured here): body and world spheres stop only the two hand balls (not fingers,
forearms or the gun); a hand more than 20 cm inside one is not pushed at all; only the LEMI and the M1897 have gun shapes.

## Two features that fight (F-691)

With the hand wall on, the left palm coming up from below or in from the gun's left is pushed away just before it reaches a
grip zone that sits close to the right hand: the LEMI's magazine zone (stalls at 4.7 cm, the zone's edge is 4.6), the
M1911's magazine (12.2, edge 10.9) and its left slide zone (11.1, edge 10.9). With the hand wall off all three wake at
their edge, dock and work. See `GUN-ZONE-TABLE.md`.
