// evp_half_body.h -- the Body tab's file (body.json) and its sums, for every game: each part's length, width and size in
// percent, what each number does to a limb's bones, and what an arm solve has to be told first.
//
// LIFTED, not rewritten, from The Darkness's port (the-darkness-vr dev-archive/port-project/src/vr_body_logic.*, 2026-12-28,
// DRK-039, run on the pretend headset there) by tools/lift_collision.py; only the json reader and the namespace changed. Its
// tests came with it (evp_half_body_test.cpp). What follows is the port's own text: "the port", "Jackie" and "vr_body.cpp"
// are The Darkness's; a game on the half does the same two steps from its own bones (docs/SHARED-HALF.md, section 6).
//
// The Darkness VR: Enhanced VR Presence's Body tab on the port, the rules (2026-12-28, DRK-039). Pure logic, no SDK;
// vr_body.cpp reads body.json and writes Jackie's bones, tests/body/ covers this.
//
// Tefa, 2026-12-28: "please work on bringing full functionality of EVP to the darkness".
//
// THE FILE is Village's: {"joints": {"L_UpperArm": {"length": 10, "width": -5, "size": 0}, ...}}, each number a change
// in percent, -50 .. 50, 0 = as the game made it. Parts: Shoulder, UpperArm, Forearm, Hand, Thigh, Shin, each L_ / R_.
//
// WHAT EACH NUMBER DOES (Village's sums, bodyposer.cpp along() / across()):
//   along an arm bone  = (1 + length) * (1 + size)      the bone longer: build 2 (2026-12-28), needs the arm solve told
//   across a limb bone = (1 + width) * (1 + size)       thicker, nothing below it moves
//   a hand             = (1 + size), all ways, with its fingers; the weapon keeps its own size
//   the shoulder       = (1 + length) on the way from the collar's joint to the arm's
// (Build 1 counted a limb's SIZE across only.) A LEG takes a width only, here and in Village: a leg's length or size in
// the file is not done (NotYet counts them).
//
// THE SUMS. The engine composes  world[b] = (turn by local[b] about b's bind pivot) * world[parent]  with row vectors
// (v' = v * M), locals in the model's bind axes (vr_hand_poser_link.cpp). A scale S laid BEFORE a bone's local
// (local' = S * local) scales that bone's own points about its pivot, in the bind pose's axes; its children would
// inherit it, so each child's local is followed by the inverse (child' = child * S^-1). For a chain root - middle - end:
//   root' = Sr * root,   middle' = Sm * middle * Sr^-1,   end' = Se * end * Sm^-1,   a kept child' = child * Se^-1
// Sr scales by `along` on the line root -> middle and by `across` square to it: the middle's pivot lies on that line, so
// it moves out by exactly `along` and no further word is needed for it. A local's row 3 is MINUS the bone's own movement
// in the same axes [inferred-static 2026-12-28, engine-research/2026-12-28-reader-body-lengths-where-from.md].
//
// THE SOLVE. The game's arm solve measures the arm as it stands, so it has to be shown the longer one first and the
// stretch above laid on after it. MovesOf gives the four steps both halves use (vr_body.cpp, BeforeSolve / Apply).
#pragma once

#include <cmath>
#include <cstring>
#include <string>

#include "evp_half_files.h"

