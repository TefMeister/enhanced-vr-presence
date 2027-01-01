// evp_half_spheres_test.cpp -- The Darkness's own tests of its spheres sums (the-darkness-vr tests/spheres/test.cpp,
// 2026-12-28), run against the lifted copy in evp_half_spheres.h (tools/lift_collision.py). The include, the namespace and
// the flat hand's type changed; the blocks about what stayed behind in the port did too (its fingers' bending, its view
// buffer's world <-> room sums, its gun's place in the hand).
#include <cmath>
#include <cstdio>
#include <string>

#include <vector>

#include "evp_half_spheres.h"

namespace {
using namespace evph::spheres;
namespace fm = evph::fm;
struct FlatHand { bool there; fm::V wrist, elbow, finger[fm::FINGERS][fm::BONES], axis[fm::FINGERS]; };
const fm::Sizes kSizes{0.009f, 0.008f, 0.007f, 0.010f, 0.035f, 0.035f};
int g_fail = 0, g_pass = 0;
void Check(bool ok, const char* what) {
  std::printf("  %s %s\n", ok ? "PASS" : "FAIL", what);
  ok ? ++g_pass : ++g_fail;
}
bool Near(fm::V a, fm::V b, float tol = 1e-4f) { return fm::len(a - b) <= tol; }
bool Near(float a, float b, float tol = 1e-4f) { return std::fabs(a - b) <= tol; }

// A flat hand (tests/fingers' own): the wrist at w, fingers along dir, side by side along side, bending line = side.
FlatHand Flat(fm::V w, fm::V dir, fm::V side) {
  FlatHand h{};
  h.there = true;
  h.wrist = w;
  h.elbow = w - dir * 0.25f;
  const float bone[3] = {0.04f, 0.025f, 0.02f};
  for (int f = 0; f < fm::FINGERS; ++f) {
    const float off = f == 4 ? -0.035f : 0.02f * static_cast<float>(f) - 0.03f;
    fm::V at = w + dir * (f == 4 ? 0.03f : 0.09f) + side * off;
    h.axis[f] = side;
    for (int j = 0; j < 3; ++j) {
      h.finger[f][j] = at;
      at = at + dir * bone[j];
    }
  }
  return h;
}
Frame at_origin() { Frame f; f.o = {0, 0, 0}; f.x = {1, 0, 0}; f.y = {0, 1, 0}; f.z = {0, 0, 1}; return f; }
}  // namespace

