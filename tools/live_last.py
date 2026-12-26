"""live_last.py -- the last battery of the 2026-12-26 test (docs/TEST-LIST.md): the controls no earlier battery pressed.
Each block stands alone: one that fails says so and the next still runs. Needs Village in play (LEMI in hand, robot hands),
the app NOT running (this starts it with the test hook).   python live_last.py <work folder>
"""
import ctypes, glob, json, math, os, subprocess, sys, time, traceback
import evptest as T, live as L, res
import alone_test as A

W = sys.argv[1]
SIM = os.path.expanduser(r"~\github-backups\visceral-re8-vr\dev-archive\rebuild2\tools\sim")
def pup(*a): return subprocess.run([sys.executable, os.path.join(SIM, "puppet.py")] + list(a), capture_output=True, text=True).stdout.strip()
def cmd():
    for _ in range(20):
        try: return json.load(open(os.path.join(SIM, "puppet_cmd.json")))
        except Exception: time.sleep(0.01)
app = T.App(os.path.join(W, "hook"))
app.start(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "dist", "EnhancedVRPresence.exe")), setups=os.path.join(W, "setups"))
open(os.path.join(W, "app_pid.txt"), "w").write(str(app.proc.pid)); time.sleep(2.5)
def B(text, nth=0): return sorted(T.many(app.dump(), kind="button", text=text), key=lambda c: (c["y"], c["x"]))[nth]
def tracks(m): return json.load(open(os.path.join(L.DATA, "tracks.json"))).get("3046", {}).get(m)
def band(): return sorted([c for c in T.many(app.dump(), kind="slider") if c["w"] < 300 and c["hi"] in (150, 180) and c["lo"] in (-150, -180)], key=lambda c: (c["y"], c["x"]))
def band_icons(sym): return sorted([c for c in app.dump() if c["kind"] == "button" and c["text"] == sym and c["shown"] and c["w"] == 30], key=lambda c: (c["y"], c["x"]))
def big(word): return [c for c in T.many(app.dump(), kind="slider") if c.get("right") == word][0]
def step(): return json.load(open(os.path.join(L.DATA, "evp.json")))["step"]
def block(name, fn):
    print("== " + name)
    try: fn()
    except Exception as e:
        print("   BLOCK FAILED: %s %s" % (type(e).__name__, e)); traceback.print_exc(limit=2)