namespace evph {
namespace limbs {

enum Part : int { kShoulder, kUpper, kFore, kHand, kThigh, kShin, kParts };
constexpr float kPctMax = 50.0f;             // Village's PCT_MAX: every number is held to -50 .. 50 percent

struct Tune { float length = 0.0f, width = 0.0f, size = 0.0f; };
struct Body {
  Tune t[2][kParts];                         // [0] the file's L_ parts, [1] its R_ parts
  int not_done = 0;                          // numbers in the file no build does: a leg's length or size
};

// body.json's text. False = not a whole object (caught half-written): keep what was read before.
bool Parse(const std::string& text, Body* res);
// ... the same from a file's root already read (the half reads every file once)
bool From(const Node& root, Body* res);

// The factor ACROSS a part's bone (1 = the game's own). The hand's is its whole size.
float Across(const Tune& t, Part p);
// The factor ALONG a part's bone: the arm's three lengths; 1 for a hand and a leg.
float Along(const Tune& t, Part p);
// How many numbers of the file ask for something the port does not do (a leg's length or size).
int NotYet(const Body& b);

// One limb's factors, all 1 = the game's own.
struct Factors {
  float before = 1.0f;                             // the shoulder: the way from the parent's joint to the root's
  float along_root = 1.0f, across_root = 1.0f;     // the upper arm / the thigh
  float along_mid = 1.0f, across_mid = 1.0f;       // the forearm / the shin
  float end_size = 1.0f;                           // the hand
  bool Lengths() const { return before != 1.0f || along_root != 1.0f || along_mid != 1.0f; }   // a joint moves: the solve must know
  bool Any() const { return Lengths() || across_root != 1.0f || across_mid != 1.0f || end_size != 1.0f; }
};
// One side's arm (shoulder, upper arm, forearm, hand) or leg (thigh, shin) out of the file.
Factors ArmOf(const Tune t[kParts]);
Factors LegOf(const Tune t[kParts]);

// The row-vector 3x3 that scales by `along` on the unit line d and by `across` square to it.
void ScaleRows(const float d[3], float along, float across, float s[3][3]);
void Mul(const float a[3][3], const float b[3][3], float res[3][3]);   // out = a * b (out may not be a or b)
void Through(const float v[3], const float m[3][3], float res[3]);     // out = v * m (out may not be v)

// How far each joint moves, in the bind pose's axes. Pivots are the bones' bind pivots (model axes).
struct Moves {
  float root[3];      // the root's joint, away from the parent's (the shoulder)
  float mid[3];       // the middle's joint, along the root's bone
  float end[3];       // the end's joint, along the middle's bone
  float keep[3];      // the kept child's joint (the grip point), away from the end's: a bigger hand holds it further out
};
void MovesOf(const float p_parent[3], const float p_root[3], const float p_mid[3], const float p_end[3],
             const float p_keep[3], const Factors& f, Moves* res);

// A chain's three locals (rows; only the 3x3) scaled in place.
struct Chain { float root[3][3], mid[3][3], end[3][3]; };
void ScaleChain(const float p_root[3], const float p_mid[3], const float p_end[3], const Factors& f, Chain* io);
// A child of the end bone that keeps its own size (the weapon's bone on a hand): child' = child * (1 / end_size). Its
// movement (row 3) is measured in the hand's axes, so it shrinks by the same: the weapon stays where it was.
void KeepSize(float end_size, float child[3][3], float move[3]);


// ---- the sums (vr_body_logic.cpp) ----

namespace detail {

constexpr float kPct = 100.0f;
constexpr float kTiny = 1e-6f;
const char* const kPartName[kParts] = {"Shoulder", "UpperArm", "Forearm", "Hand", "Thigh", "Shin"};
// Village's own table (bodyposer.cpp): which numbers a part takes at all
const bool kTakesLength[kParts] = {true, true, true, false, false, false};
const bool kTakesWidth[kParts] = {false, true, true, false, true, true};
const bool kTakesSize[kParts] = {false, true, true, true, false, false};
const bool kLeg[kParts] = {false, false, false, false, true, true};   // no length and no size for these in any build

inline float Pct(const Node& o, const char* key) {
  const float v = static_cast<float>(o.Number(key, 0.0));
  return v < -kPctMax ? -kPctMax : v > kPctMax ? kPctMax : v;
}
inline void Line(const float a[3], const float b[3], float d[3]) {   // the unit line a -> b; +X when they are one point
  float l = 0.0f;
  for (int i = 0; i < 3; ++i) { d[i] = b[i] - a[i]; l += d[i] * d[i]; }
  l = std::sqrt(l);
  if (l < kTiny) { d[0] = 1.0f; d[1] = d[2] = 0.0f; return; }
  for (int i = 0; i < 3; ++i) d[i] /= l;
}

}  // namespace detail
using namespace detail;

inline bool Parse(const std::string& text, Body* res) {
  const auto root = evph::Parse(text);
  return root != nullptr && From(*root, res);
}

inline bool From(const Node& v, Body* res) {
  Body b;
  const Node* joints = v.Kid("joints");
  for (int s = 0; s < 2; ++s)
    for (int p = 0; p < kParts; ++p) {
      const std::string name = std::string(s == 0 ? "L_" : "R_") + kPartName[p];
      const Node* j = joints != nullptr ? joints->Kid(name) : nullptr;
      if (j == nullptr || j->kind != Node::Obj) continue;
      if (kTakesLength[p]) b.t[s][p].length = Pct(*j, "length");
      if (kTakesWidth[p]) b.t[s][p].width = Pct(*j, "width");
      if (kTakesSize[p]) b.t[s][p].size = Pct(*j, "size");
      if (kLeg[p]) b.not_done += (Pct(*j, "length") != 0.0f ? 1 : 0) + (Pct(*j, "size") != 0.0f ? 1 : 0);
    }
  *res = b;
  return true;
}

inline float Across(const Tune& t, Part p) {
  return (kTakesWidth[p] ? 1.0f + t.width / kPct : 1.0f) * (kTakesSize[p] ? 1.0f + t.size / kPct : 1.0f);
}

inline float Along(const Tune& t, Part p) {   // Village's along(): the hand's size is its own business, not a length
  return (kTakesLength[p] ? 1.0f + t.length / kPct : 1.0f) * (kTakesSize[p] && p != kHand ? 1.0f + t.size / kPct : 1.0f);
}

inline int NotYet(const Body& b) { return b.not_done; }

inline Factors ArmOf(const Tune t[kParts]) {
  Factors f;
  f.before = Along(t[kShoulder], kShoulder);
  f.along_root = Along(t[kUpper], kUpper);
  f.across_root = Across(t[kUpper], kUpper);
  f.along_mid = Along(t[kFore], kFore);
  f.across_mid = Across(t[kFore], kFore);
  f.end_size = Across(t[kHand], kHand);
  return f;
}

inline Factors LegOf(const Tune t[kParts]) {
  Factors f;
  f.across_root = Across(t[kThigh], kThigh);
  f.across_mid = Across(t[kShin], kShin);
  return f;
}

inline void ScaleRows(const float d[3], float along, float across, float s[3][3]) {
  // across * I + (along - across) * d d^T: symmetric, so rows and columns are the same thing
  for (int i = 0; i < 3; ++i)
    for (int j = 0; j < 3; ++j) s[i][j] = (i == j ? across : 0.0f) + (along - across) * d[i] * d[j];
}

inline void Mul(const float a[3][3], const float b[3][3], float res[3][3]) {
  for (int i = 0; i < 3; ++i)
    for (int j = 0; j < 3; ++j) res[i][j] = a[i][0] * b[0][j] + a[i][1] * b[1][j] + a[i][2] * b[2][j];
}

inline void Through(const float v[3], const float m[3][3], float res[3]) {
  for (int j = 0; j < 3; ++j) res[j] = v[0] * m[0][j] + v[1] * m[1][j] + v[2] * m[2][j];
}

inline void MovesOf(const float p_parent[3], const float p_root[3], const float p_mid[3], const float p_end[3],
             const float p_keep[3], const Factors& f, Moves* res) {
  for (int i = 0; i < 3; ++i) {
    res->root[i] = (f.before - 1.0f) * (p_root[i] - p_parent[i]);
    res->mid[i] = (f.along_root - 1.0f) * (p_mid[i] - p_root[i]);
    res->end[i] = (f.along_mid - 1.0f) * (p_end[i] - p_mid[i]);
    res->keep[i] = (f.end_size - 1.0f) * (p_keep[i] - p_end[i]);
  }
}

inline void ScaleChain(const float p_root[3], const float p_mid[3], const float p_end[3], const Factors& f, Chain* io) {
  float dr[3], dm[3];
  Line(p_root, p_mid, dr);
  Line(p_mid, p_end, dm);
  float sr[3][3], sr_inv[3][3], sm[3][3], sm_inv[3][3], t[3][3], res[3][3];
  ScaleRows(dr, f.along_root, f.across_root, sr);
  ScaleRows(dr, 1.0f / f.along_root, 1.0f / f.across_root, sr_inv);
  ScaleRows(dm, f.along_mid, f.across_mid, sm);
  ScaleRows(dm, 1.0f / f.along_mid, 1.0f / f.across_mid, sm_inv);
  Mul(sr, io->root, res);                       // root' = Sr * root
  std::memcpy(io->root, res, sizeof(res));
  Mul(sm, io->mid, t);                          // middle' = Sm * middle * Sr^-1
  Mul(t, sr_inv, res);
  std::memcpy(io->mid, res, sizeof(res));
  Mul(io->end, sm_inv, t);                      // end' = Se * end * Sm^-1, Se = end_size * I
  for (int i = 0; i < 3; ++i)
    for (int j = 0; j < 3; ++j) io->end[i][j] = f.end_size * t[i][j];
}

inline void KeepSize(float end_size, float child[3][3], float move[3]) {
  for (int i = 0; i < 3; ++i) {
    for (int j = 0; j < 3; ++j) child[i][j] /= end_size;
    move[i] /= end_size;
  }
}

}  // namespace limbs
}  // namespace evph
