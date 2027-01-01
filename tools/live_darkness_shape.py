"""live_darkness_shape.py <work folder> <The Darkness build folder> -- THE DARKNESS RUNNING, the REAL window: a zone's nodes and
its grip animation zone made in the window reach the port's own link, and the port says so back (step E, 2027-01-01; DRK-039).

The Darkness must be in a level on the pretend headset with a gun in the right hand (the game repo's dk_place.py ... --keep,
then dk_evp_gun.py 1 40), on a port build that took the shape maths in (b156 on: it says each row's "at"), and nobody else
using Enhanced VR Presence on it.

What it does, through the window's test hook only (tools/evptest.py: no real mouse, no real key, nothing brought forward):
opens the slide's row, ADD NODE twice, SHAPE: ANIMATION ZONE + ADD NODE, and reads the game's state file and the window's own
words and picture after each; then removes the nodes again. The same steps as live_village_shape.py.

The build folder's zones.json is COPIED AWAY FIRST and PUT BACK at the end whatever happened, and the hashes of every small
file in the link's folder before and after are compared and printed. The window's own files go to the work folder (--setups),
never to Documents. Read this header; do not run it with --help."""
import hashlib, json, os, shutil, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evptest as T
import half_test as H

APP = os.path.join(HERE, "..", "dist", "EnhancedVRPresence.exe")
ROW = "part"                                       # the slide's row: The Darkness keeps the row's own name in zones.json
# what the game part and the window rewrite all the time by themselves
LIVE = ("evp.json", "evp_state.json", "zones_state.json", "zones_open.json", "solids_world.txt")


def hashes(data):
    out = {}
    for n in os.listdir(data):
        p = os.path.join(data, n)
        if os.path.isfile(p) and os.path.getsize(p) < 4_000_000 and n not in LIVE and not n.endswith((".log", ".new", ".tmp")):
            try: out[n] = hashlib.sha256(open(p, "rb").read()).hexdigest()[:12]
            except OSError: pass
    return out


def main():
    if len(sys.argv) < 3: print(__doc__); return 2
    work, game = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    data = os.path.join(game, "reframework", "data", "grip_zones")
    os.makedirs(work, exist_ok=True)
    s = H.state(data)
    if not s or not s.get("gun") or s.get("game") != "the-darkness": print("needs The Darkness in a level with a gun in hand (its state file says gun %s)" % (s or {}).get("gun")); return 2
    try: H.zone(s, ROW)
    except StopIteration: print("the gun in hand has no slide row"); return 2
    if "at" not in H.zone(s, ROW): print("this port build says nothing about its rows' shapes (no \"at\"): older than b156"); return 2
    gun = str(s["gun"])
    zones = os.path.join(data, "zones.json")
    keep = os.path.join(work, "zones.json.before")
    shutil.copy2(zones, keep)
    before = hashes(data)
    check = H.check
    app = T.App(os.path.join(work, "hook"))
    def press(words): app.click(T.one(app.dump(), kind="button", text=words)); time.sleep(0.6)
    def slide(): return json.load(open(zones, encoding="utf-8")).get(gun, {}).get(ROW, {})
    try:
        app.start(os.path.abspath(APP), game=game, setups=work)
        time.sleep(3.0)
        app.tab(0); time.sleep(0.6)
        texts = " | ".join(c["text"] for c in app.dump() if c["shown"])
        check("The Darkness" in texts, "the window knows the game is The Darkness", texts[:160])
        rows = [c for c in app.dump() if c["shown"] and c["kind"] == "button" and "slide" in c["text"].lower() and "size" in c["text"].lower()]   # the row's button: "Slide . Size 89 mm"
        if not rows: raise LookupError("no row button named 'slide' among: " + " | ".join(c["text"] for c in app.dump() if c["shown"] and c["kind"] == "button")[:400])
        app.click(rows[0]); time.sleep(1.0)
        p = H.picture(app)
        check(p is not None and p["shape"] == "grip" and p["made"] == "no", "The Darkness, live: the open slide row has its shape's picture (a plain sphere so far)", p and p["tag"])
        press("Add Node"); press("Add Node")
        s = H.until(data, lambda s: H.zone(s, ROW)["nodes"] == 2, wait=6)
        row = slide()
        check(s is not None and H.zone(s, ROW)["nodes"] == 2 and len(row.get("nodes", [])) == 2 and row.get("links") == [[0, 1]],
              "ADD NODE twice in the window: zones.json has two linked nodes for this gun's slide, and the port says it took both", row.get("nodes"))
        check("the game has it" in H.node_words(app), "the node row says the game has it", H.node_words(app)[:200])
        p = H.picture(app)
        check(p is not None and p["nodes"] == "2" and p["links"] == "1" and p["made"] == "yes", "the picture drew the two nodes and their link", p and p["tag"])
        press("Shape: Grip Zone"); press("Add Node")
        s = H.until(data, lambda s: H.zone(s, ROW)["anim"], wait=6)
        row = slide()
        check(s is not None and H.zone(s, ROW)["anim"] and len(row.get("anim", [])) == 1 and "the game has it" in H.node_words(app),
              "SHAPE: ANIMATION ZONE + ADD NODE: the row gets its grip animation zone, and the port says it has it", row.get("anim"))
        p = H.picture(app)
        z = H.zone(s, ROW) if s else {}
        check(p is not None and p["shape"] == "anim" and p["anim"] == "yes" and z.get("onpart") is True,
              "the picture shows the animation zone as the worked shape, set about the slide's own place (the port says the row rides its part)", (p and p["tag"], z.get("at")))
        press("Remove Node"); press("Shape: Animation Zone"); press("Node \u25b6"); press("Remove Node"); press("Remove Node")
        s = H.until(data, lambda s: H.zone(s, ROW)["nodes"] == 1 and not H.zone(s, ROW)["anim"], wait=6)
        check(s is not None and "nodes" not in slide() and "anim" not in slide(), "every node removed again in the window: the port is back on the plain sphere", slide())
        press("Close")
    except LookupError as e:
        check(False, "a control of the window was found", e)
    finally:
        try: app.stop()
        except Exception as e: print("      (the window's close: %s)" % e)
        time.sleep(1.0)
        shutil.copy2(keep, zones)
        after = hashes(data)
        changed = sorted(n for n in set(before) | set(after) if before.get(n) != after.get(n))
        print("zones.json put back as it was (%s). Other files of the link's folder that differ from before: %s" % (after.get("zones.json"), ", ".join(changed) or "none"))
    print("\n%d PASS, %d FAIL" % (sum(H.results), len(H.results) - sum(H.results)))
    return 0 if all(H.results) else 1


if __name__ == "__main__":
    sys.exit(main())
