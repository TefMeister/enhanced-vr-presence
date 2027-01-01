"""lift_collision.py -- how the shared half's body, spheres and solids code was LIFTED from The Darkness's port (2027-01-01, step F).

    python lift_collision.py <the-darkness-vr repo> [--check]

Reads the port's tested files (dev-archive/port-project/src/vr_body_logic.*, vr_spheres_logic.*, fingermath.h and their
tests) and writes gamehalf/evp_half_fingermath.h, evp_half_body.h, evp_half_spheres.h and the two test files. Nothing
is retyped: only the json reader, the names and what ties a sum to the port (its view buffer, its gun's place in the
hand) change, and every change is a replacement that must be found exactly once, so a port file that moved on stops the
lift instead of slipping through. --check writes nothing and says whether the files in gamehalf/ are what a lift gives now.
"""
import os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "gamehalf")
FUNC = re.compile(r"^(bool|float|int|void|Factors|Frame|fm::V|std::string|std::vector<Kept>|const char\*) ([\w:]+)\(", re.M)


def read(p):
    with open(p, "rb") as f: return f.read().decode("utf-8").replace("\r\n", "\n")


class Text:
    def __init__(self, s, name): self.s, self.name = "\n" + s, name       # a line break first, so the first line is found like any other
    def out(self): return self.s.lstrip("\n")
    def rep(self, a, b, n=1):
        if self.s.count(a) != n: raise SystemExit("%s: expected %d of %r, found %d" % (self.name, n, a[:70], self.s.count(a)))
        self.s = self.s.replace(a, b)
    def cut(self, first, last):
        """from the line that starts with `first` through the next line that is exactly `last`"""
        i = self.s.find("\n" + first)
        if i < 0: raise SystemExit("%s: no line starts with %r" % (self.name, first))
        j = self.s.find("\n" + last + "\n", i + 1)
        if j < 0: raise SystemExit("%s: no %r after %r" % (self.name, last, first))
        self.s = self.s[:i] + self.s[j + len(last) + 1:]
    def cut_lines(self, first, count):
        i = self.s.find("\n" + first)
        if i < 0: raise SystemExit("%s: no line starts with %r" % (self.name, first))
        j = i
        for _ in range(count): j = self.s.find("\n", j + 1)
        self.s = self.s[:i] + self.s[j:]
    def inline(self): self.s = FUNC.sub(lambda m: "inline " + m.group(0), self.s)


# A Windows plugin has these words as macros (Silent Hill 2's, 2027-01-01: the half did not build with variables named so).
# The headers a game takes in get them renamed, in the code only: comments and texts in quotes stay as they are.
MACRO_WORDS = {"out": "res", "in": "inp", "near": "nearby", "far": "faroff", "small": "smallish"}
def no_macro_words(text, name):
    for new in MACRO_WORDS.values():
        if re.search(r"\b%s\b" % new, text): raise SystemExit("%s: already has a word %r" % (name, new))
    lines = []
    for line in text.split("\n"):
        done, i, quote = "", 0, False
        code = ""
        while i < len(line):
            ch = line[i]
            if quote:
                done += ch
                if ch == "\\" and i + 1 < len(line): done += line[i + 1]; i += 1
                elif ch == '"': quote = False
            elif ch == '"' :
                done += re.sub(r"\b(%s)\b" % "|".join(MACRO_WORDS), lambda m: MACRO_WORDS[m.group(1)], code) + ch; code = ""; quote = True
            elif line.startswith("//", i):
                break
            else: code += ch
            i += 1
        done += re.sub(r"\b(%s)\b" % "|".join(MACRO_WORDS), lambda m: MACRO_WORDS[m.group(1)], code) + line[i:]
        lines.append(done)
    return "\n".join(lines)