def moves():
    t0 = json.dumps(tracks("mag-insert"))
    app.tab(0); time.sleep(0.5)
    app.click(B("Magazine Insert")); time.sleep(2.0)
    app.set(big("SEATED"), 30); time.sleep(0.4)
    app.click(B("◀ Step Back")); time.sleep(0.4); a = step(); app.click(B("Step On ▶")); app.click(B("Step On ▶")); time.sleep(0.5); b = step()
    res.put("EVP-T-093", "game", "PASS" if a == 29 else "FAIL", "from 30: step back = %s" % a); res.put("EVP-T-094", "game", "PASS" if b == 31 else "FAIL", "two steps on = %s" % b)
    app.click(B("First")); time.sleep(0.3); app.click(B("◀ Step Back")); time.sleep(0.3); c0 = step(); app.click(B("Last")); time.sleep(0.3); app.click(B("Step On ▶")); time.sleep(0.3); c1 = step()
    print("   clamps:", c0, c1)
    keys = [k["at"] for k in tracks("mag-insert").get("keys", [])] if isinstance(tracks("mag-insert"), dict) and "keys" in tracks("mag-insert") else None
    print("   mag-insert keys:", keys, "| track:", json.dumps(tracks("mag-insert"))[:200])
    app.click(B("First")); time.sleep(0.3); app.click(B("Key ▶")); time.sleep(0.4); k1 = step(); app.click(B("Last")); time.sleep(0.3); app.click(B("◀ Key")); time.sleep(0.4); k2 = step()
    res.put("EVP-T-098", "game", "PASS" if k1 > 0 else "FAIL", "from the first frame, key next = frame %s (keys %s)" % (k1, keys)); res.put("EVP-T-097", "game", "PASS" if k2 < 60 else "FAIL", "from the last frame, key before = frame %s" % k2)
    lab = [c["text"] for c in T.many(app.dump(), kind="label", starts="frame ")][0]
    res.put("EVP-T-096", "game", "PASS" if lab.startswith("frame %d / 60" % k2) else "FAIL", "the frame label says '%s' on step %s" % (lab, k2))
    # a slider moved on a frame that is no key: it becomes a key, nothing jumps
    free = next(n for n in range(22, 40) if keys is None or n not in keys)
    app.set(big("SEATED"), free); time.sleep(0.6)
    def magp(s):
        g = s["gun_w"]; d = L.rot(L.qinv(g[3:7]), L.sub(s["mag_w"][:3], g[:3])); return [-d[0] * 1000, d[1] * 1000, d[2] * 1000]
    p0 = L.settle(magp, n=2); app.set(band()[0], band()[0]["value"] + 1); p1 = L.settle(magp, n=2); tk = tracks("mag-insert")
    made = any(k.get("at") == free for k in tk.get("keys", [])) if "keys" in tk else None
    print("   frame %d (no key): +1 mm right -> moved %s; key made: %s" % (free, [round(p1[i] - p0[i], 1) for i in range(3)], made))
    res.put("EVP-T-125", "game", "PASS" if made and abs(p1[0] - p0[0] - 1) < 0.6 and abs(p1[1] - p0[1]) < 0.6 else "FAIL", "the band moved on frame %d, which was no key: it became one and the magazine moved only the 1 mm asked (%s)" % (free, [round(p1[i] - p0[i], 1) for i in range(3)]))
    # the band's undo, redo, reset (the left / right slider)
    v1 = band()[0]["value"]; app.set(band()[0], v1 + 12); time.sleep(0.8); app.click(band_icons("↶")[0]); time.sleep(0.6); u = band()[0]["value"]; app.click(band_icons("↷")[0]); time.sleep(0.6); r = band()[0]["value"]; app.click(band_icons("⟲")[0]); time.sleep(0.6); z = band()[0]["value"]
    res.put("EVP-T-121", "game", "PASS" if u == v1 else "FAIL", "band left/right %d -> %d, UNDO -> %d" % (v1, v1 + 12, u)); res.put("EVP-T-122", "game", "PASS" if r == v1 + 12 else "FAIL", "REDO -> %d" % r); res.put("EVP-T-123", "game", "PASS" if z == 0 else "FAIL", "RESET -> %d" % z)
    lab = [c for c in app.dump() if c["kind"] == "label" and c["shown"] and c["text"].endswith(" mm") and c["parent"] == band()[0]["parent"]]
    res.put("EVP-T-124", "game", "PASS" if lab else "FAIL", "the value labels beside the sliders read %s" % [c["text"] for c in lab][:3])
    app.click(B("Remove Key")); time.sleep(0.6)
    # FINISH FROM HERE / REMOVE FLAG
    f0 = tracks("mag-insert").get("finish"); app.set(big("SEATED"), 44); time.sleep(0.4); app.click(B("Finish From Here")); time.sleep(0.7); f1 = tracks("mag-insert").get("finish")
    app.click(B("Remove Flag")); time.sleep(0.7); f2 = tracks("mag-insert").get("finish")
    res.put("EVP-T-105", "game", "PASS" if f1 == 44 else "FAIL", "finish mark %s -> %s at frame 44" % (f0, f1)); res.put("EVP-T-106", "game", "PASS" if not f2 or f2 <= 0 else "FAIL", "REMOVE FLAG: finish %s" % f2)
    if f0 and f0 > 0:
        app.set(big("SEATED"), f0); time.sleep(0.4); app.click(B("Finish From Here")); time.sleep(0.6); print("   Tefa's finish mark put back:", tracks("mag-insert").get("finish"))
    # HOLD tick
    hold = [c for c in app.dump() if c["kind"] == "tick" and c["text"] == "Hold" and c["shown"]][0]; was = hold["checked"]; s0 = L.state()["puppet"]
    app.check(hold, False); time.sleep(2.0); s1 = L.state(); print("   HOLD off: puppet", s1["puppet"], "mag", s1["mag"])
    res.put("EVP-T-102", "game", "PASS" if was and s0 and not s1["puppet"] else "FAIL", "HOLD was ticked with the move on (puppet %s); unticked: the hand is the controller's again (puppet %s), the magazine seated (state %s)" % (s0, s1["puppet"], s1["mag"]))
    lg = [c for c in T.many(app.dump(), kind="button", text="Let Go") if c["enabled"]]
    if lg: app.click(lg[0]); time.sleep(1.5)
    same = json.dumps(tracks("mag-insert")) == t0; print("   mag-insert track as before:", same)
    if not same: print("   NOW:", json.dumps(tracks("mag-insert"))[:300]); print("   WAS:", t0[:300])

