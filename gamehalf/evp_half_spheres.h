// evp_half_spheres.h -- the spheres the app's Spheres tab makes, for every game: on the hands (handzones.json), on the gun
// (gunshapes.json), on the body and in the world (solids.json, which both hands stop at). The files, a sphere's own axes,
// its place, the push out of the deepest shape, the world places kept between runs, the state file's pieces.
//
// LIFTED, not rewritten, from The Darkness's port (the-darkness-vr dev-archive/port-project/src/vr_spheres_logic.*,
// 2026-12-28, DRK-039, three builds run on the pretend headset there) by tools/lift_collision.py; only the json reader and
// the namespace changed. LEFT BEHIND, because they are that port's own: its view buffer's sums (world <-> room) and its
// gun's place in the hand (GunFrame); the half asks the game where the room stands instead (evp_half_solids.h). Its tests
// came with it (evp_half_spheres_test.cpp). What follows is the port's own text: "this port", "Jackie" and
// "vr_spheres.cpp" are The Darkness's.
//
// The Darkness VR: the zone spheres Enhanced VR Presence's Spheres tab makes, placed on the port's own bones
// (2026-12-28, DRK-039, build 1 of engine-research/2026-12-25-spheres-tab-plan.md: the HAND spheres, handzones.json).
// Pure logic, no SDK; vr_spheres.cpp reads the file and feeds the joints, tests/spheres/ covers this.
//
// Tefa, 2026-12-28: "please work on bringing full functionality of EVP to the darkness".
//
// WHAT A NUMBER MEANS. In Village a sphere sits in its bone joint's OWN axes. Village's hand joints: x runs along the
// bone, y stands off the back of the hand, z is the bending line [visceral-re8-vr modding-notes
// 2026-11-08-slider-directions-measured.md: "+X twists, +Y swings sideways, +Z bends"]. The Darkness's bones have other
// axes, so a frame with THAT meaning is built here from the hand's shape, never from the engine's bone axes:
//   origin = the shape's first joint;  x = along the shape's line;  z = the finger's bending line, made square to x;
//   y = z cross x.
// Which END of each axis is "+" on each hand is not known from reading (Village's hands are mirror images): the three
// signs a hand are live values (spheres.l_x ... spheres.r_z), first guess +1, set once Tefa has looked at a slider.
// TURN and TILT turn the line off the bone: turn about y (sideways), tilt about z (up / down).
// Everything in METRES, as fingermath.h is.
#pragma once

#include <map>
#include <string>
#include <vector>

#include <cmath>
#include <cstdio>

#include "evp_half_files.h"
#include "evp_half_fingermath.h"