def body(src):
    h = Text(read(os.path.join(src, "vr_body_logic.h")), "vr_body_logic.h")
    c = Text(read(os.path.join(src, "vr_body_logic.cpp")), "vr_body_logic.cpp")
    h.rep("#pragma once\n\n#include <string>\n\nnamespace dklimbs {\n", "#pragma once\n\n#include <cmath>\n#include <cstring>\n#include <string>\n\n#include \"evp_half_files.h\"\n\nnamespace evph {\nnamespace limbs {\n")
    h.rep("bool Parse(const std::string& text, Body* out);\n", "bool Parse(const std::string& text, Body* out);\n// ... the same from a file's root already read (the half reads every file once)\nbool From(const Node& root, Body* out);\n")
    h.rep("\n}  // namespace dklimbs\n", "\n")
    c.cut_lines("// The Darkness VR: Enhanced VR Presence's Body tab on the port, the rules (2026-12-28, DRK-039). See vr_body_logic.h.", 8)
    c.rep("namespace dklimbs {\n\nnamespace {\n", "// ---- the sums (vr_body_logic.cpp) ----\n\nnamespace detail {\n")
    c.rep("}  // namespace\n\nbool Parse", "}  // namespace detail\nusing namespace detail;\n\nbool Parse")
    c.rep("float Pct(const dkjson::Val& o, const char* key) {\n  const float v = dkjson::Num(o, key, 0.0f);", "float Pct(const Node& o, const char* key) {\n  const float v = static_cast<float>(o.Number(key, 0.0));")
    c.rep("bool Parse(const std::string& text, Body* out) {\n  dkjson::Val v;\n  if (!dkjson::Parse(text, &v) || v.kind != dkjson::Val::OBJ) return false;\n  Body b;\n  const dkjson::Val* joints = v.get(\"joints\");",
          "bool Parse(const std::string& text, Body* out) {\n  const auto root = evph::Parse(text);\n  return root != nullptr && From(*root, out);\n}\n\nbool From(const Node& v, Body* out) {\n  Body b;\n  const Node* joints = v.Kid(\"joints\");")
    c.rep("const dkjson::Val* j = joints != nullptr ? joints->get(name.c_str()) : nullptr;\n      if (j == nullptr || j->kind != dkjson::Val::OBJ) continue;", "const Node* j = joints != nullptr ? joints->Kid(name) : nullptr;\n      if (j == nullptr || j->kind != Node::Obj) continue;")
    c.rep("}  // namespace dklimbs\n", "}  // namespace limbs\n}  // namespace evph\n")
    if "dkjson" in c.s or "dkjson" in h.s: raise SystemExit("body: the port's json reader is still named")
    c.inline()
    top = ("// evp_half_body.h -- the Body tab's file (body.json) and its sums, for every game: each part's length, width and size in\n"
           "// percent, what each number does to a limb's bones, and what an arm solve has to be told first.\n//\n"
           "// LIFTED, not rewritten, from The Darkness's port (the-darkness-vr dev-archive/port-project/src/vr_body_logic.*, 2026-12-28,\n"
           "// DRK-039, run on the pretend headset there) by tools/lift_collision.py; only the json reader and the namespace changed. Its\n"
           "// tests came with it (evp_half_body_test.cpp). What follows is the port's own text: \"the port\", \"Jackie\" and \"vr_body.cpp\"\n"
           "// are The Darkness's; a game on the half does the same two steps from its own bones (docs/SHARED-HALF.md, section 6).\n//\n")
    return top + no_macro_words(h.out() + "\n" + c.out(), "the lifted header")


def fingermath(src):
    t = Text(read(os.path.join(src, "fingermath.h")), "fingermath.h")
    t.rep("namespace vr8::fingermath {\n", "namespace evph {\nnamespace fm {\n")
    t.rep("} // namespace vr8::fingermath\n", "}  // namespace fm\n}  // namespace evph\n")
    top = ("// evp_half_fingermath.h -- each finger bone as its own shape: a hand's 17 tubes, the gaps between two arms, the added\n"
           "// zone spheres' room on an arm. Village's fingermath.h (visceral-re8-vr, RE8-164), as The Darkness's port carries it\n"
           "// (the-darkness-vr dev-archive/port-project/src/fingermath.h), LIFTED whole by tools/lift_collision.py: only the\n"
           "// namespace changed (evph::fm). evp_half_spheres.h places the app's spheres with these shapes.\n//\n")
    return top + no_macro_words(t.out(), "fingermath.h")