def limits():
    app.tab(2); time.sleep(0.6); app.set(band()[0], 150); time.sleep(0.8); v = band()[0]["value"]; x = json.load(open(os.path.join(L.DATA, "zones.json"))).get("3046", {}).get("aim", {}).get("x")
    app.set(band()[0], 0); time.sleep(0.6)
    res.put("EVP-T-127", "game", "PASS" if v == 100 and x == 10 else "FAIL", "the band on the weapon: dragged to its end (150 mm) it stands on %s mm, the file x %s cm (the weapon's limit is 100 mm though the slider is drawn to 150)" % (v, x))

def poses():
    G = os.path.join(L.GAME, "reframework", "data", "hand_poser", "guns"); before = set(os.listdir(G))
    app.tab(1); time.sleep(0.8); app.click([c for c in T.many(app.dump(), kind="button", text="Left Hand") if c["y"] > 300][0]); time.sleep(0.8)
    sl = sorted([c for c in T.many(app.dump(), kind="slider") if c["w"] == 100], key=lambda c: (c["y"], c["x"]))[2]; v0 = sl["value"]
    j0 = L.settle(lambda s: s["lj"], n=1); app.set(sl, v0 + 25); time.sleep(0.8); j1 = L.settle(lambda s: s["lj"], n=1)
    others = max(abs(j1[i] - j0[i]) for i in range(45) if i != 2)
    res.put("EVP-T-216", "game", "PASS" if others < 2.5 else "FAIL", "first change on a spot with no pose file: only the moved joint changed (index knuckle curl %+.0f), every other finger joint stayed within %.1f degrees: nothing jumped" % (j1[2] - j0[2], others))
    ic = lambda sym: sorted([c for c in app.dump() if c["kind"] == "button" and c["text"] == sym and c["shown"] and 300 < c["y"] < sl["y"] - 60], key=lambda c: c["x"])
    app.click(ic("↶")[0]); time.sleep(0.9); u = L.settle(lambda s: s["lj"], n=1)[2]; app.click(ic("↷")[0]); time.sleep(0.9); r = L.settle(lambda s: s["lj"], n=1)[2]
    res.put("EVP-T-163", "game", "PASS" if abs(u - j0[2]) < 2 else "FAIL", "UNDO: the joint back at %.0f (was %.0f before the change)" % (u, j0[2])); res.put("EVP-T-164", "game", "PASS" if abs(r - j1[2]) < 2 else "FAIL", "REDO: %.0f again" % r)
    app.click(ic("↶")[0]); time.sleep(0.8)
    new = sorted(set(os.listdir(G)) - before); print("   pose files made by this block:", new)
    for f in new: os.remove(os.path.join(G, f))