namespace evph {
namespace spheres {

constexpr int kNodesMax = 12;        // Village's HZ_NODES_MAX
constexpr float kLenMax = 0.5f, kRMin = 0.001f, kRMax = 0.2f, kNodeRMax = 0.1f;   // Village's limits, metres

struct Node { fm::V off{0, 0, 0}; float r = 0.004f; };
struct Zone {
  int side = 0;                      // 0 = the left arm, 1 = the right
  int shape = 0;                     // 0..16, fingermath's shape it rides
  fm::V off{0, 0, 0};
  float len = 0.0f, r = 0.01f;
  float yaw = 0.0f, pitch = 0.0f;    // radians
  int nodes = 0;
  Node node[kNodesMax];
};
struct HandFile {
  bool show = false;
  int sel = -1, node_sel = -1;
  std::vector<Zone> zones;
};
// handzones.json's text. False = not a whole object (caught half-written): keep what was read before.
bool ParseHandZones(const std::string& text, HandFile* res);
bool HandZonesFrom(const evph::Node& root, HandFile* res);   // ... from a root already read

struct Frame { fm::V o, x, y, z; };  // unit axes, square to each other, right-handed
struct Signs { float x = 1.0f, y = 1.0f, z = 1.0f; };

// The frame of one of an arm's 17 shapes. axis = each finger's bending line in the world (dkfingers::Hand::axis).
Frame FrameOfShape(const fm::Arm& arm, const fm::V axis[fm::FINGERS], int shape);
// The sphere (first) and its nodes as tubes; returns how many were written (at most `room`).
int PlaceZone(const Zone& z, const Frame& f, const Signs& s, fm::Tube* res, int room);
// The frame as a quaternion x y z w (its axes are the turned x, y, z).
void QuatOf(const Frame& f, float q[4]);

struct Sel { bool ok = false; fm::V at{0, 0, 0}; Frame frame{}; };
// Every sphere of `file` that rides arm `side`, in the file's order. src[i] = the file's zone number of tube i.
// sel is filled when the file's picked sphere rides this arm.
int PlaceHand(const HandFile& file, int side, const fm::Arm& arm, const fm::V axis[fm::FINGERS], const Signs& s,
              fm::Tube* res, int* src, int room, Sel* sel);


// ---- 2026-12-28, build 2 (DRK-039): THE GUN'S OWN SHAPES (gunshapes.json) ----
// What a number means is Village's: metres from the joint it is made on, in that joint's axes: z along the barrel, y up,
// x across the gun; turn 0 / tilt 0 = the line along z, turn 90 = along x, tilt 90 = along y (visceral-re8-vr
// gunshapes.cpp, sum for sum). The Darkness's guns have the barrel on x, the side on y and up on z, so the frame is
// laid the other way round here once (GunFrame), and a number means the same in both games.
constexpr int kGunShapesMax = 64;    // Village's room: shapes and their nodes, a gun
constexpr float kGunLenMax = 0.6f, kGunRMax = 0.1f;
struct GunShape {
  std::string on;                    // the part it rides: "Slide" / "Bolt" / "Handle" / "Pump", "Magazine"; anything else = the gun itself
  Zone z;                            // place, length, size, turn, tilt, nodes (side and shape are not used)
};
struct GunFile {
  int sel = -1;                      // the picked one, in the list of the gun in hand
  std::map<std::string, std::vector<GunShape>> guns;
};
bool ParseGunShapes(const std::string& text, GunFile* res);
bool GunShapesFrom(const evph::Node& root, GunFile* res);   // ... from a root already read

// The shape (first) and its nodes as tubes; size = the gun's drawn size. Returns how many were written.
int PlaceGunShape(const GunShape& s, const Frame& f, float size, fm::Tube* res, int room);
// "gunshapes":{...}, : with every finger's gap to them (gaps = left then right, nullptr = not measured)
std::string GunShapesJson(const std::string& gun, const std::string& joints, int n, int sel, const Sel& sel_room, const fm::Gaps* gaps);

// ---- 2026-12-28, build 3 (DRK-039): THE BODY AND THE WORLD (solids.json), which BOTH hands stop at ----
// Village's solids.cpp: each hand is one ball, and the DEEPEST shape it is in decides the push, so two shapes side by side
// never add up to a jump. What a number means here is what the app's sliders SAY, on every part and in the world: x = left /
// right (+ = right), y = up / down (+ = up), z = back / front (+ = front). Every bone of Jackie's carries the model's own
// forward, left and up, so that holds for each part as he stands and turns with the bone. A world sphere's axes are the
// room's at the moment it was first seen, kept with its place.
constexpr int kSolidTubes = 96, kSolidShapes = 96;           // Village's room: tubes at once, nodes counted
constexpr float kSolidLenMax = 3.0f, kSolidRMin = 0.002f, kSolidRMax = 1.0f;
constexpr float kSolidHandR = 0.035f, kSolidNear = 8.0f;     // a hand's ball; a world shape counts this near (metres)
enum BodyJoint : int { kHead, kNeck, kChest, kStomach, kHips, kLShoulder, kRShoulder, kLUpper, kRUpper, kLThigh, kRThigh, kLShin, kRShin, kLFoot, kRFoot, kBodyJoints };
int JointOf(const std::string& village_name);                // -1 = not one of the fifteen
struct Solid {
  bool world = false;
  int joint = -1;
  fm::V made{0, 0, 0};               // a world shape: the ROOM place it was made at ("wx" "wy" "wz")
  Zone z;
  std::string Key() const;           // names that place, for the file that remembers it
};
struct SolidFile { int sel = -1; std::vector<Solid> shapes; };
bool ParseSolids(const std::string& text, SolidFile* res);
bool SolidsFrom(const evph::Node& root, SolidFile* res);   // ... from a root already read
// the shape (first) and its nodes, metres; the line 0 / 0 is along the frame's z, turn 90 along x, tilt 90 along y
int PlaceSolid(const Zone& z, const Frame& f, fm::Tube* res, int room);
// how far a ball there has to move to be outside every tube (the deepest one decides); *deep = how deep it was
fm::V PushOut(const fm::Tube* tube, int n, fm::V centre, float r, float* deep);
// the world places kept between runs: one line a place, "level<tab>key<tab>12 numbers" (place, x, y, z; metres)
struct Kept { std::string level, key; Frame f; };
std::string WriteKept(const std::vector<Kept>& all);
std::vector<Kept> ReadKept(const std::string& text);
std::string SolidsJson(int n, int shapes, int world_near, int sel, const Sel& sel_room, const float push_mm[2]);

// The state file's piece: "handzones":{...}, (with the comma after it). sel_at / sel_q are the ROOM's, as every
// place this port gives the app is.
std::string HandZonesJson(int n, int sel, const Sel& sel_room);


// ---- the sums (vr_spheres_logic.cpp) ----

namespace detail {

constexpr float kDegToRad = 0.01745329f;
constexpr float kTiny = 1e-5f;

using Val = evph::Node;   // (a sphere's own Node is another thing here)
inline float Num(const Val& o, const char* key, float or_) { return static_cast<float>(o.Number(key, or_)); }
inline float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }

inline fm::V Unit(fm::V v, fm::V fallback) {
  const float l = fm::len(v);
  return l > kTiny ? v * (1.0f / l) : fallback;
}
inline fm::V InFrame(const Frame& f, fm::V off, const Signs& s) {
  return f.x * (off.x * s.x) + f.y * (off.y * s.y) + f.z * (off.z * s.z);
}

// what a sphere of any of the app's three files has in common
inline void ShapeOf(const Val& z, float len_max, float r_def, float r_max, Zone* h, float r_min = kRMin) {
  h->off = {Num(z, "x", 0.0f), Num(z, "y", 0.0f), Num(z, "z", 0.0f)};
  h->len = Clamp(Num(z, "len", 0.0f), 0.0f, len_max);
  h->r = Clamp(Num(z, "r", r_def), r_min, r_max);
  h->yaw = Num(z, "yaw", 0.0f) * kDegToRad;
  h->pitch = Num(z, "pitch", 0.0f) * kDegToRad;
  if (const Val* nl = z.Kid("nodes"); nl != nullptr && nl->kind == Val::List)
    for (const auto& np : nl->list) {
      const Val& n = *np;
      if (n.kind != Val::Obj || h->nodes >= kNodesMax) continue;
      h->node[h->nodes++] = {fm::V{Num(n, "x", 0.0f), Num(n, "y", 0.0f), Num(n, "z", 0.0f)}, Clamp(Num(n, "r", 0.004f), kRMin, kNodeRMax)};
    }
}
inline std::string SelJson(const Sel& s) {
  float q[4] = {0, 0, 0, 1};
  if (s.ok) QuatOf(s.frame, q);
  char t[200];
  std::snprintf(t, sizeof(t), "\"sel_ok\":%s,\"sel_at\":[%.4f,%.4f,%.4f],\"sel_q\":[%.5f,%.5f,%.5f,%.5f]", s.ok ? "true" : "false",
                s.at.x, s.at.y, s.at.z, q[0], q[1], q[2], q[3]);
  return t;
}

}  // namespace detail
using namespace detail;

inline bool ParseHandZones(const std::string& text, HandFile* res) {
  const auto root = evph::Parse(text);
  return root != nullptr && HandZonesFrom(*root, res);
}

inline bool HandZonesFrom(const evph::Node& v, HandFile* res) {
  HandFile f;
  f.sel = static_cast<int>(Num(v, "sel", -1.0f));
  f.node_sel = static_cast<int>(Num(v, "node", -1.0f));
  const Val* show = v.Kid("show");
  f.show = show != nullptr && show->kind == Val::Bool && show->b;
  if (const Val* list = v.Kid("zones"); list != nullptr && list->kind == Val::List)
    for (const auto& zp : list->list) {
      const Val& z = *zp;
      if (z.kind != Val::Obj) continue;   // Village's rule: skipped, and it does not count for "sel"
      Zone h;
      const Val* arm = z.Kid("arm");
      h.side = arm != nullptr && arm->kind == Val::Str && (arm->str == "R" || arm->str == "r") ? 1 : 0;
      h.shape = static_cast<int>(Num(z, "shape", 0.0f));
      if (h.shape < 0 || h.shape >= fm::SHAPES) h.shape = 0;
      ShapeOf(z, kLenMax, 0.01f, kRMax, &h);
      f.zones.push_back(h);
    }
  *res = std::move(f);
  return true;
}

inline Frame FrameOfShape(const fm::Arm& arm, const fm::V axis[fm::FINGERS], int shape) {
  if (shape < 0 || shape >= fm::SHAPES) shape = 0;
  const fm::Tube& t = arm.shape[shape];
  Frame f;
  f.o = t.a;
  f.x = Unit(t.b - t.a, fm::V{1, 0, 0});
  // the palm and the forearm take the index finger's bending line (the palm ends on its knuckle)
  const fm::V bend = axis[shape < fm::PALM ? shape / fm::BONES : 0];
  fm::V z = bend - f.x * fm::dot(bend, f.x);
  if (fm::len(z) <= kTiny) {   // the bending line along the bone (never in a real hand): any line square to the bone
    const fm::V other = std::fabs(f.x.x) < 0.9f ? fm::V{1, 0, 0} : fm::V{0, 1, 0};
    z = other - f.x * fm::dot(other, f.x);
  }
  f.z = Unit(z, fm::V{0, 0, 1});
  f.y = fm::cross(f.z, f.x);
  return f;
}

inline int PlaceZone(const Zone& z, const Frame& f, const Signs& s, fm::Tube* res, int room) {
  if (room <= 0) return 0;
  const fm::V c = f.o + InFrame(f, z.off, s);
  fm::V dir = f.x;
  if (z.yaw != 0.0f || z.pitch != 0.0f) {   // tilt about z (up / down), then turn about y (sideways; Village's sign)
    const float cp = std::cos(z.pitch), sp = std::sin(z.pitch), cy = std::cos(z.yaw), sy = std::sin(z.yaw);
    dir = InFrame(f, fm::V{cp * cy, sp, -cp * sy}, s);
  }
  int n = 0;
  res[n++] = {c - dir * (z.len * 0.5f), c + dir * (z.len * 0.5f), z.r};
  for (int k = 0; k < z.nodes && n < room; ++k) {
    const fm::V at = c + InFrame(f, z.node[k].off, s);
    res[n++] = {at, at, z.node[k].r};
  }
  return n;
}

inline void QuatOf(const Frame& f, float q[4]) {
  // the rotation whose columns are x, y, z (Shepperd's way, the largest of the four first)
  const float m00 = f.x.x, m10 = f.x.y, m20 = f.x.z, m01 = f.y.x, m11 = f.y.y, m21 = f.y.z, m02 = f.z.x, m12 = f.z.y, m22 = f.z.z;
  const float tr = m00 + m11 + m22;
  if (tr > 0.0f) {
    const float k = std::sqrt(tr + 1.0f) * 2.0f;
    q[3] = 0.25f * k; q[0] = (m21 - m12) / k; q[1] = (m02 - m20) / k; q[2] = (m10 - m01) / k;
  } else if (m00 > m11 && m00 > m22) {
    const float k = std::sqrt(1.0f + m00 - m11 - m22) * 2.0f;
    q[3] = (m21 - m12) / k; q[0] = 0.25f * k; q[1] = (m01 + m10) / k; q[2] = (m02 + m20) / k;
  } else if (m11 > m22) {
    const float k = std::sqrt(1.0f + m11 - m00 - m22) * 2.0f;
    q[3] = (m02 - m20) / k; q[0] = (m01 + m10) / k; q[1] = 0.25f * k; q[2] = (m12 + m21) / k;
  } else {
    const float k = std::sqrt(1.0f + m22 - m00 - m11) * 2.0f;
    q[3] = (m10 - m01) / k; q[0] = (m02 + m20) / k; q[1] = (m12 + m21) / k; q[2] = 0.25f * k;
  }
}

inline int PlaceHand(const HandFile& file, int side, const fm::Arm& arm, const fm::V axis[fm::FINGERS], const Signs& s,
              fm::Tube* res, int* src, int room, Sel* sel) {
  int n = 0;
  for (int i = 0; i < static_cast<int>(file.zones.size()) && n < room; ++i) {
    const Zone& z = file.zones[i];
    if (z.side != side) continue;
    const Frame f = FrameOfShape(arm, axis, z.shape);
    const int made = PlaceZone(z, f, s, res + n, room - n);
    for (int k = 0; k < made; ++k) src[n + k] = i;
    if (i == file.sel && made > 0 && sel != nullptr) {
      sel->ok = true;
      sel->at = (res[n].a + res[n].b) * 0.5f;
      sel->frame = f;
    }
    n += made;
  }
  return n;
}



inline std::string HandZonesJson(int n, int sel, const Sel& s) {
  char t[80];
  std::snprintf(t, sizeof(t), "\"handzones\":{\"n\":%d,\"sel\":%d,", n, sel);
  return t + SelJson(s) + "},";
}

// ---- the gun's own shapes ----

inline bool ParseGunShapes(const std::string& text, GunFile* res) {
  const auto root = evph::Parse(text);
  return root != nullptr && GunShapesFrom(*root, res);
}

inline bool GunShapesFrom(const evph::Node& v, GunFile* res) {
  GunFile f;
  f.sel = static_cast<int>(Num(v, "sel", -1.0f));
  if (const Val* guns = v.Kid("guns"); guns != nullptr && guns->kind == Val::Obj)
    for (const auto& kv : guns->kids) {
      const std::string& name = kv.first;
      const Val& list = *kv.second;
      if (list.kind != Val::List) continue;
      std::vector<GunShape>& l = f.guns[name];
      for (const auto& zp : list.list) {
        const Val& z = *zp;
        if (z.kind != Val::Obj || static_cast<int>(l.size()) >= kGunShapesMax) continue;
        GunShape s;
        if (const Val* on = z.Kid("on"); on != nullptr && on->kind == Val::Str) s.on = on->str;
        ShapeOf(z, kGunLenMax, 0.01f, kGunRMax, &s.z);
        l.push_back(std::move(s));
      }
    }
  *res = std::move(f);
  return true;
}


inline int PlaceGunShape(const GunShape& s, const Frame& f, float size, fm::Tube* res, int room) {
  if (room <= 0) return 0;
  const Signs own;
  const Zone& z = s.z;
  const fm::V c = f.o + InFrame(f, z.off * size, own);
  const float cy = std::cos(z.yaw), sy = std::sin(z.yaw), cp = std::cos(z.pitch), sp = std::sin(z.pitch);
  const fm::V half = InFrame(f, fm::V{sy * cp, sp, cy * cp}, own) * (z.len * size * 0.5f);
  int n = 0;
  res[n++] = {c - half, c + half, z.r * size};
  for (int k = 0; k < z.nodes && n < room; ++k) {
    const fm::V at = c + InFrame(f, z.node[k].off * size, own);
    res[n++] = {at, at, z.node[k].r * size};
  }
  return n;
}

inline std::string GunShapesJson(const std::string& gun, const std::string& joints, int n, int sel, const Sel& s, const fm::Gaps* gaps) {
  char t[120];
  std::snprintf(t, sizeof(t), "\",\"n\":%d,\"sel\":%d,", n, sel);
  std::string o = "\"gunshapes\":{\"gun\":\"" + gun + "\",\"joints\":\"" + joints + t + SelJson(s);
  if (gaps != nullptr)
    for (int h = 0; h < 2; ++h) {
      const char side = h == 0 ? 'l' : 'r';
      std::snprintf(t, sizeof(t), ",\"%c_mm\":[", side);
      o += t;
      for (int f = 0; f < fm::FINGERS; ++f) {
        std::snprintf(t, sizeof(t), f ? ",%.1f" : "%.1f", (gaps[h].with[f] < 0 ? 0.999f : gaps[h].gap[f]) * 1000.0f);
        o += t;
      }
      std::snprintf(t, sizeof(t), "],\"%c_with\":[%d,%d,%d,%d,%d]", side, gaps[h].with[0], gaps[h].with[1], gaps[h].with[2], gaps[h].with[3], gaps[h].with[4]);
      o += t;
    }
  return o + "},";
}

// ---- the body and the world ----

inline int JointOf(const std::string& name) {
  static const char* const kNames[kBodyJoints] = {"Head",       "Neck_0",     "Spine_2", "Spine_0", "Hip",    "L_Shoulder", "R_Shoulder", "L_UpperArm",
                                                  "R_UpperArm", "L_Thigh",    "R_Thigh", "L_Shin",  "R_Shin", "L_Foot",     "R_Foot"};
  for (int i = 0; i < kBodyJoints; ++i)
    if (name == kNames[i]) return i;
  return -1;
}

inline std::string Solid::Key() const {
  char t[60];
  std::snprintf(t, sizeof(t), "%.4f %.4f %.4f", made.x, made.y, made.z);
  return t;
}

inline bool ParseSolids(const std::string& text, SolidFile* res) {
  const auto root = evph::Parse(text);
  return root != nullptr && SolidsFrom(*root, res);
}

inline bool SolidsFrom(const evph::Node& v, SolidFile* res) {
  SolidFile f;
  f.sel = static_cast<int>(Num(v, "sel", -1.0f));
  if (const Val* list = v.Kid("spheres"); list != nullptr && list->kind == Val::List)
    for (const auto& zp : list->list) {
      const Val& z = *zp;
      if (z.kind != Val::Obj || static_cast<int>(f.shapes.size()) >= kSolidShapes) continue;
      Solid s;
      if (const Val* on = z.Kid("on"); on != nullptr && on->kind == Val::Str) {
        s.world = on->str == "world";
        s.joint = s.world ? -1 : JointOf(on->str);
      }
      s.made = {Num(z, "wx", 0.0f), Num(z, "wy", 0.0f), Num(z, "wz", 0.0f)};
      ShapeOf(z, kSolidLenMax, 0.03f, kSolidRMax, &s.z, kSolidRMin);
      f.shapes.push_back(std::move(s));
    }
  *res = std::move(f);
  return true;
}

inline int PlaceSolid(const Zone& z, const Frame& f, fm::Tube* res, int room) {
  GunShape s;
  s.z = z;
  return PlaceGunShape(s, f, 1.0f, res, room);
}

inline fm::V PushOut(const fm::Tube* tube, int n, fm::V centre, float r, float* deep) {
  fm::V best{0, 0, 0};
  *deep = 0.0f;
  for (int i = 0; i < n; ++i) {
    const fm::Tube& t = tube[i];
    const fm::V d = t.b - t.a;
    const float l2 = fm::dot(d, d);
    const float k = l2 > 1e-10f ? Clamp(fm::dot(centre - t.a, d) / l2, 0.0f, 1.0f) : 0.0f;
    const fm::V res = centre - (t.a + d * k);
    const float dist = fm::len(res), depth = r + t.r - dist;
    if (depth > *deep && dist > kTiny) {
      *deep = depth;
      best = res * (depth / dist);
    }
  }
  return best;
}



inline std::string WriteKept(const std::vector<Kept>& all) {
  std::string o;
  for (const Kept& k : all) {
    o += k.level + "\t" + k.key + "\t";
    const fm::V v[4] = {k.f.o, k.f.x, k.f.y, k.f.z};
    char t[80];
    for (int i = 0; i < 4; ++i) {
      std::snprintf(t, sizeof(t), i < 3 ? "%.5f %.5f %.5f " : "%.5f %.5f %.5f\n", v[i].x, v[i].y, v[i].z);
      o += t;
    }
  }
  return o;
}

inline std::vector<Kept> ReadKept(const std::string& text) {
  std::vector<Kept> all;
  for (size_t at = 0; at < text.size();) {
    size_t end = text.find('\n', at);
    if (end == std::string::npos) end = text.size();
    const std::string line = text.substr(at, end - at);
    at = end + 1;
    const size_t a = line.find('\t'), b = a == std::string::npos ? a : line.find('\t', a + 1);
    if (b == std::string::npos) continue;
    Kept k;
    k.level = line.substr(0, a);
    k.key = line.substr(a + 1, b - a - 1);
    fm::V* v[4] = {&k.f.o, &k.f.x, &k.f.y, &k.f.z};
    float n[12];
    if (std::sscanf(line.c_str() + b + 1, "%f %f %f %f %f %f %f %f %f %f %f %f", n, n + 1, n + 2, n + 3, n + 4, n + 5, n + 6, n + 7, n + 8, n + 9, n + 10, n + 11) != 12) continue;
    for (int i = 0; i < 4; ++i) *v[i] = {n[3 * i], n[3 * i + 1], n[3 * i + 2]};
    all.push_back(std::move(k));
  }
  return all;
}

inline std::string SolidsJson(int n, int shapes, int world_near, int sel, const Sel& s, const float push_mm[2]) {
  char t[300];
  std::snprintf(t, sizeof(t), "\"solids\":{\"n\":%d,\"shapes\":%d,\"world_near\":%d,\"sel\":%d,\"sel_ok\":%s,\"sel_at\":[%.4f,%.4f,%.4f],\"push_mm\":[%.1f,%.1f]},",
                n, shapes, world_near, sel, s.ok ? "true" : "false", s.at.x, s.at.y, s.at.z, push_mm[0], push_mm[1]);
  return t;
}

}  // namespace spheres
}  // namespace evph
