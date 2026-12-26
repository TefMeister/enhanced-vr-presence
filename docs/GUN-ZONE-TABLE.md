# Every gun, every grip zone: woken at its edge, docked, its job done, let go

Robot run 2026-12-26, Village b317, pretend headset, robot hands, `visceral-re8-vr` `tools/sim/zoneround.py` (the palm walked in from
6 cm outside each zone in 1 cm steps, the game's own distance read at every step). `[verified-live 2026-12-26, simulator, n=1 each]`

**Edge** = the zone woke within 1.5 cm of its edge. **Dock** = LG took the part. **Job** = the weapon's function at that zone really
worked (a rack with a round owed, the pump after a shot, the magazine out and in by the robot's own hand, a shell in, the drum / barrel /
cover). **Let go** = LG up frees the hand.

| Gun | Zone | Edge | Dock | Job | Let go |
|---|---|---|---|---|---|
| LEMI | magazine | PASS, hand wall OFF only | PASS, hand wall OFF only | PASS, hand wall OFF only | PASS, hand wall OFF only |
| LEMI | the well (magazine or round goes in) | PASS, hand wall OFF only | - | PASS, hand wall OFF only | - |
| LEMI | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| LEMI | slide, from the left | PASS | PASS | PASS | PASS |
| M1911 | magazine | PASS, hand wall OFF only | PASS, hand wall OFF only | PASS, hand wall OFF only | PASS, hand wall OFF only |
| M1911 | the well (magazine or round goes in) | PASS, hand wall OFF only | - | PASS, hand wall OFF only | - |
| M1911 | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| M1911 | slide, from the left | PASS, hand wall OFF only | PASS, hand wall OFF only | PASS, hand wall OFF only | PASS, hand wall OFF only |
| V61 | magazine | PASS | PASS | PASS | PASS |
| V61 | the well (magazine or round goes in) | PASS | - | PASS | - |
| V61 | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| V61 | slide, from the left | PASS | PASS | PASS | PASS |
| USM-AI | magazine | PASS | PASS | PASS | PASS |
| USM-AI | the well (magazine or round goes in) | PASS | - | PASS | - |
| USM-AI | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| USM-AI | slide, from the left | PASS | PASS | PASS | PASS |
| STAKE | magazine | PASS | PASS | PASS | PASS |
| STAKE | the well (magazine or round goes in) | PASS | - | PASS | - |
| STAKE | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| STAKE | slide, from the left | PASS | PASS | PASS | PASS |
| Samurai | magazine | PASS | PASS | PASS | PASS |
| Samurai | the well (magazine or round goes in) | PASS | - | PASS | - |
| Samurai | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| Samurai | slide, from the left | PASS | PASS | PASS | PASS |
| F2 | magazine | PASS | PASS | PASS | PASS |
| F2 | the well (magazine or round goes in) | PASS | - | PASS | - |
| F2 | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| F2 | front grip / pump | PASS | PASS | PASS | PASS (let go; 'ready' lingered) |
| WCX | magazine | PASS | PASS | PASS | PASS |
| WCX | the well (magazine or round goes in) | PASS | - | PASS | - |
| WCX | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| WCX | front grip / pump | PASS | PASS | PASS | PASS (let go; 'ready' lingered) |
| Dragoon | magazine | PASS | PASS | PASS | PASS |
| Dragoon | the well (magazine or round goes in) | PASS | - | PASS | - |
| Dragoon | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| Dragoon | front grip / pump | PASS | PASS | PASS | PASS (let go; 'ready' lingered) |
| SYG-12 | magazine | PASS | PASS | PASS | PASS |
| SYG-12 | the well (magazine or round goes in) | PASS | - | PASS | - |
| SYG-12 | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| SYG-12 | front grip / pump | PASS | PASS | PASS | PASS |
| W870 | front grip / pump | PASS | PASS | PASS | PASS (let go; 'ready' lingered) |
| W870 | shell port | PASS | - | PASS | - |
| M1897 | front grip / pump | PASS | PASS | PASS | PASS |
| M1897 | shell port | PASS | - | PASS | - |
| GM79 | slide / bolt / handle / barrel / drum | PASS | PASS | SKIP | PASS |
| GM79 | front grip / pump | PASS | PASS | SKIP | PASS |
| GM79 | the well (magazine or round goes in) | SKIP | - | - | - |
| GM79 | opening, loading, shutting (breechround) | - | - | PASS (13 checks) | - |
| Wolfsbane | slide / bolt / handle / barrel / drum | PASS | PASS | PASS | PASS |
| Wolfsbane | the well (magazine or round goes in) | SKIP | - | - | - |
| Wolfsbane | opening, loading, shutting (breechround) | - | - | PASS (9 checks) | - |
| Handcannon | slide / bolt / handle / barrel / drum | PASS | PASS | SKIP | PASS |
| Handcannon | opening, loading, shutting (breechround) | - | - | PASS (9 checks) | - |

## What is behind every line that is not a plain PASS

- **LEMI, magazine, edge:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: woke at hand_cm 4.5, r_cm 4.6 (0.1 cm inside its edge), the step before 5.0; woke first on the way: nothing; f
- **LEMI, magazine, dock:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: dock 4 (want 4), zones_state spot 4, lspot 'ready at magazine', log: leftgrip: LG took the mag of the LEMI (th
- **LEMI, magazine, function:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: B: released (1); out (2) after 10 cm down; end state 0 (want 0); log:  / reload: ri3046_Inventory magazine: re
- **LEMI, magazine, letgo:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: dock 0 after LG up, log: leftgrip: the left hand let go of the mag (LG let go); back outside lspot 'free'
- **M1911, magazine, edge:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: woke at hand_cm 10.3, r_cm 10.9 (0.6 cm inside its edge), the step before 10.9; woke first on the way: nothing
- **M1911, magazine, dock:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: dock 4 (want 4), zones_state spot 4, lspot 'magazine', log: leftgrip: LG took the mag of the M1911 (NEW: the h
- **M1911, magazine, function:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: B: released (1); out (2) after 8 cm down; end state 0 (want 0); log: reload: ri3040_Inventory magazine: releas
- **M1911, magazine, letgo:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: dock 0 after LG up, log: leftgrip: the left hand let go of the mag (LG let go); back outside lspot 'free'
- **M1911, slide, from the left, edge:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: woke at hand_cm 10.9, r_cm 10.9 (0.0 cm inside its edge), the step before 11.5; woke first on the way: nothing
- **M1911, slide, from the left, dock:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: dock 3 (want 3), zones_state spot 3, lspot 'slide from the left', log: leftgrip: LG took the slide-left of the
- **M1911, slide, from the left, function:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: rack due before True (kept 7), pulled to 1.00 by 'rack-left' move, due after False, part p 0.00; log: partmove
- **M1911, slide, from the left, letgo:** with the hand wall on the palm is pushed off before the zone's edge (F-691); wall off: dock 0 after LG up, log: leftgrip: the left hand let go of the slide-left (LG let go); back outside lspot 'fre
- **F2, front grip / pump, letgo:** dock 0 and the log's let-go line; the hand's spot still read 'ready at front grip' at the start point (W870 read 'free' on a second run): a lag, not a hold
- **WCX, front grip / pump, letgo:** dock 0 and the log's let-go line; the hand's spot still read 'ready at front grip' at the start point (W870 read 'free' on a second run): a lag, not a hold
- **Dragoon, the well (magazine or round goes in), edge:** the magazine went in exactly at the well's edge by its own place (16.0 / 9.0 cm); the script's last reading was taken after it had gone in
- **Dragoon, front grip / pump, letgo:** dock 0 and the log's let-go line; the hand's spot still read 'ready at front grip' at the start point (W870 read 'free' on a second run): a lag, not a hold
- **SYG-12, the well (magazine or round goes in), edge:** the magazine went in exactly at the well's edge by its own place (16.0 / 9.0 cm); the script's last reading was taken after it had gone in
- **W870, front grip / pump, letgo:** dock 0 and the log's let-go line; the hand's spot still read 'ready at front grip' at the start point (W870 read 'free' on a second run): a lag, not a hold
- **GM79, slide / bolt / handle / barrel / drum, function:** nothing of its own here: see the 'breech' lines
- **GM79, front grip / pump, function:** nothing of its own here: see the 'breech' lines
- **GM79, the well (magazine or round goes in), edge:** no hand walk here: the round (GM 79) or the right hand (Wolfsbane) is what it measures; breechround's own checks below work it
- **Wolfsbane, the well (magazine or round goes in), edge:** no hand walk here: the round (GM 79) or the right hand (Wolfsbane) is what it measures; breechround's own checks below work it
- **Handcannon, slide / bolt / handle / barrel / drum, function:** nothing of its own here: see the 'breech' lines
- **W870, shell port, edge:** the mod's log: the shell slides in at 4.8 cm (W870) / 5.0 cm (M1897) of the port, reach 5.0
- **M1897, shell port, edge:** the mod's log: the shell slides in at 4.8 cm (W870) / 5.0 cm (M1897) of the port, reach 5.0

## The hand wall against the zones (F-691)

The LEMI's magazine zone and the M1911's magazine and left slide zones did not wake with the hand wall ON: the palm was pushed
off 0.1 to 1.3 cm outside the zone's edge (the zone sits close to the right hand, inside the wall's 6 cm hand sphere). With the
wall OFF they wake at the edge, dock and work, the magazine out and in by the robot's own hand included. The other four
pistols carry the M1911's zone numbers and passed with the wall on, so it is a matter of millimetres and of the way in.
In the headset a real hand comes in from other sides; whether Tefa ever feels it is his to say.

## Not covered

- The big magazine (`mag-hc`) on every magazine gun: listed, not fitted in this save; nothing fits a custom magazine by script.
- The Rocket Pistol, the knife and the throwables have no zones. The Mercenaries / Shadows of Rose copies of the guns were not run.
- GM 79 chamber and Wolfsbane cover: their edge is not walked by a hand (a round, or the right hand, is what they measure); their jobs pass (breechround).