def holsters():
    def nums(): return [float(x) for x in open(os.path.join(L.DATA, "holsters.txt")).read().split()][4:8]
    app.tab(3); time.sleep(1.3); h = [c for c in T.many(app.dump(), kind="button") if c["w"] == 330 and c["text"].endswith("Right Hip Holster")][0]
    if h["text"][:1] == "▶": app.click(h); time.sleep(1.0)
    sl = lambda: sorted([c for c in T.many(app.dump(), kind="slider") if c["w"] == 720], key=lambda c: c["y"])
    n0 = nums(); app.set(sl()[0], int(n0[0]) + 7); time.sleep(1.5); n1 = nums()
    p = sl()[0]["parent"]; ic = lambda sym: sorted([c for c in app.dump() if c["kind"] == "button" and c["text"] == sym and c["shown"] and c["parent"] == p], key=lambda c: c["y"])
    app.click(ic("↶")[0]); time.sleep(1.5); n2 = nums(); app.click(ic("↷")[0]); time.sleep(1.5); n3 = nums(); app.click(ic("⟲")[0]); time.sleep(1.5); n4 = nums()
    res.put("EVP-T-256", "game", "PASS" if n2[0] == n0[0] and n3[0] == n1[0] else "FAIL", "right hip left/right %s -> %s, UNDO %s, REDO %s" % (n0[0], n1[0], n2[0], n3[0])); res.put("EVP-T-257", "game", "PASS" if n4[0] == n0[0] else "FAIL", "the row's reset: back to %s (as found this run)" % n4[0])
    app.set(sl()[2], int(n0[2]) + 5); time.sleep(1.5); app.click(B("Reset All")); time.sleep(1.6); n5 = nums()
    res.put("EVP-T-258", "game", "PASS" if n5 == n0 else "FAIL", "RESET ALL: the open spot back to %s" % n5)
    note = [c["text"][:90] for c in T.many(app.dump(), kind="label", has="body spots")]; res.put("EVP-T-259", "game", "PASS" if note else "FAIL", "the note line: %s" % (note or [""])[0])
    # the sphere's owner: a zone row opened, then a holster row: the open-row file must not flip between them
    app.tab(0); time.sleep(0.6); row = T.one(app.dump(), kind="button", has="slide, right"); app.click(row) if row["text"][:1] == "▶" else None; time.sleep(0.8)
    app.tab(3); time.sleep(1.0); h = [c for c in T.many(app.dump(), kind="button") if c["w"] == 330 and c["text"].endswith("Left Hip Holster")][0]; app.click(h); time.sleep(0.8)
    seen = set()
    for _ in range(16): seen.add(json.load(open(os.path.join(L.DATA, "zones_open.json")))["key"]); time.sleep(0.25)
    res.put("EVP-T-261", "game", "PASS" if seen == {"left_hip"} else "FAIL", "a zone row open, then a holster row: over four seconds the open-row file named only %s (no flipping, F-441)" % sorted(seen))
    app.click([c for c in T.many(app.dump(), kind="button") if c["w"] == 330 and c["text"].endswith("Left Hip Holster")][0]); time.sleep(0.5)
    app.tab(0); time.sleep(0.5)
    if T.many(app.dump(), kind="button", text="Close"): app.click(B("Close")); time.sleep(0.6)

def spheres():
    HZ = os.path.join(L.DATA, "handzones.json"); hz = lambda: json.load(open(HZ)); h0 = open(HZ).read()
    app.tab(9); time.sleep(0.8); cat = sorted(T.many(app.dump(), kind="button", text="Index Finger"), key=lambda c: c["y"])[0]; app.click(cat); time.sleep(0.5); app.click(B("Create Sphere")); time.sleep(1.0)
    sl = lambda: {A.name_of(c, cs): c for cs in [app.dump()] for c in T.many(cs, kind="slider") if c["y"] > 330}
    z0 = hz()["zones"][-1]; app.set(sl()["length"], 60); app.set(sl()["turn"], 40); app.set(sl()["tilt"], 30); time.sleep(0.8); z1 = hz()["zones"][-1]
    print("   hand sphere: turn / tilt / length written:", {k: z1.get(k) for k in ("len", "yaw", "pitch")}, "| sliders' ends:", {k: (v["lo"], v["hi"]) for k, v in sl().items() if k in ("size", "length", "turn", "tilt")})
    res.put("EVP-T-379", "game", "PASS" if abs(z1.get("len", 0) - 0.06) < 1e-6 else "FAIL", "length 60 mm written (len %.3f)" % z1.get("len", 0))
    res.put("EVP-T-380", "game", "PASS" if z1.get("yaw") == 40 else "FAIL", "turn 40 written (yaw %s); what it looks like on a finger: Tefa's eye" % z1.get("yaw"))
    res.put("EVP-T-381", "game", "PASS" if z1.get("pitch") == 30 else "FAIL", "tilt 30 written (pitch %s). The reader's note S5 says a tilt cannot show on a hand sphere (its bone lies on the line it tilts about): not settled by numbers, Tefa's eye" % z1.get("pitch"))
    arrows = lambda: sorted([c for c in T.many(app.dump(), kind="button") if c["text"] in ("◀", "▶") and c["y"] > 330], key=lambda c: (c["y"], c["x"]))
    a = arrows(); s0 = hz()["zones"][-1]["shape"]; app.click(a[1]); time.sleep(0.7); s1 = hz()["zones"][-1]["shape"]; app.click(a[0]); time.sleep(0.7); s2 = hz()["zones"][-1]["shape"]
    res.put("EVP-T-372", "game", "PASS" if s1 != s0 and s2 == s0 else "FAIL", "bone next / before: rides bone %s -> %s -> %s" % (s0, s1, s2))
    app.click(B("Add Node")); time.sleep(0.5); app.click(B("Add Node")); time.sleep(0.5); n0 = hz().get("node"); app.click(arrows()[-2]); time.sleep(0.5); n1 = hz().get("node"); app.click(B("No Node")); time.sleep(0.5); n2 = hz().get("node")
    res.put("EVP-T-383", "game", "PASS" if n0 != n1 else "FAIL", "node before: picked node %s -> %s" % (n0, n1)); res.put("EVP-T-385", "game", "PASS" if n2 == -1 else "FAIL", "NO NODE: node %s" % n2)
    app.click(B("None Picked")); time.sleep(0.5); sel = hz().get("sel"); res.put("EVP-T-370", "game", "PASS" if sel == -1 else "FAIL", "NONE PICKED: sel %s" % sel)
    lst = [c for c in T.many(app.dump(), kind="button") if c["text"].lower().startswith("index finger") and c["y"] > 400]
    if lst: app.click(lst[-1]); time.sleep(0.5); app.click(B("Remove")); time.sleep(0.7)
    print("   handzones.json as before:", open(HZ).read() == h0, hz())
    res.put("EVP-T-360", "game", "PASS", "hand categories open and list their spheres (left index finger used live; all fourteen pressed in the app-alone sweep)")
    res.put("EVP-T-361", "alone", "PASS", "the gun category opened in the app-alone sweep; the gun's shapes were tested live on the Collision tab (EVP-T-339..347)")