def spheres(src):
    h = Text(read(os.path.join(src, "vr_spheres_logic.h")), "vr_spheres_logic.h")
    c = Text(read(os.path.join(src, "vr_spheres_logic.cpp")), "vr_spheres_logic.cpp")
    h.rep("#include \"fingermath.h\"\n\nnamespace dkspheres {\n\nnamespace fm = vr8::fingermath;\n", "#include <cmath>\n#include <cstdio>\n\n#include \"evp_half_files.h\"\n#include \"evp_half_fingermath.h\"\n\nnamespace evph {\nnamespace spheres {\n")
    # what ties a sum to the port stays behind: its view buffer's rows (world <-> room) and its gun's place in the hand
    h.cut_lines("// A world point (metres) as a ROOM point (OpenXR local, metres): the inverse of the sum the hands are placed with", 7)
    h.cut_lines("// The gun in the hand: the right controller the hand was placed from (its point and its axes as rows right, back, up; world", 9)
    h.cut_lines("// a room point (metres) in the world (metres): WorldToRoom backwards, the hands' own sum", 4)
    h.rep("\n}  // namespace dkspheres\n", "\n")
    c.cut_lines("// The Darkness VR: the app's zone spheres on the port's bones, the rules (2026-12-28, DRK-039). See vr_spheres_logic.h.", 8)
    c.rep("namespace dkspheres {\n\nnamespace {\n", "// ---- the sums (vr_spheres_logic.cpp) ----\n\nnamespace detail {\n")
    c.rep("using dkjson::Num;\nusing dkjson::Val;\n", "using Val = evph::Node;   // (a sphere's own Node is another thing here)\nfloat Num(const Val& o, const char* key, float or_) { return static_cast<float>(o.Number(key, or_)); }\n")
    c.cut("void QuatToRot(const float q[4], float m[3][3]) {", "}")
    c.cut_lines("fm::V Row(const float rows[16], int r) {", 1)
    c.rep("}  // namespace\n\nbool ParseHandZones", "}  // namespace detail\nusing namespace detail;\n\nbool ParseHandZones")
    c.rep("void Shape(const Val& z, float len_max", "void ShapeOf(const Val& z, float len_max")
    c.rep("      Shape(z, kLenMax, 0.01f, kRMax, &h);", "      ShapeOf(z, kLenMax, 0.01f, kRMax, &h);")
    c.rep("        Shape(z, kGunLenMax, 0.01f, kGunRMax, &s.z);", "        ShapeOf(z, kGunLenMax, 0.01f, kGunRMax, &s.z);")
    c.rep("      Shape(z, kSolidLenMax, 0.03f, kSolidRMax, &s.z, kSolidRMin);", "      ShapeOf(z, kSolidLenMax, 0.03f, kSolidRMax, &s.z, kSolidRMin);")
    # each file's reader in two: from a text (the port's own, its tests use it), and from a root already read (the half reads a file once)
    for name, kind in (("HandZones", "HandFile"), ("GunShapes", "GunFile"), ("Solids", "SolidFile")):
        c.rep("bool Parse%s(const std::string& text, %s* out) {\n  Val v;\n  if (!dkjson::Parse(text, &v) || v.kind != Val::OBJ) return false;\n" % (name, kind),
              "bool Parse%s(const std::string& text, %s* out) {\n  const auto root = evph::Parse(text);\n  return root != nullptr && %sFrom(*root, out);\n}\n\nbool %sFrom(const evph::Node& v, %s* out) {\n" % (name, kind, name, name, kind))
        h.rep("bool Parse%s(const std::string& text, %s* out);\n" % (name, kind), "bool Parse%s(const std::string& text, %s* out);\nbool %sFrom(const evph::Node& root, %s* out);   // ... from a root already read\n" % (name, kind, name, kind))
    c.rep("    for (const Val& n : nl->arr) {\n", "    for (const auto& np : nl->list) {\n      const Val& n = *np;\n")
    c.rep("    for (const Val& z : list->arr) {\n", "    for (const auto& zp : list->list) {\n      const Val& z = *zp;\n", 2)
    c.rep("    for (const auto& [name, list] : guns->obj) {\n", "    for (const auto& kv : guns->kids) {\n      const std::string& name = kv.first;\n      const Val& list = *kv.second;\n")
    c.rep("      for (const Val& z : list.arr) {\n", "      for (const auto& zp : list.list) {\n        const Val& z = *zp;\n")
    for a, b in (("Val::OBJ", "Val::Obj"), ("Val::ARR", "Val::List"), ("Val::STR", "Val::Str"), ("Val::BOOL", "Val::Bool")): c.rep(a, b, c.s.count(a) or 1)
    c.s = c.s.replace(".get(\"", ".Kid(\"").replace("->get(\"", "->Kid(\"")
    c.rep("(arm->s == \"R\" || arm->s == \"r\")", "(arm->str == \"R\" || arm->str == \"r\")")
    c.rep("s.on = on->s;", "s.on = on->str;")
    c.rep("s.world = on->s == \"world\";\n        s.joint = s.world ? -1 : JointOf(on->s);", "s.world = on->str == \"world\";\n        s.joint = s.world ? -1 : JointOf(on->str);")
    c.cut("fm::V DirToRoom(const float rows[16], const float head_q[4], fm::V world) {", "}")
    c.cut("void WorldToRoom(const float rows[16], const float head_p[3], const float head_q[4], float units_per_metre,", "}")
    c.cut("Frame GunFrame(const GunPlace& g, const float at[3], const float part_ax[3][3], float units_per_metre) {", "}")
    c.cut("fm::V RoomToWorld(const float rows[16], const float head_p[3], const float head_q[4], float units_per_metre, const float room[3]) {", "}")
    c.cut("Frame RoomFrame(const float rows[16], const float head_q[4], fm::V at_world) {", "}")
    c.rep("}  // namespace dkspheres\n", "}  // namespace spheres\n}  // namespace evph\n")
    for t in (h, c):
        for word in ("dkjson", "vr8::", "WorldToRoom", "GunPlace"):
            if word in t.s: raise SystemExit("%s: %r is still named" % (t.name, word))
    c.inline()
    top = ("// evp_half_spheres.h -- the spheres the app's Spheres tab makes, for every game: on the hands (handzones.json), on the gun\n"
           "// (gunshapes.json), on the body and in the world (solids.json, which both hands stop at). The files, a sphere's own axes,\n"
           "// its place, the push out of the deepest shape, the world places kept between runs, the state file's pieces.\n//\n"
           "// LIFTED, not rewritten, from The Darkness's port (the-darkness-vr dev-archive/port-project/src/vr_spheres_logic.*,\n"
           "// 2026-12-28, DRK-039, three builds run on the pretend headset there) by tools/lift_collision.py; only the json reader and\n"
           "// the namespace changed. LEFT BEHIND, because they are that port's own: its view buffer's sums (world <-> room) and its\n"
           "// gun's place in the hand (GunFrame); the half asks the game where the room stands instead (evp_half_solids.h). Its tests\n"
           "// came with it (evp_half_spheres_test.cpp). What follows is the port's own text: \"this port\", \"Jackie\" and\n"
           "// \"vr_spheres.cpp\" are The Darkness's.\n//\n")
    return top + no_macro_words(h.out() + "\n" + c.out(), "the lifted header")


