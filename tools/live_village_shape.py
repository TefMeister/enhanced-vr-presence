"""live_village_shape.py <work folder> -- VILLAGE RUNNING, the REAL window: a zone's nodes and its grip animation zone made in the
window reach Village's own plugin, and the plugin says so back (step D, 2027-01-01; RE8-370, RE8-369).

Village must be in play with the LEMI in hand (its own robot start: the game repo's tools/sim/robot_boot_slot.sh church-lemi), on a
plugin build that took the shape maths in (it says each row's "at"), and nobody using Enhanced VR Presence on it (stop the
game repo's `evp.py run` keeper first: the window speaks evp.json itself).

What it does, through the window's test hook only (tools/evptest.py: no real mouse, no real key, nothing brought forward):
opens the slide's row, ADD NODE twice, SHAPE: ANIMATION ZONE + ADD NODE, and reads the game's state file and the window's own
words and picture after each; then removes the nodes again.

The game's zones.json is Tefa's tuned file: it is COPIED AWAY FIRST and PUT BACK at the end whatever happened, and the hashes
of every small file in the game's data folder before and after are compared and printed. The window's own files go to the work
folder (--setups), never to Documents. Read this header; do not run it with --help."""
import hashlib, json, os, shutil, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evptest as T
import half_test as H

GAME = r"C:\Steam\steamapps\common\Resident Evil Village BIOHAZARD VILLAGE"
DATA = os.path.join(GAME, "reframework", "data", "visceral_re8")
APP = os.path.join(HERE, "..", "dist", "EnhancedVRPresence.exe")
GUN = "3046"                                       # the LEMI
# what the game part and the window rewrite all the time by themselves
LIVE = ("evp.json", "evp_state.json", "zones_state.json", "zones_open.json", "INSTALLED.txt")


def hashes():
    out = {}
    for n in os.listdir(DATA):
        p = os.path.join(DATA, n)
        if os.path.isfile(p) and os.path.getsize(p) < 4_000_000 and n not in LIVE and not n.endswith((".log", ".new", ".tmp")):
            try: out[n] = hashlib.sha256(open(p, "rb").read()).hexdigest()[:12]
            except OSError: pass
    return out


def main():
    if len(sys.argv) < 2: print(__doc__); return 2
    work = os.path.abspath(sys.argv[1])
    os.makedirs(work, exist_ok=True)
    s = H.state(DATA)
    if not s or s.get("gun") != 3046 or not s.get("hands"): print("needs Village in play with the LEMI in hand (its state file says gun %s)" % (s or {}).get("gun")); return 2
    if "at" not in (H.zone(s, "part") or {}): print("this Village plugin says nothing about its rows' shapes (no \"at\"): an older build"); return 2
    zones = os.path.join(DATA, "zones.json")
    keep = os.path.join(work, "zones.json.before")
    shutil.copy2(zones, keep)
    before = hashes()
    check = H.check
    app = T.App(os.path.join(work, "hook"))
    def press(words): app.click(T.one(app.dump(), kind="button", text=words)); time.sleep(0.6)
    def slide(): return json.load(open(zones, encoding="utf-8")).get(GUN, {}).get("slide", {})
    try:
        app.start(os.path.abspath(APP), game=GAME, setups=work)
        time.sleep(3.0)
        app.tab(0); time.sleep(0.6)
        texts = " | ".join(c["text"] for c in app.dump() if c["shown"])
        check("LEMI" in texts, "the window names the gun Village holds", texts[:160])
        app.click(T.one(app.dump(), kind="button", has="slide, right")); time.sleep(1.0)
        p = H.picture(app)
        check(p is not None and p["shape"] == "grip" and p["made"] == "no", "Village, live: the open slide row has its shape's picture (a plain sphere so far)", p and p["tag"])
        press("Add Node"); press("Add Node")
        s = H.until(DATA, lambda s: H.zone(s, "part")["nodes"] == 2, wait=6)
        row = slide()
        check(s is not None and H.zone(s, "part")["nodes"] == 2 and len(row.get("nodes", [])) == 2 and row.get("links") == [[0, 1]],
              "ADD NODE twice in the window: zones.json has two linked nodes for the LEMI's slide, and Village's plugin says it took both", row.get("nodes"))
        check("the game has it" in H.node_words(app), "the node row says the game has it", H.node_words(app)[:200])
        p = H.picture(app)
        check(p is not None and p["nodes"] == "2" and p["links"] == "1" and p["made"] == "yes", "the picture drew the two nodes and their link", p and p["tag"])
        press("Shape: Grip Zone"); press("Add Node")
        s = H.until(DATA, lambda s: H.zone(s, "part")["anim"], wait=6)
        row = slide()
        check(s is not None and H.zone(s, "part")["anim"] and len(row.get("anim", [])) == 1 and "the game has it" in H.node_words(app),
              "SHAPE: ANIMATION ZONE + ADD NODE: the row gets its grip animation zone, and Village's plugin says it has it", row.get("anim"))
        p = H.picture(app)
        z = H.zone(s, "part") if s else {}
        check(p is not None and p["shape"] == "anim" and p["anim"] == "yes" and z.get("onpart") is True,
              "the picture shows the animation zone as the worked shape, set about the slide's joint (the plugin says the row rides its part)", (p and p["tag"], z.get("at")))
        press("Remove Node"); press("Shape: Animation Zone"); press("Node \u25b6"); press("Remove Node"); press("Remove Node")
        s = H.until(DATA, lambda s: H.zone(s, "part")["nodes"] == 1 and not H.zone(s, "part")["anim"], wait=6)
        check(s is not None and "nodes" not in slide() and "anim" not in slide(), "every node removed again in the window: the plugin is back on the plain sphere", slide())
        press("Close")
    except LookupError as e:
        check(False, "a control of the window was found", e)
    finally:
        try: app.stop()
        except Exception as e: print("      (the window's close: %s)" % e)
        time.sleep(1.0)
        shutil.copy2(keep, zones)
        after = hashes()
        changed = sorted(n for n in set(before) | set(after) if before.get(n) != after.get(n))
        print("zones.json put back as it was (%s). Other files of the game's data folder that differ from before: %s" % (after.get("zones.json"), ", ".join(changed) or "none"))
    print("\n%d PASS, %d FAIL" % (sum(H.results), len(H.results) - sum(H.results)))
    return 0 if all(H.results) else 1


if __name__ == "__main__":
    sys.exit(main())