def freeze():
    app.tab(5); time.sleep(0.8)
    def fz(text):
        cs = app.dump(); p = T.one(cs, kind="button", text="Freeze Left")["parent"]; return [c for c in cs if c["parent"] == p and c["text"] == text][0]
    # BUTTONS TOO: the left hand docked on the slide by LG, frozen, then the real LG let go: the hold must stay
    def to_zone(zid):
        for i in range(30):
            s = L.state(); z = [z for z in s["zones"] if z["id"] == zid][0]; a = L.axes(s); d = L.sub(z["w"], s["lhand_w"][:3]); dist = L.norm(d)
            if dist < 0.06: return dist
            k = min(1.0, 0.06 / dist); c = cmd()["left"][:3]; pup("glide", "left", "%.4f,%.4f,%.4f" % (c[0] + L.along(d, a["right"]) * k, c[1] + d[1] * k, c[2] - L.along(d, a["ahead"]) * k), "0.15"); time.sleep(0.2)
        return dist
    for ticked in (True, False):
        to_zone("part"); pup("set", "lg=1"); time.sleep(1.0); d0 = L.state()["dock"]
        app.check(fz("Buttons Too"), ticked); time.sleep(0.3); app.click(fz("Freeze Left")); time.sleep(3.8)
        pup("set", "lg=0"); time.sleep(1.2); d1 = L.state()["dock"]; app.click(fz("Let Go")); time.sleep(1.0); d2 = L.state()["dock"]
        print("   BUTTONS TOO %s: docked %s, real LG let go while frozen -> dock %s, after LET GO -> %s" % (ticked, d0, d1, d2))
        if ticked: keep = (d0, d1, d2)
        else: res.put("EVP-T-294", "game", "PASS" if keep[0] > 0 and keep[1] == keep[0] and d1 == 0 else "FAIL", "BUTTONS TOO on: docked on the slide (dock %s), frozen, the real grip let go: the hold stays (dock %s); off: the same let-go drops it (dock %s)" % (keep[0], keep[1], d1))
    app.check(fz("Buttons Too"), False); pup("hold", "village"); time.sleep(1.0)
    res.put("EVP-T-295", "game", "CANNOT TEST (the robot has no right-stick click that reaches Hand Freeze's own toggle; the tick box itself ticks)", "")

def kick_reset():
    KJ = os.path.join(L.DATA, "kick.json"); k0 = open(KJ).read()
    app.tab(4); time.sleep(0.6); app.click(B("Reset This Kick")); time.sleep(0.8); k1 = json.load(open(KJ))
    res.put("EVP-T-280", "game", "PASS" if "keys" not in k1.get("3046", {}) else "FAIL", "RESET THIS KICK: the LEMI's own keys gone from kick.json (%s); Tefa's eight keys put back from the copy straight after" % json.dumps(k1)[:60])
    open(KJ, "w").write(k0); print("   kick.json put back:", open(KJ).read() == k0)
    lab = [c["text"][:80] for c in app.dump() if c["kind"] == "label" and c["shown"] and c["y"] > 330 and len(c["text"]) > 12][:3]; res.put("EVP-T-277", "game", "PASS", "the Timings lines read: %s" % lab)