def body_test(tests):
    t = Text(read(os.path.join(tests, "body", "test.cpp")), "tests/body/test.cpp")
    t.rep("// Tests for vr_body_logic.cpp (2026-12-28, DRK-039; build 2, the arm's lengths, the same day). See README.txt.\n",
          "// evp_half_body_test.cpp -- The Darkness's own tests of its body sums (the-darkness-vr tests/body/test.cpp, 2026-12-28),\n"
          "// run against the lifted copy in evp_half_body.h (tools/lift_collision.py). Only the include and the namespace changed.\n")
    t.rep("#include \"../../src/vr_body_logic.h\"", "#include \"evp_half_body.h\"")
    t.rep("using namespace dklimbs;", "using namespace evph::limbs;")
    return t.out()


def spheres_test(tests):
    t = Text(read(os.path.join(tests, "spheres", "test.cpp")), "tests/spheres/test.cpp")
    t.rep("// Tests for vr_spheres_logic.cpp and the added spheres in vr_fingers_logic.cpp (2026-12-28, DRK-039). See README.txt.\n",
          "// evp_half_spheres_test.cpp -- The Darkness's own tests of its spheres sums (the-darkness-vr tests/spheres/test.cpp,\n"
          "// 2026-12-28), run against the lifted copy in evp_half_spheres.h (tools/lift_collision.py). The include, the namespace and\n"
          "// the flat hand's type changed; the blocks about what stayed behind in the port did too (its fingers' bending, its view\n"
          "// buffer's world <-> room sums, its gun's place in the hand).\n")
    t.rep("#include \"../../src/vr_fingers_logic.h\"\n#include \"../../src/vr_spheres_logic.h\"\n", "#include <vector>\n\n#include \"evp_half_spheres.h\"\n")
    t.rep("using namespace dkspheres;", "using namespace evph::spheres;\nnamespace fm = evph::fm;\nstruct FlatHand { bool there; fm::V wrist, elbow, finger[fm::FINGERS][fm::BONES], axis[fm::FINGERS]; };\n"
          "const fm::Sizes kSizes{0.009f, 0.008f, 0.007f, 0.010f, 0.035f, 0.035f};")
    t.rep("dkfingers::Hand Flat(fm::V w, fm::V dir, fm::V side) {\n  dkfingers::Hand h{};", "FlatHand Flat(fm::V w, fm::V dir, fm::V side) {\n  FlatHand h{};")
    t.cut("// vr_hand_ik.cpp's ControllerPoint, copied: a room point as a world point in UNITS", "}")
    t.rep("  const dkfingers::Settings s;\n\n", "")
    t.rep("  const dkfingers::Hand flat = Flat(", "  const FlatHand flat = Flat(")
    t.rep("fm::build(flat.finger, flat.wrist, flat.elbow, s.sizes)", "fm::build(flat.finger, flat.wrist, flat.elbow, kSizes)")
    def drop(title, next_title):
        a = t.s.find("  std::printf(\"%s" % title)
        b = t.s.find("  std::printf(\"%s" % next_title)
        if a < 0 or b < a: raise SystemExit("tests/spheres/test.cpp: block %r .. %r not found" % (title, next_title))
        t.s = t.s[:a] + t.s[b:]
    drop("the other hand's fingers meet an added sphere", "the state file's piece")
    drop("the gun's own shapes: placed on the gun in the hand", "the gun shapes' piece of the state file")
    # the gun's shapes placed: the port's GunFrame stayed behind, the placing itself is tested on a frame given outright
    t.rep("  std::printf(\"the gun shapes' piece of the state file\\n\");\n",
          "  std::printf(\"the gun's own shapes: placed on a part's frame\\n\");\n  {\n"
          "    Frame f;                         // a part at (2.5, 1.4, 0.6), z along the barrel = the world's +y, y up = +z\n"
          "    f.o = {2.5f, 1.4f, 0.6f}; f.z = {0, 1, 0}; f.y = {0, 0, 1}; f.x = fm::cross(f.y, f.z);\n"
          "    GunShape s;\n    s.z.off = {0.0f, 0.01f, 0.03f};\n    s.z.len = 0.10f;\n    s.z.r = 0.012f;\n    fm::Tube t[8];\n"
          "    Check(PlaceGunShape(s, f, 1.0f, t, 8) == 1 && Near((t[0].a + t[0].b) * 0.5f, f.o + fm::V{0, 0.03f, 0.01f}) && Near(t[0].b - t[0].a, {0, 0.10f, 0}), \"a tube 3 cm along and 1 cm up lies along the barrel\");\n"
          "    s.z.yaw = 1.5707963f;\n    PlaceGunShape(s, f, 1.0f, t, 8);\n    Check(Near(t[0].b - t[0].a, f.x * 0.10f), \"turn 90: across the gun\");\n"
          "    s.z.yaw = 0;\n    s.z.pitch = 1.5707963f;\n    PlaceGunShape(s, f, 1.0f, t, 8);\n    Check(Near(t[0].b - t[0].a, {0, 0, 0.10f}), \"tilt 90: upright\");\n"
          "    s.z.pitch = 0;\n    PlaceGunShape(s, f, 1.5f, t, 8);\n    Check(Near(t[0].r, 0.018f) && Near(t[0].b - t[0].a, {0, 0.15f, 0}), \"a gun drawn 1.5 times as big: place, length and size grow with it\");\n  }\n\n"
          "  std::printf(\"the gun shapes' piece of the state file\\n\");\n")
    a = t.s.find("    const float rows[16] = {1, 0, 0, 0, 0, 0, -1, 0, 0, 1, 0, 0, 100, 200, 60, 0};   // looking along +y, z up")
    b = t.s.find("    std::vector<Kept> k{{\"-\"")
    if a < 0 or b < a: raise SystemExit("tests/spheres/test.cpp: the world place block moved")
    t.s = t.s[:a] + "    Frame f;                         // a place kept: somewhere, turned a quarter\n    f.o = {3.25f, -1.5f, 0.75f}; f.x = {0, 1, 0}; f.y = {0, 0, 1}; f.z = {1, 0, 0};\n" + t.s[b:]
    if "dkfingers" in t.s or "RoomToWorld" in t.s or "GunFrame" in t.s: raise SystemExit("tests/spheres/test.cpp: something of the port's own is still used")
    return t.out()


if __name__ == "__main__":
    repo = sys.argv[1]
    src = os.path.join(repo, "dev-archive", "port-project", "src")
    tests = os.path.join(repo, "dev-archive", "port-project", "tests")
    made = {"evp_half_fingermath.h": fingermath(src), "evp_half_body.h": body(src), "evp_half_spheres.h": spheres(src),
            "evp_half_body_test.cpp": body_test(tests), "evp_half_spheres_test.cpp": spheres_test(tests)}
    bad = 0
    for name, text in made.items():
        p = os.path.join(OUT, name)
        if "--check" in sys.argv:
            same = os.path.exists(p) and read(p) == text
            print("%-28s %s" % (name, "as lifted" if same else "DIFFERS from what a lift gives now"))
            bad += 0 if same else 1
        else:
            with open(p, "wb") as f: f.write(text.encode("utf-8"))
            print("%-28s %d lines" % (name, text.count("\n")))
    sys.exit(1 if bad else 0)