int main() {
  std::printf("the app's file is read as Village reads it\n");
  {
    const std::string text =
        "{ \"show\": true, \"sel\": 1, \"node\": 0, \"zones\": [\n"
        " { \"arm\": \"L\", \"shape\": 2, \"x\": 0.01, \"y\": -0.002, \"z\": 0.003, \"len\": 0, \"r\": 0.03, \"rgb\": [1, 0.5, 0], \"name\": \"tip \\\"ball\\\"\" },\n"
        " 7,\n"
        " { \"arm\": \"R\", \"shape\": 16, \"len\": 0.9, \"r\": 5, \"yaw\": 90, \"pitch\": 45,\n"
        "   \"nodes\": [ { \"x\": 0.02, \"y\": 0, \"z\": 0, \"r\": 0.006 }, { \"z\": 0.01 } ] },\n"
        " { \"arm\": \"L\", \"shape\": 99 } ] }";
    HandFile f;
    Check(ParseHandZones(text, &f), "a whole file parses");
    Check(f.show && f.sel == 1 && f.node_sel == 0 && f.zones.size() == 3, "show, sel, node; three spheres (the entry that is no object is skipped)");
    Check(f.zones[0].side == 0 && f.zones[0].shape == 2 && Near(f.zones[0].off, {0.01f, -0.002f, 0.003f}) && Near(f.zones[0].r, 0.03f), "the first: left arm, shape 2, its place and size");
    Check(f.zones[1].side == 1 && Near(f.zones[1].len, kLenMax) && Near(f.zones[1].r, kRMax), "the second: right arm; length and size held to Village's limits");
    Check(Near(f.zones[1].yaw, 1.5707963f, 1e-4f) && Near(f.zones[1].pitch, 0.7853982f, 1e-4f), "turn and tilt are degrees in the file");
    Check(f.zones[1].nodes == 2 && Near(f.zones[1].node[0].r, 0.006f) && Near(f.zones[1].node[1].r, 0.004f) && Near(f.zones[1].node[1].off, {0, 0, 0.01f}), "two nodes, the second with the built-in size");
    Check(f.zones[2].shape == 0, "a shape number that does not exist rides shape 0");
    HandFile keep;
    keep.sel = 5;
    Check(!ParseHandZones(text.substr(0, text.size() / 2), &keep) && keep.sel == 5, "a file cut off half way is refused and what was read stays");
    Check(!ParseHandZones("", &keep) && !ParseHandZones("[1,2]", &keep), "an empty file and a list are refused");
    HandFile none;
    Check(ParseHandZones("{}", &none) && none.zones.empty() && none.sel == -1, "an empty object: no spheres, nothing picked");
  }

  std::printf("a sphere's own axes come from the hand's shape\n");
  const FlatHand flat = Flat({0, 0, 0}, {1, 0, 0}, {0, 1, 0});
  const fm::Arm arm = fm::build(flat.finger, flat.wrist, flat.elbow, kSizes);
  {
    const Frame f = FrameOfShape(arm, flat.axis, 2);   // the index finger's tip bone
    Check(Near(f.o, flat.finger[0][2]), "the origin is the bone's first joint");
    Check(Near(f.x, {1, 0, 0}) && Near(f.z, {0, 1, 0}) && Near(f.y, fm::cross(f.z, f.x)), "x along the bone, z the bending line, y their cross");
    Check(Near(fm::dot(f.x, f.y), 0) && Near(fm::dot(f.x, f.z), 0) && Near(fm::dot(f.y, f.z), 0) && Near(fm::dot(fm::cross(f.x, f.y), f.z), 1), "square and right-handed");
    fm::V skew[fm::FINGERS];
    for (int i = 0; i < fm::FINGERS; ++i) skew[i] = fm::V{0.6f, 0.8f, 0};   // a bending line not square to the bone
    const Frame g = FrameOfShape(arm, skew, 2);
    Check(Near(g.x, {1, 0, 0}) && Near(g.z, {0, 1, 0}), "a bending line that leans along the bone is made square to it, the bone's line kept");
    for (int i = 0; i < fm::FINGERS; ++i) skew[i] = fm::V{1, 0, 0};
    const Frame d = FrameOfShape(arm, skew, 2);
    Check(Near(fm::len(d.z), 1) && Near(fm::dot(d.x, d.z), 0) && std::isfinite(d.y.x), "a bending line along the bone still gives a whole frame");
    const Frame p = FrameOfShape(arm, flat.axis, fm::PALM), a = FrameOfShape(arm, flat.axis, fm::FOREARM);
    Check(Near(p.o, flat.wrist) && Near(a.o, flat.elbow) && Near(a.x, {1, 0, 0}), "the palm starts at the wrist, the forearm at the elbow and runs to the wrist");
    float q[4];
    QuatOf(Frame{{0, 0, 0}, {1, 0, 0}, {0, 1, 0}, {0, 0, 1}}, q);
    Check(Near(q[0], 0) && Near(q[1], 0) && Near(q[2], 0) && Near(q[3], 1), "the world's own axes are the quaternion 0 0 0 1");
    QuatOf(Frame{{0, 0, 0}, {0, 1, 0}, {-1, 0, 0}, {0, 0, 1}}, q);   // a quarter turn about z
    Check(Near(q[0], 0) && Near(q[1], 0) && Near(std::fabs(q[2]), 0.70711f) && Near(std::fabs(q[3]), 0.70711f) && q[2] * q[3] > 0, "a quarter turn about z is 0 0 0.707 0.707");
    QuatOf(f, q);
    Check(Near(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3], 1), "a hand frame's quaternion is unit");
  }

  std::printf("a sphere is placed by its numbers\n");
  {
    const Frame f = FrameOfShape(arm, flat.axis, 2);
    Zone z;
    z.off = {0.01f, 0.002f, -0.003f};
    z.r = 0.02f;
    fm::Tube t[8];
    Check(PlaceZone(z, f, Signs{}, t, 8) == 1 && Near(t[0].a, t[0].b) && Near(t[0].a, f.o + f.x * 0.01f + f.y * 0.002f + f.z * -0.003f) && Near(t[0].r, 0.02f), "a ball: one shape, at origin + x, y, z along the frame");
    Signs flip;
    flip.x = -1.0f;
    PlaceZone(z, f, flip, t, 8);
    Check(Near(t[0].a, f.o + f.x * -0.01f + f.y * 0.002f + f.z * -0.003f), "a sign of -1 turns that axis round and no other");
    z.len = 0.04f;
    PlaceZone(z, f, Signs{}, t, 8);
    const fm::V c = f.o + f.x * 0.01f + f.y * 0.002f + f.z * -0.003f;
    Check(Near(t[0].a, c - f.x * 0.02f) && Near(t[0].b, c + f.x * 0.02f), "a length: a tube along the bone, half each way");
    z.pitch = 1.5707963f;
    PlaceZone(z, f, Signs{}, t, 8);
    Check(Near(t[0].b, c + f.y * 0.02f), "tilt 90: the line stands off the back of the hand (y)");
    z.pitch = 0;
    z.yaw = 1.5707963f;
    PlaceZone(z, f, Signs{}, t, 8);
    Check(Near(t[0].b, c - f.z * 0.02f), "turn 90: the line lies along the bending line (Village's way round: -z)");
    z.yaw = 0;
    z.nodes = 2;
    z.node[0] = {{0, 0.03f, 0}, 0.005f};
    z.node[1] = {{0.01f, 0, 0}, 0.006f};
    Check(PlaceZone(z, f, Signs{}, t, 8) == 3 && Near(t[1].a, c + f.y * 0.03f) && Near(t[1].a, t[1].b) && Near(t[2].r, 0.006f), "nodes: balls of their own, placed from the sphere's middle");
    Check(PlaceZone(z, f, Signs{}, t, 2) == 2 && PlaceZone(z, f, Signs{}, t, 0) == 0, "never more shapes than there is room for");
  }

  std::printf("a hand's spheres, and the picked one\n");
  {
    HandFile file;
    Zone a, b, c;
    a.side = 0; a.shape = 2; a.r = 0.03f;
    b.side = 1; b.shape = 2; b.r = 0.01f;
    c.side = 0; c.shape = fm::PALM; c.r = 0.02f; c.nodes = 1; c.node[0] = {{0, 0.01f, 0}, 0.004f};
    file.zones = {a, b, c};
    file.sel = 2;
    fm::Tube t[fm::EXTRA_MAX];
    int src[fm::EXTRA_MAX];
    Sel sel;
    Check(PlaceHand(file, 0, arm, flat.axis, Signs{}, t, src, fm::EXTRA_MAX, &sel) == 3 && src[0] == 0 && src[1] == 2 && src[2] == 2, "the left arm gets its two spheres and the node, each knowing its number in the file");
    Check(sel.ok && Near(sel.at, flat.wrist), "the picked sphere (the palm's) is found, at its middle");
    Sel other;
    Check(PlaceHand(file, 1, arm, flat.axis, Signs{}, t, src, fm::EXTRA_MAX, &other) == 1 && !other.ok, "the right arm gets its one; the picked sphere is not on it");
  }

  std::printf("the state file's piece\n");
  {
    Sel sel;
    Check(HandZonesJson(0, -1, sel) == "\"handzones\":{\"n\":0,\"sel\":-1,\"sel_ok\":false,\"sel_at\":[0.0000,0.0000,0.0000],\"sel_q\":[0.00000,0.00000,0.00000,1.00000]},", "nothing there: the keys the app reads, all at rest");
    sel.ok = true;
    sel.at = {0.1f, 1.2f, -0.3f};
    sel.frame = Frame{{0, 0, 0}, {1, 0, 0}, {0, 1, 0}, {0, 0, 1}};
    const std::string j = HandZonesJson(3, 1, sel);
    Check(j.find("\"n\":3,\"sel\":1,\"sel_ok\":true,\"sel_at\":[0.1000,1.2000,-0.3000]") != std::string::npos && j.back() == ',', "a picked sphere: its number, its place, the comma after");
  }

  std::printf("the gun's own shapes: the file\n");
  {
    const std::string text =
        "{ \"show\": true, \"sel\": 1, \"guns\": { \"gun_1911\": [\n"
        " { \"name\": \"slide top\", \"on\": \"Slide\", \"x\": 0.001, \"y\": 0.01, \"z\": 0.05, \"len\": 0.12, \"r\": 0.012, \"yaw\": 0, \"pitch\": 0 }, 4,\n"
        " { \"name\": \"frame\", \"on\": \"\", \"len\": 9, \"r\": 9, \"yaw\": 90, \"nodes\": [ { \"y\": 0.02 } ] } ], \"smg\": [], \"bad\": 3 } }";
    GunFile f;
    Check(ParseGunShapes(text, &f) && f.sel == 1 && f.guns.size() == 2 && f.guns["gun_1911"].size() == 2 && f.guns["smg"].empty(), "one list a gun; what is no list or no object is skipped");
    const GunShape& a = f.guns["gun_1911"][0];
    const GunShape& b = f.guns["gun_1911"][1];
    Check(a.on == "Slide" && Near(a.z.off, {0.001f, 0.01f, 0.05f}) && Near(a.z.len, 0.12f) && Near(a.z.r, 0.012f), "the first rides the slide, with its place and size");
    Check(b.on.empty() && Near(b.z.len, kGunLenMax) && Near(b.z.r, kGunRMax) && b.z.nodes == 1 && Near(b.z.yaw, 1.5707963f), "the second rides the gun; Village's limits; its node");
    GunFile keep;
    keep.sel = 7;
    Check(!ParseGunShapes(text.substr(0, 90), &keep) && keep.sel == 7, "a file cut off half way is refused and what was read stays");
  }

  std::printf("the gun's own shapes: placed on a part's frame\n");
  {
    Frame f;                         // a part at (2.5, 1.4, 0.6), z along the barrel = the world's +y, y up = +z
    f.o = {2.5f, 1.4f, 0.6f}; f.z = {0, 1, 0}; f.y = {0, 0, 1}; f.x = fm::cross(f.y, f.z);
    GunShape s;
    s.z.off = {0.0f, 0.01f, 0.03f};
    s.z.len = 0.10f;
    s.z.r = 0.012f;
    fm::Tube t[8];
    Check(PlaceGunShape(s, f, 1.0f, t, 8) == 1 && Near((t[0].a + t[0].b) * 0.5f, f.o + fm::V{0, 0.03f, 0.01f}) && Near(t[0].b - t[0].a, {0, 0.10f, 0}), "a tube 3 cm along and 1 cm up lies along the barrel");
    s.z.yaw = 1.5707963f;
    PlaceGunShape(s, f, 1.0f, t, 8);
    Check(Near(t[0].b - t[0].a, f.x * 0.10f), "turn 90: across the gun");
    s.z.yaw = 0;
    s.z.pitch = 1.5707963f;
    PlaceGunShape(s, f, 1.0f, t, 8);
    Check(Near(t[0].b - t[0].a, {0, 0, 0.10f}), "tilt 90: upright");
    s.z.pitch = 0;
    PlaceGunShape(s, f, 1.5f, t, 8);
    Check(Near(t[0].r, 0.018f) && Near(t[0].b - t[0].a, {0, 0.15f, 0}), "a gun drawn 1.5 times as big: place, length and size grow with it");
  }

  std::printf("the gun shapes' piece of the state file\n");
  {
    Sel sel;
    Check(GunShapesJson("gun_1911", "Slide,Magazine", 0, -1, sel, nullptr) ==
              "\"gunshapes\":{\"gun\":\"gun_1911\",\"joints\":\"Slide,Magazine\",\"n\":0,\"sel\":-1,\"sel_ok\":false,\"sel_at\":[0.0000,0.0000,0.0000],\"sel_q\":[0.00000,0.00000,0.00000,1.00000]},",
          "a gun with no shapes: its name and the parts a shape may ride");
    fm::Gaps gaps[2]{};
    for (int f = 0; f < fm::FINGERS; ++f) { gaps[0].gap[f] = 0.001f * f; gaps[0].with[f] = f; gaps[1].gap[f] = 1e9f; gaps[1].with[f] = -1; }
    const std::string j = GunShapesJson("smg", "Bolt,Magazine", 2, 0, sel, gaps);
    Check(j.find("\"l_mm\":[0.0,1.0,2.0,3.0,4.0],\"l_with\":[0,1,2,3,4],\"r_mm\":[999.0,") != std::string::npos && j.find("\"r_with\":[-1,-1,-1,-1,-1]},") != std::string::npos, "every finger's gap in mm and which shape; nothing near = 999 and -1");
  }

  std::printf("the body and the world: solids.json\n");
  {
    SolidFile f;
    const char* t = "{\"show\":true,\"sel\":1,\"node\":-1,\"spheres\":[{\"name\":\"chest 1\",\"on\":\"Spine_2\",\"x\":0.01,\"y\":0.02,\"z\":0.03,\"len\":9,\"r\":5,\"yaw\":90,\"pitch\":0,\"nodes\":[{\"x\":0.1,\"r\":0.02}]},"
                    "{\"name\":\"wall\",\"on\":\"world\",\"wx\":1.5,\"wy\":-0.25,\"wz\":2,\"r\":0.0001},{\"on\":\"R_Foot\"},{\"on\":\"Tail\"}]}";
    Check(ParseSolids(t, &f) && f.shapes.size() == 4 && f.sel == 1, "four shapes read, the picked one is 1");
    Check(!f.shapes[0].world && f.shapes[0].joint == kChest && f.shapes[1].world && f.shapes[1].joint == -1 && f.shapes[2].joint == kRFoot && f.shapes[3].joint == -1 && !f.shapes[3].world, "chest, world, right foot; a part he does not have rides nothing");
    Check(Near(f.shapes[0].z.len, 3.0f) && Near(f.shapes[0].z.r, 1.0f) && Near(f.shapes[1].z.r, 0.002f) && Near(f.shapes[2].z.r, 0.03f), "Village's limits: 3 m long, 2 mm to 1 m thick, 3 cm when not said");
    Check(f.shapes[1].Key() == "1.5000 -0.2500 2.0000", "a world shape's key is the place it was made at");
    Check(!ParseSolids("{\"spheres\":[{\"on\":", &f) && f.shapes.size() == 4, "a half-written file is refused and what was read stays");
    static const char* const kAll[] = {"Head", "Neck_0", "Spine_2", "Spine_0", "Hip", "L_Shoulder", "R_Shoulder", "L_UpperArm", "R_UpperArm", "L_Thigh", "R_Thigh", "L_Shin", "R_Shin", "L_Foot", "R_Foot"};
    bool all = true;
    for (int i = 0; i < kBodyJoints; ++i) all = all && JointOf(kAll[i]) == i;
    Check(all && JointOf("L_Hand") == -1, "the app's fifteen names, each its own");

    Frame at;                        // a part at (1, 2, 1), right = -y, up = z, front = +x
    at.o = {1, 2, 1}; at.x = {0, -1, 0}; at.y = {0, 0, 1}; at.z = {1, 0, 0};
    fm::Tube tube[8];
    Zone z;
    z.off = {0.1f, 0.2f, 0.3f}; z.len = 0.4f; z.r = 0.05f; z.nodes = 1; z.node[0] = {fm::V{0, 0, 0.1f}, 0.01f};
    Check(PlaceSolid(z, at, tube, 8) == 2 && Near((tube[0].a + tube[0].b) * 0.5f, {1.3f, 1.9f, 1.2f}), "right 10, up 20, front 30 cm goes there");
    Check(Near(tube[0].b - tube[0].a, {0.4f, 0, 0}) && Near(tube[1].a, {1.4f, 1.9f, 1.2f}) && Near(tube[1].r, 0.01f), "turn 0 / tilt 0: its line is front to back; the node 10 cm in front of its middle");
    z.pitch = 1.5707963f;
    PlaceSolid(z, at, tube, 8);
    Check(Near(tube[0].b - tube[0].a, {0, 0, 0.4f}), "tilt 90: upright");
  }
  std::printf("a hand is pushed out of the deepest shape\n");
  {
    const fm::Tube two[2] = {{fm::V{0, 0, 0}, fm::V{0, 0, 0}, 0.10f}, {fm::V{0.2f, 0, -1}, fm::V{0.2f, 0, 1}, 0.05f}};
    float deep = 9;
    Check(Near(PushOut(two, 2, {0, 0.5f, 0}, 0.035f, &deep), {0, 0, 0}) && deep == 0.0f, "clear of both: not moved");
    const fm::V p = PushOut(two, 2, {0.02f, 0, 0}, 0.035f, &deep);
    Check(Near(p, {0.115f, 0, 0}) && Near(deep, 0.115f), "2 cm off the ball's middle: 11.5 cm out, to where the two only touch");
    const fm::V q = PushOut(two, 2, {0.13f, 0, 0}, 0.035f, &deep);
    Check(Near(q, {-0.015f, 0, 0}) && Near(deep, 0.015f), "between the two: the deeper one alone decides (the ball touches by 5 mm, the rod by 15)");
    Check(Near(PushOut(two, 1, {0, 0, 0}, 0.035f, &deep), {0, 0, 0}), "dead in the middle there is no way out to choose: left alone (Village's rule)");
    fm::V c{0.02f, 0.01f, 0};
    for (int i = 0; i < 30; ++i) c = c + PushOut(two, 2, c, 0.035f, &deep);
    Check(deep < 0.0005f || std::fabs(c.x) < 0.2f, "pushed again and again it settles or stays between them, never flies off");
  }
  std::printf("a world shape's place\n");
  {
    Frame f;                         // a place kept: somewhere, turned a quarter
    f.o = {3.25f, -1.5f, 0.75f}; f.x = {0, 1, 0}; f.y = {0, 0, 1}; f.z = {1, 0, 0};
    std::vector<Kept> k{{"-", "1.5000 -0.2500 2.0000", f}, {"NY3_Mansion", "0.0000 1.0000 2.0000", at_origin()}};
    const std::vector<Kept> r = ReadKept(WriteKept(k) + "rubbish\n-\tx\t1 2 3\n");
    Check(r.size() == 2 && r[0].key == k[0].key && r[1].level == "NY3_Mansion" && Near(r[0].f.o, f.o) && Near(r[0].f.z, f.z), "kept places written and read again; lines that are not whole are left out");
    Sel sel;
    const float push[2] = {0, 12.5f};
    Check(SolidsJson(3, 2, 1, -1, sel, push) == "\"solids\":{\"n\":3,\"shapes\":2,\"world_near\":1,\"sel\":-1,\"sel_ok\":false,\"sel_at\":[0.0000,0.0000,0.0000],\"push_mm\":[0.0,12.5]},", "the state file's piece, as Village writes it");
  }

  std::printf("PASS=%d FAILS=%d\n", g_pass, g_fail);
  return g_fail ? 1 : 0;
}