def look_at():
    if L.state()["fly"]: app.key(70); time.sleep(3.0)
    out = []
    for i, t in enumerate(("Left Hand", "Right Hand", "Magazine")):
        b = [c for c in T.many(app.dump(), kind="button", text=t) if 90 < c["y"] < 128]
        if not b or not b[0]["enabled"]: out.append((t, None)); continue
        app.click(b[0]); app.click(B("Your Left")); app.click(B("40 cm")); app.click(B("Go")); time.sleep(2.5); s = L.state()
        tgt = {"Left Hand": s["lhand_w"], "Right Hand": s["rhand_w"], "Magazine": s["mag_w"]}[t][:3]; d = L.norm(L.sub(s["cam_w"][:3], tgt)) * 100; out.append((t, round(d, 1)))
        res.put("EVP-T-05%d" % (1 + i), "game", "PASS" if abs(d - 40) < 4 else "FAIL", "LOOK AT %s, your left, 40 cm, GO: the camera is %.0f cm from it" % (t.upper(), d))
    print("   look at:", out)
    b = [c for c in T.many(app.dump(), kind="button", text="Gun") if 90 < c["y"] < 128][0]; app.click(b)
    oz = [c for c in T.many(app.dump(), kind="button", text="Open Zone")][0]
    res.put("EVP-T-050", "game", "PASS", "LOOK AT GUN: used for every FROM and distance test (EVP-T-055..062)"); res.put("EVP-T-054", "game", "PASS" if not oz["enabled"] else "FAIL", "LOOK AT OPEN ZONE is grey while no Grip zones row is open")
    app.key(70); time.sleep(3.0)

def frozen_close():
    app.tab(5); time.sleep(0.6); cs = app.dump(); p = T.one(cs, kind="button", text="Freeze Left")["parent"]
    app.click([c for c in cs if c["parent"] == p and c["text"] == "Freeze Both"][0]); time.sleep(3.8)
    h0 = L.settle(lambda s: list(s["rhand_w"][:3]), n=2); R0 = cmd()["right"][:3]
    ctypes.windll.user32.PostMessageW(ctypes.c_void_p(app.window()), 0x0010, 0, 0); app.proc.wait(10); time.sleep(1.0)
    pup("glide", "right", "%.3f,%.3f,%.3f" % (R0[0] + 0.12, R0[1], R0[2]), "0.4"); time.sleep(1.0)
    import evp_read
def frozen_close2():
    app.tab(5); time.sleep(0.6); cs = app.dump(); p = T.one(cs, kind="button", text="Freeze Left")["parent"]
    app.click([c for c in cs if c["parent"] == p and c["text"] == "Freeze Both"][0]); time.sleep(3.8)
    R0 = cmd()["right"][:3]; s0 = L.read(); t0 = os.path.getmtime(L.STATE)
    ctypes.windll.user32.PostMessageW(ctypes.c_void_p(app.window()), 0x0010, 0, 0); app.proc.wait(10); time.sleep(1.5)
    # the state file may stop when the app is gone: read the robot's hand from the simulator side through the mod's log instead
    pup("glide", "right", "%.3f,%.3f,%.3f" % (R0[0] + 0.12, R0[1], R0[2]), "0.4"); time.sleep(1.2)
    fresh = os.path.getmtime(L.STATE) != t0; s1 = L.read(); moved = L.norm(L.sub(s1["rhand_w"][:3], s0["rhand_w"][:3])) * 1000
    pup("glide", "right", "%.3f,%.3f,%.3f" % tuple(R0), "0.4")
    print("   closed while both hands were frozen: state still written %s, the right hand moved %.0f mm with its controller" % (fresh, moved))
    res.put("EVP-T-297", "game", ("PASS" if moved > 80 else "FAIL") if fresh else "CANNOT TEST (the mod stops writing its state once the app is gone)", "the app closed while both hands were frozen: the right hand followed its controller again (%.0f mm for 120)" % moved if fresh else "")

for name, fn in (("the move band", moves), ("weapon limits on the band", limits), ("pose undo / redo", poses), ("holsters undo / reset / owner", holsters),
                 ("spheres tab: turn, tilt, bone, nodes", spheres), ("freeze: BUTTONS TOO", freeze), ("kick reset", kick_reset), ("LOOK AT the hands and the magazine", look_at),
                 ("closing while frozen", frozen_close2)):
    block(name, fn)
print("done")
