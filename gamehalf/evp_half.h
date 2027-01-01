// evp_half.h -- the game's half of Enhanced VR Presence, ONE copy for every game (2027-01-01, HR-055).
//
// Until now each game wrote this half again (Village's plugin, The Darkness's port, Silent Hill 2's plugin, Fallout's
// add-on, the Ashes engine). The same code five times: the folder, the freshness rule, the small json, zones.json,
// tracks.json, the pose files' names, the state file. This header is that part, once. A game takes it in UNCHANGED and
// fills in one short list (struct Game below): where the head, the hands, the gun and its parts are, and how a hand,
// a part and a finger are placed. docs/SHARED-HALF.md is the design; docs/PORTING.md has every file's format.
//
// Plain C++17, no engine types, no Windows types: it builds into a plugin, a port and an engine we build ourselves.
// One caller: Half::Tick(seconds) from ONE thread (the game's frame, or a thread of the game part's own; then the
// game's answers must be safe to ask from that thread).
//
// Axes, the same everywhere in this file: metres; the ROOM is +Y up; a gun's own axes are +x = to the gun's LEFT,
// y = up, z = forward (the app's meaning, measured in Village 2026-11-08). A turn is x y z w.
#pragma once

#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <filesystem>
#include <fstream>
#include <map>
#include <memory>
#include <sstream>
#include <string>
#include <system_error>
#include <vector>

#include "evp_half_files.h"
#include "evp_half_shapes.h"

namespace evph
{
	// ---- the settings table --------------------------------------------------------------------------------------------
	const double kPollSec = 0.05;		// how often the app's files are looked at
	const double kStateSec = 0.25;		// how often evp_state.json is written
	const double kStaleSec = 2.0;		// an evp.json older than this = the app is gone: everything is given back
	const double kOpenStaleSec = 3.0;	// zones_open.json older than this = no row open
	const double kEaseSec = 0.12;		// a finger pose blends in over this (Village's time)
	const int kSteps = 60;				// a move's frames
	const char* const kFree = "free";				// the spot of a hand on the gun's side that is in no zone (a zone of its own)
	const char* const kEmptyHand = "empty hand";	// the spot of a hand with no gun out
	const char* const kNoGun = "no gun";
	const char* const kTriggerPulled = "trigger pulled";

	// ---- places ----------------------------------------------------------------------------------------------------------
	struct Pose
	{
		bool ok = false;
		Vec3 p;
		double q[4] = { 0, 0, 0, 1 };
	};
	inline Vec3 Turned(const double q[4], const Vec3& v)
	{
		const double x = q[0], y = q[1], z = q[2], w = q[3];
		const double tx = 2 * (y * v.z - z * v.y), ty = 2 * (z * v.x - x * v.z), tz = 2 * (x * v.y - y * v.x);
		return { v.x + w * tx + (y * tz - z * ty), v.y + w * ty + (z * tx - x * tz), v.z + w * tz + (x * ty - y * tx) };
	}
	inline Vec3 TurnedBack(const double q[4], const Vec3& v) { const double c[4] = { -q[0], -q[1], -q[2], q[3] }; return Turned(c, v); }
	// a point in a pose's own axes, out into the pose's space; and back in
	inline Vec3 Out(const Pose& of, const Vec3& local) { return of.p + Turned(of.q, local); }
	inline Vec3 In(const Pose& of, const Vec3& world) { return TurnedBack(of.q, world - of.p); }

	// ---- what a game says about the gun in hand ---------------------------------------------------------------------------
	enum Side { Left = 0, Right = 1 };

	// One row of the app's Grip zones tab. The game gives the built-in numbers; zones.json lays the app's over them.
	struct ZoneDef
	{
		std::string row;			// the row's key: "grip", "part", "well", "mag", "slide-left" ... (zones.json's key, Village's words)
		std::string spot;			// the hand's spot word there, for the pose files ("front grip", "slide", "magazine" ...)
		std::string part;			// "" = it rides the gun; else the moving part it rides (the game's own name for it)
		Vec3 at;					// its middle, in the gun's axes (or the part's, see Game::Part), metres
		double r = 0.10;			// its size
		std::string move;			// "" = the hand only holds there; else the move the row has ("slide-rack", "mag-pull" ...)
		std::string moveTitle;		// the band's title for it
		int side = Left;			// the hand that goes there
	};

	// Where the app has a hand: handed to the game, which swaps the hand's SOURCE with it (PORTING.md item 12).
	struct Hold
	{
		std::string row, spot;
		Vec3 inGun;					// the hand's place in the gun's axes
		double turnDeg[3] = { 0, 0, 0 };	// a move's turn at this frame, about the gun's x y z
		Pose room;					// the same place in the room (ok = the gun's room pose was known)
		bool grip = false;			// the app's grip button for that hand
		double depth = 1;			// 0 at the zone's edge .. 1 at its middle (the grip animation zone's "how far along")
	};

	// What the app says about a shot (the Timings tab).
	struct FireSay { bool fire = false; double seq = 0, frame = 0, slow = 0; };

	// The tabs a game part can answer. A game names what it has; the state file's "tabs" is made from it.
	enum Cap : unsigned
	{
		CapZones = 1, CapPoses = 2, CapWeapon = 4, CapHolsters = 8, CapTimings = 16, CapFreeze = 32, CapBody = 64, CapCollision = 128, CapGame = 256, CapSpheres = 512,
	};

	// ---- THE SHORT LIST A GAME FILLS IN ---------------------------------------------------------------------------------
	// Everything has a "does nothing" default, so a new game starts with the first four and grows a tab at a time.
	struct Game
	{
		virtual ~Game() {}
		// who
		virtual const char* Id() const = 0;						// "the-darkness", "hard-reset-redux"
		virtual const char* Engine() const { return ""; }
		virtual unsigned Caps() const = 0;						// Cap bits: the tabs answered

		// WHERE things are, in the room
		virtual bool Head(Pose* kept, Pose* real) = 0;			// kept = the head the game uses; real = as the headset says (they differ while flying)
		virtual bool Gun(unsigned* number, std::string* name, Pose* room) = 0;	// false or number 0 = no gun out; room in the gun's axes as above
		virtual bool Hand(int side, Pose* room) = 0;
		virtual void Zones(std::vector<ZoneDef>* out) {}		// the rows of the gun in hand, built-in numbers
		virtual bool Part(const std::string& part, Pose* inGun, double* pulled) { return false; }	// a moving part now: its place in the gun's axes, 0..1 pulled
		virtual bool Docked(int side, std::string* row) { return false; }	// the game's own "this hand is on that row" (else the half decides by the zones)
		virtual double Trigger(int side) { return 0; }			// 0..1

		// HOW things are placed
		virtual void Fly(bool on) {}							// the head must not walk the body while on
		virtual void HoldHand(int side, const Hold* hold) {}	// null = the hand back to its controller
		virtual void PullPart(const std::string& part, bool on, double pulled) {}	// the app pulls a part (0..1); off = the game's own again
		virtual bool Fingers(int side, double out[45]) { return false; }	// as drawn: Index 1-3, Middle, Ring, Pinky, Thumb; the game's own local angles
		virtual void SetFingers(int side, const double* a45, const bool* has15) {}	// null = the game's own fingers again
		virtual void ShowZone(const ZoneDef* zone, const Shape* shape, const Pose* gunRoom) {}	// the open row's shape to draw; null = none
		virtual void Fire(const FireSay& say) {}
		virtual std::string MoreState() { return ""; }			// extra keys for the state file, ready as json ("key":value, ...,)
		virtual void Log(const std::string& line) {}
	};

	// ---- zones.json ------------------------------------------------------------------------------------------------------
	// Per gun number over "default" over the game's built-in numbers. x y z count together once any is set; r by itself.
	// NEW (RE8-370, an extension older game parts step over): a row may carry "nodes": [ {"x","y","z","r"} ... ] and
	// "links": [ [0,1], ... ]: its shape as nodes joined by links (see evp_half_shapes.h). And (RE8-369) "anim": the same
	// two lists for the row's grip animation zone, which rides the row's PART.
	inline bool ReadShape(const Node* row, const char* nodesKey, const char* linksKey, Shape* out)
	{
		const Node* nodes = row ? row->Kid(nodesKey) : nullptr;
		if (nodes == nullptr || nodes->kind != Node::List || nodes->list.empty()) return false;
		Shape s;
		for (const auto& n : nodes->list)
		{
			if (n->kind != Node::Obj || (int)s.nodes.size() >= kNodesMax) continue;
			s.nodes.push_back({ { n->Number("x", 0), n->Number("y", 0), n->Number("z", 0) }, std::max(0.002, n->Number("r", 0.03)) });
		}
		const Node* links = row->Kid(linksKey);
		if (links && links->kind == Node::List)
			for (const auto& l : links->list)
			{
				double ab[2];
				if (!Numbers(l.get(), 2, ab)) continue;
				const int a = (int)ab[0], b = (int)ab[1];
				if (a >= 0 && b >= 0 && a != b && a < (int)s.nodes.size() && b < (int)s.nodes.size()) s.links.push_back({ a, b });
			}
		if (s.nodes.empty()) return false;
		*out = s;
		return true;
	}

	struct ZoneNow
	{
		ZoneDef def;
		Vec3 at;				// the middle after zones.json
		double r = 0.1;
		bool tuned = false;		// zones.json had a say (the app's "fitted" means something else: the row can be used on this gun)
		Shape shape;			// the grip zone's shape about `at` (one node = the plain sphere)
		bool hasAnim = false;
		Shape anim;				// the grip animation zone about the part's middle
	};

	inline ZoneNow Merged(const ZoneDef& def, const Node* zonesRoot, unsigned gun, const std::string& fileKey)
	{
		ZoneNow z;
		z.def = def; z.at = def.at; z.r = def.r;
		const Node* layers[2] = { nullptr, nullptr };
		if (zonesRoot)
		{
			const Node* d = zonesRoot->Kid("default");
			const Node* g = zonesRoot->Kid(std::to_string(gun));
			layers[0] = d ? d->Kid(fileKey) : nullptr;
			layers[1] = g ? g->Kid(fileKey) : nullptr;
		}
		bool shaped = false;
		for (const Node* l : layers)
		{
			if (l == nullptr || l->kind != Node::Obj) continue;
			if (l->Kid("x") || l->Kid("y") || l->Kid("z")) { z.at = { l->Number("x", 0), l->Number("y", 0), l->Number("z", 0) }; z.tuned = true; }
			if (l->Kid("r")) { z.r = std::max(0.005, l->Number("r", z.r)); z.tuned = true; }
			Shape s;
			if (ReadShape(l, "nodes", "links", &s)) { z.shape = s; shaped = true; z.tuned = true; }
			if (ReadShape(l, "anim", "anim_links", &s)) { z.anim = s; z.hasAnim = true; }
		}
		if (!shaped) z.shape = Ball(z.r);
		return z;
	}

	// ---- tracks.json -----------------------------------------------------------------------------------------------------
	struct Key { double at = 0; double pos[3] = { 0, 0, 0 }, rot[3] = { 0, 0, 0 }; };
	inline std::vector<Key> ReadKeys(const Node* tracksRoot, unsigned gun, const std::string& move)
	{
		std::vector<Key> out;
		const Node* g = tracksRoot ? tracksRoot->Kid(std::to_string(gun)) : nullptr;
		const Node* m = g ? g->Kid(move) : nullptr;
		if (m == nullptr) return out;
		const Node* keys = m->Kid("keys");
		if (keys && keys->kind == Node::List)
			for (const auto& k : keys->list)
			{
				Key e;
				const Node* at = k->Kid("at");
				if (at == nullptr || at->kind != Node::Num || !Numbers(k->Kid("pos"), 3, e.pos)) continue;
				e.at = at->num;
				if (!Numbers(k->Kid("rot"), 3, e.rot)) e.rot[0] = e.rot[1] = e.rot[2] = 0;
				out.push_back(e);
			}
		if (out.empty())		// the first form: a start and an end, straight
		{
			Key a, b;
			b.at = m->Number("steps", kSteps);
			if (Numbers(m->Kid("start"), 3, a.pos) && Numbers(m->Kid("end"), 3, b.pos)) { out.push_back(a); out.push_back(b); }
		}
		std::sort(out.begin(), out.end(), [](const Key& a, const Key& b) { return a.at < b.at; });
		return out;
	}
	// straight between the keys either side of `step`
	inline Key AtStep(const std::vector<Key>& keys, double step)
	{
		Key o;
		o.at = step;
		if (keys.empty()) return o;
		size_t i = 0;
		while (i + 1 < keys.size() && keys[i + 1].at <= step) i++;
		const Key& a = keys[i];
		const Key& b = keys[i + 1 < keys.size() ? i + 1 : i];
		double t = b.at > a.at ? (step - a.at) / (b.at - a.at) : 0;
		t = t < 0 ? 0 : t > 1 ? 1 : t;
		for (int k = 0; k < 3; ++k) { o.pos[k] = a.pos[k] + (b.pos[k] - a.pos[k]) * t; o.rot[k] = a.rot[k] + (b.rot[k] - a.rot[k]) * t; }
		return o;
	}

	// ---- the pose files --------------------------------------------------------------------------------------------------
	// hand_poser/guns/<name>.json: { "joints": { "L_IndexF1": [a, b, c], ... } }. The angles are the game part's own
	// local angles: the half never looks inside them, it reads back what the app wrote (PORTING.md item 11).
	struct Fingers
	{
		double a[45] = {};
		bool has[15] = {};
		bool any = false;
	};
	inline const char* JointName(int k)		// the state file's order
	{
		static const char* const names[15] = { "IndexF1", "IndexF2", "IndexF3", "MiddleF1", "MiddleF2", "MiddleF3", "RingF1", "RingF2", "RingF3",
			"PinkyF1", "PinkyF2", "PinkyF3", "Thumb1", "Thumb2", "Thumb3" };
		return names[k];
	}
	inline bool ReadFingers(const std::string& text, int side, Fingers* out)
	{
		auto n = Parse(text);
		const Node* joints = n ? n->Kid("joints") : nullptr;
		if (joints == nullptr) return false;
		Fingers f;
		for (int k = 0; k < 15; ++k)
		{
			double v[3];
			if (!Numbers(joints->Kid(std::string(side == Left ? "L_" : "R_") + JointName(k)), 3, v)) continue;
			f.a[k * 3] = v[0]; f.a[k * 3 + 1] = v[1]; f.a[k * 3 + 2] = v[2];
			f.has[k] = true; f.any = true;
		}
		*out = f;
		return f.any;
	}

	// The names tried for a hand, first that exists wins. `frame` < 0 = not on a move.
	//   left / off hand:   "<gun> @ <spot>", then "any gun @ <spot>"        (spot "free" = in no zone: a zone of its own)
	//   right / gun hand:  "<gun> @ trigger pulled" while pulled, then "<gun>"
	//   no gun out:        "no gun @ empty hand"
	inline std::vector<std::string> PoseNames(const std::string& gun, const std::string& spot, bool gunHand, bool triggerPulled)
	{
		std::vector<std::string> out;
		if (gun.empty()) { out.push_back(std::string(kNoGun) + " @ " + kEmptyHand); return out; }
		if (gunHand && spot.empty())
		{
			if (triggerPulled) { out.push_back(gun + " @ " + kTriggerPulled); out.push_back(std::string("any gun @ ") + kTriggerPulled); }
			out.push_back(gun);
			return out;
		}
		const std::string s = spot.empty() ? kFree : spot;
		out.push_back(gun + " @ " + s);
		out.push_back("any gun @ " + s);
		return out;
	}
	// A move's key poses: "<gun> @ <spot> @ <frame>"; frame 0 is the spot's own file.
	inline std::string KeyPoseName(const std::string& gun, const std::string& spot, int frame)
	{
		return frame <= 0 ? gun + " @ " + spot : gun + " @ " + spot + " @ " + std::to_string(frame);
	}
	// A file name may not carry these; the app swaps them for '_' the same way.
	inline std::string SafeName(std::string s)
	{
		for (char& c : s) if (c == '\\' || c == '/' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|') c = '_';
		return s;
	}

	// ---- the half itself -------------------------------------------------------------------------------------------------
	class Half
	{
	public:
		explicit Half(Game& game) : g_(game) {}

		// The folder both sides write (made if it is not there). Call once.
		void SetFolder(const std::string& utf8)
		{
			std::error_code ec;
			dir_ = fs::u8path(utf8);
			fs::create_directories(dir_, ec);
		}
		// zones.json's key for a row, when a game's differs from the row's own (Village: "part" -> "slide")
		void SetFileKey(const std::string& row, const std::string& key) { fileKeys_[row] = key; }

		bool AppHere() const { return here_; }
		bool Fly() const { return fly_; }
		int StateWrites() const { return writes_; }
		const std::vector<ZoneNow>& Zones() const { return zones_; }
		const std::string& Spot(int side) const { return spot_[side]; }
		const std::string& PoseTaken(int side) const { return poseName_[side]; }

		// Every frame (or every few milliseconds from a thread of the game part's own), with a clock in seconds.
		void Tick(double now)
		{
			if (dir_.empty() || now - lastPoll_ < kPollSec) { EaseFingers(now); return; }
			const double dt = lastPoll_ < -1e8 ? 0 : now - lastPoll_;
			lastPoll_ = now;
			(void)dt;
			ReadSay();
			ReadGun();
			if (zonesFile_.Look(dir_ / "zones.json") || gunChanged_) MergeZones();
			if (tracksFile_.Look(dir_ / "tracks.json") || gunChanged_ || move_ != keysMove_) { keys_ = ReadKeys(tracksFile_.root(), gun_, move_); keysMove_ = move_; }
			ReadOpen();
			PlaceHand();
			PickPoses(now);
			EaseFingers(now);
			gunChanged_ = false;
			if (here_ && now - lastState_ >= kStateSec) { lastState_ = now; if (WriteWhole(dir_ / "evp_state.json", StateJson())) writes_++; }
		}

		// The whole state file's text (public for the tests).
		std::string StateJson()
		{
			std::string out = "{\"game\":\"" + Escaped(g_.Id()) + "\",\"engine\":\"" + Escaped(g_.Engine()) + "\",\"half\":1,\"tabs\":[" + Tabs() + "],";
			char s[400];
			const bool held = puppet_ && holdRow_ >= 0;
			std::snprintf(s, sizeof(s), "\"gun\":%u,\"gunname\":\"%s\",\"puppet\":%s,\"fly\":%s,\"hands\":true,\"lg\":%s,\"mag\":0,\"dock\":%d,\"zone\":\"%s\",",
				gun_, Escaped(gunName_).c_str(), held ? "true" : "false", fly_ ? "true" : "false", held && lg_ ? "true" : "false", held ? 1 : 0,
				held ? Escaped(zones_[holdRow_].def.row).c_str() : "");
			out += s;
			// the move
			std::string rows;
			for (const auto& z : zones_)
			{
				if (z.def.move.empty()) continue;
				rows += std::string(rows.empty() ? "" : ",") + "{\"row\":\"" + Escaped(z.def.row) + "\",\"move\":\"" + Escaped(z.def.move) + "\",\"title\":\"" +
					Escaped(z.def.moveTitle.empty() ? "Part move" : z.def.moveTitle) + "\",\"spot\":\"" + Escaped(z.def.spot) + "\"}";
			}
			std::snprintf(s, sizeof(s), "\"step\":%.2f,\"steps\":%d,\"move\":\"%s\",\"part\":{\"joint\":\"%s\",\"ok\":%s,\"p\":%.4f,\"by\":\"%s\"},",
				held ? step_ : 0.0, kSteps, held ? Escaped(move_).c_str() : "", Escaped(partName_).c_str(), partOk_ ? "true" : "false", partPulled_,
				partByApp_ ? "app" : partPulled_ > 0.001 ? "hand" : "none");
			out += s;
			out += "\"partmoves\":[" + rows + "],";
			// the places
			out += Seven("cam_w", headKept_) + Seven("hmd_room", headKept_) + Seven("fly_w", headReal_) + Seven("gun_w", gunRoom_) + Seven("rhand_w", hand_[Right]) + Seven("lhand_w", hand_[Left]);
			// the hands
			out += "\"lspot\":\"" + Escaped(spot_[Left]) + "\",\"rspot\":\"" + Escaped(spot_[Right]) + "\",\"lpose\":\"" + Escaped(poseName_[Left]) + "\",\"rpose\":\"" + Escaped(poseName_[Right]) + "\",";
			for (int side = 0; side < 2; ++side)
			{
				double a[45];
				if (!g_.Fingers(side, a)) continue;
				out += side == Left ? "\"lj\":[" : "\"rj\":[";
				for (int i = 0; i < 45; ++i) { std::snprintf(s, sizeof(s), "%s%.1f", i ? "," : "", a[i]); out += s; }
				out += "],";
			}
			out += g_.MoreState();
			// the zones
			out += "\"zones\":[";
			bool first = true;
			for (const auto& z : zones_)
			{
				const Vec3 w = gunRoom_.ok ? Out(gunRoom_, Middle(z)) : Vec3{ 0, 0, 0 };
				std::snprintf(s, sizeof(s), "%s{\"id\":\"%s\",\"w\":[%.4f,%.4f,%.4f],\"r\":%.4f,\"fitted\":true,\"tuned\":%s,\"nodes\":%d,\"anim\":%s}", first ? "" : ",", Escaped(z.def.row).c_str(),
					w.x, w.y, w.z, z.r, z.tuned ? "true" : "false", (int)z.shape.nodes.size(), z.hasAnim ? "true" : "false");
				out += s;
				first = false;
			}
			out += "]}\n";
			return out;
		}

		// A zone's middle in the gun's axes now: on its part when it rides one.
		Vec3 Middle(const ZoneNow& z)
		{
			if (z.def.part.empty()) return z.at;
			Pose part; double pulled = 0;
			if (!g_.Part(z.def.part, &part, &pulled) || !part.ok) return z.at;
			return Out(part, z.at);
		}

	private:
		Game& g_;
		fs::path dir_;
		std::map<std::string, std::string> fileKeys_;
		double lastPoll_ = -1e9, lastState_ = -1e9;
		int writes_ = 0;
		// what the app says
		bool here_ = false, fly_ = false, puppet_ = false, lg_ = false;
		std::string zoneSaid_, move_, showHand_, showSpot_, keysMove_;
		double step_ = 0;
		FireSay fire_;
		// the gun
		unsigned gun_ = 0;
		std::string gunName_;
		bool gunChanged_ = false;
		Pose gunRoom_, headKept_, headReal_, hand_[2];
		std::vector<ZoneNow> zones_;
		Watched zonesFile_, tracksFile_;
		std::vector<Key> keys_;
		int openRow_ = -1, holdRow_ = -1;
		std::string partName_;
		bool partOk_ = false, partByApp_ = false;
		double partPulled_ = 0;
		std::string pulledPart_;
		// the hands
		std::string spot_[2], poseName_[2];
		long long poseStamp_[2] = { 0, 0 };
		Fingers target_[2], shown_[2], from_[2];
		double easeFrom_[2] = { -1e9, -1e9 };
		bool fingersOn_[2] = { false, false };

		std::string Tabs()
		{
			static const struct { unsigned bit; const char* key; } all[] = { { CapZones, "zones" }, { CapPoses, "poses" }, { CapWeapon, "weapon" }, { CapHolsters, "holsters" },
				{ CapTimings, "timings" }, { CapFreeze, "freeze" }, { CapBody, "body" }, { CapCollision, "collision" }, { CapGame, "game" }, { CapSpheres, "spheres" } };
			std::string out;
			const unsigned caps = g_.Caps();
			for (const auto& t : all) if (caps & t.bit) out += std::string(out.empty() ? "" : ",") + "\"" + t.key + "\"";
			return out;
		}
		static std::string Seven(const char* key, const Pose& p)
		{
			if (!p.ok) return "";
			char s[220];
			std::snprintf(s, sizeof(s), "\"%s\":[%.4f,%.4f,%.4f,%.5f,%.5f,%.5f,%.5f],", key, p.p.x, p.p.y, p.p.z, p.q[0], p.q[1], p.q[2], p.q[3]);
			return s;
		}

		// evp.json: gone or old = everything given back; half-written = as it was.
		void ReadSay()
		{
			const fs::path file = dir_ / "evp.json";
			const double age = AgeSec(file);
			const bool here = age >= 0 && age <= kStaleSec;
			std::unique_ptr<Node> n;
			if (here)
			{
				std::string text;
				if (ReadAll(file, &text)) n = Parse(text);
				if (!n) { if (!here_) here_ = true; return; }		// not yet: keep what was said
			}
			const bool flyWas = fly_, hereWas = here_;
			here_ = here;
			fly_ = here && n->Yes("fly");
			puppet_ = here && n->Yes("puppet");
			lg_ = here && n->Yes("lg");
			zoneSaid_ = here ? n->Text("zone") : "";
			move_ = here ? n->Text("move") : "";
			step_ = here ? n->Number("step", 0) : 0;
			const Node* show = here ? n->Kid("show_spot") : nullptr;
			showHand_ = show ? show->Text("hand") : "";
			showSpot_ = show ? show->Text("spot") : "";
			FireSay f;
			if (here) { f.fire = n->Yes("fire"); f.seq = n->Number("fire_seq", 0); f.frame = n->Number("fire_frame", 0); f.slow = n->Number("fire_slow", 0); }
			if (f.fire != fire_.fire || f.seq != fire_.seq || f.frame != fire_.frame || f.slow != fire_.slow) { fire_ = f; g_.Fire(f); }
			if (fly_ != flyWas) { g_.Fly(fly_); g_.Log(std::string("[EVP] the app says fly ") + (fly_ ? "ON" : "off")); }
			if (here_ != hereWas) g_.Log(here_ ? "[EVP] the app is there" : "[EVP] the app is gone: everything given back");
		}

		void ReadGun()
		{
			unsigned number = 0;
			std::string name;
			Pose room;
			if (!g_.Gun(&number, &name, &room)) { number = 0; name.clear(); room = Pose(); }
			if (number == 0 && !name.empty()) number = GunNumber(name);
			gunChanged_ = number != gun_;
			gun_ = number; gunName_ = name; gunRoom_ = room;
			headKept_ = Pose(); headReal_ = Pose();
			g_.Head(&headKept_, &headReal_);
			for (int side = 0; side < 2; ++side) { hand_[side] = Pose(); g_.Hand(side, &hand_[side]); }
		}

		void MergeZones()
		{
			std::vector<ZoneDef> defs;
			if (gun_ != 0) g_.Zones(&defs);
			zones_.clear();
			for (const auto& d : defs)
			{
				auto k = fileKeys_.find(d.row);
				zones_.push_back(Merged(d, zonesFile_.root(), gun_, k == fileKeys_.end() ? d.row : k->second));
			}
			openRow_ = holdRow_ = -1;
		}

		int RowIndex(const std::string& row) const
		{
			for (size_t i = 0; i < zones_.size(); ++i) if (zones_[i].def.row == row) return (int)i;
			return -1;
		}

		void ReadOpen()
		{
			int open = -1;
			const fs::path file = dir_ / "zones_open.json";
			const double age = AgeSec(file);
			if (here_ && age >= 0 && age <= kOpenStaleSec)
			{
				std::string text;
				if (ReadAll(file, &text)) { auto n = Parse(text); if (n) open = RowIndex(n->Text("key")); else open = openRow_; }
			}
			if (open == openRow_ && !gunChanged_) return;
			openRow_ = open;
			if (open >= 0) g_.ShowZone(&zones_[open].def, &zones_[open].shape, gunRoom_.ok ? &gunRoom_ : nullptr);
			else g_.ShowZone(nullptr, nullptr, nullptr);
		}

		// The app's hand on a row, a move's frame laid on; and each hand's spot.
		void PlaceHand()
		{
			const int row = puppet_ && gun_ != 0 ? RowIndex(zoneSaid_) : -1;
			if (row != holdRow_ && holdRow_ >= 0 && holdRow_ < (int)zones_.size()) g_.HoldHand(zones_[holdRow_].def.side, nullptr);	// the app changes rows without letting go (item 19)
			holdRow_ = row;
			std::string pull;
			partName_.clear(); partOk_ = false; partByApp_ = false; partPulled_ = 0;
			if (row >= 0)
			{
				const ZoneNow& z = zones_[row];
				const bool moving = !move_.empty() && move_ == z.def.move;
				const double p01 = moving ? std::min(1.0, std::max(0.0, step_ / kSteps)) : 0;
				if (moving && !z.def.part.empty()) { pull = z.def.part; g_.PullPart(pull, true, p01); partByApp_ = true; }
				Hold h;
				h.row = z.def.row; h.spot = z.def.spot; h.grip = lg_;
				const Key k = !move_.empty() ? AtStep(keys_, step_) : Key();
				h.inGun = Middle(z) + Vec3{ k.pos[0], k.pos[1], k.pos[2] };
				for (int i = 0; i < 3; ++i) h.turnDeg[i] = k.rot[i];
				if (gunRoom_.ok) { h.room.ok = true; h.room.p = Out(gunRoom_, h.inGun); for (int i = 0; i < 4; ++i) h.room.q[i] = gunRoom_.q[i]; }
				g_.HoldHand(z.def.side, &h);
			}
			if (pull != pulledPart_) { if (!pulledPart_.empty()) g_.PullPart(pulledPart_, false, 0); pulledPart_ = pull; }
			// the hands again, now that one may have been placed or given back: the state file says where they ARE
			for (int side = 0; side < 2; ++side) { hand_[side] = Pose(); g_.Hand(side, &hand_[side]); }
			// the part the state names: the held row's, else the first row that has one
			for (int pass = 0; pass < 2 && partName_.empty(); ++pass)
				for (size_t i = 0; i < zones_.size(); ++i)
				{
					if (zones_[i].def.part.empty() || (pass == 0 && (int)i != row)) continue;
					Pose pp; double pulled = 0;
					partName_ = zones_[i].def.part;
					partOk_ = g_.Part(partName_, &pp, &pulled);
					partPulled_ = partOk_ ? pulled : 0;
					break;
				}
			// each hand's spot: the row it is held on, the game's own dock, else the zone it is inside, else "free"
			for (int side = 0; side < 2; ++side)
			{
				std::string spot;
				if (gun_ == 0) spot = kEmptyHand;
				else
				{
					std::string dockRow;
					int at = -1;
					if (row >= 0 && zones_[row].def.side == side) at = row;
					else if (g_.Docked(side, &dockRow)) at = RowIndex(dockRow);
					else if (side == Left && hand_[side].ok && gunRoom_.ok) at = Inside(In(gunRoom_, hand_[side].p), side);
					if (at >= 0) spot = zones_[at].def.spot;
					else spot = side == Left ? kFree : (g_.Trigger(side) > 0.5 ? kTriggerPulled : "grip");
				}
				if (!showSpot_.empty() && ((showHand_ == "l" && side == Left) || (showHand_ == "r" && side == Right))) spot = showSpot_;
				spot_[side] = spot;
			}
		}

		// The row whose shape holds the point; of several, the one whose middle is nearest (the nearest-zone rule).
		int Inside(const Vec3& inGun, int side)
		{
			int best = -1;
			double bestD = 1e9;
			for (size_t i = 0; i < zones_.size(); ++i)
			{
				if (zones_[i].def.side != side) continue;
				const Vec3 mid = Middle(zones_[i]);
				if (zones_[i].shape.Distance(inGun - mid) > 0) continue;
				const double d = Length(inGun - mid);
				if (d < bestD) { bestD = d; best = (int)i; }
			}
			return best;
		}

		fs::path PoseFile(const std::string& name) const { return dir_ / "hand_poser" / "guns" / (SafeName(name) + ".json"); }

		// Which file each hand takes; read again when the name or the file changes.
		void PickPoses(double now)
		{
			if (!(g_.Caps() & CapPoses)) return;
			for (int side = 0; side < 2; ++side)
			{
				const bool gunHand = side == Right;
				const bool grip = gunHand && (spot_[side] == "grip" || spot_[side] == kTriggerPulled);
				std::string taken;
				Fingers f;
				// on a move: the key poses either side of the frame, blended
				const bool onMove = holdRow_ >= 0 && zones_[holdRow_].def.side == side && !move_.empty() && move_ == zones_[holdRow_].def.move;
				if (onMove && KeyPoses(side, &f, &taken)) { }
				else
				{
					const auto names = gun_ == 0 ? PoseNames("", "", gunHand, false) : PoseNames(gunName_, grip ? "" : spot_[side], gunHand, spot_[side] == kTriggerPulled);
					for (const auto& n : names)
					{
						std::string text;
						if (ReadAll(PoseFile(n), &text) && ReadFingers(text, side, &f)) { taken = n; break; }
					}
				}
				const long long st = taken.empty() ? 0 : Stamp(PoseFile(taken)) + (long long)(onMove ? step_ * 7919 : 0);
				if (taken == poseName_[side] && st == poseStamp_[side]) continue;
				const bool sameMove = onMove && !poseName_[side].empty() && poseName_[side].rfind(gunName_ + " @ " + spot_[side], 0) == 0;
				poseName_[side] = taken; poseStamp_[side] = st;
				from_[side] = shown_[side];
				target_[side] = f;
				// inside one move only the END of the ease moves, or the fingers wait for the part to stop (step 13's trap)
				if (!sameMove) easeFrom_[side] = now;
				fingersOn_[side] = !taken.empty();
				if (taken.empty()) g_.SetFingers(side, nullptr, nullptr);
			}
		}

		bool KeyPoses(int side, Fingers* out, std::string* taken)
		{
			const std::string& spot = zones_[holdRow_].def.spot;
			int lo = -1, hi = -1;
			Fingers flo, fhi;
			std::vector<int> frames = { 0 };
			for (const auto& k : keys_) if (k.at > 0) frames.push_back((int)(k.at + 0.5));
			for (int fr : frames)
			{
				std::string text;
				Fingers f;
				if (!ReadAll(PoseFile(KeyPoseName(gunName_, spot, fr)), &text) || !ReadFingers(text, side, &f)) continue;
				if (fr <= step_ && fr >= lo) { lo = fr; flo = f; }
				if (fr >= step_ && (hi < 0 || fr < hi)) { hi = fr; fhi = f; }
			}
			if (lo < 0 && hi < 0) return false;
			if (lo < 0) { lo = hi; flo = fhi; }
			if (hi < 0) { hi = lo; fhi = flo; }
			const double t = hi > lo ? (step_ - lo) / (hi - lo) : 0;
			Fingers f;
			for (int k = 0; k < 15; ++k)
			{
				f.has[k] = flo.has[k] || fhi.has[k];
				for (int i = 0; i < 3; ++i)
				{
					const double a = flo.has[k] ? flo.a[k * 3 + i] : fhi.a[k * 3 + i], b = fhi.has[k] ? fhi.a[k * 3 + i] : flo.a[k * 3 + i];
					f.a[k * 3 + i] = a + (b - a) * t;
				}
			}
			f.any = true;
			*out = f;
			*taken = KeyPoseName(gunName_, spot, lo);
			return true;
		}

		void EaseFingers(double now)
		{
			for (int side = 0; side < 2; ++side)
			{
				if (!fingersOn_[side]) continue;
				double t = (now - easeFrom_[side]) / kEaseSec;
				t = t < 0 ? 0 : t > 1 ? 1 : t;
				t = t * t * (3 - 2 * t);
				for (int k = 0; k < 15; ++k)
				{
					shown_[side].has[k] = target_[side].has[k];
					for (int i = 0; i < 3; ++i)
					{
						const double a = from_[side].has[k] ? from_[side].a[k * 3 + i] : target_[side].a[k * 3 + i];
						shown_[side].a[k * 3 + i] = a + (target_[side].a[k * 3 + i] - a) * t;
					}
				}
				g_.SetFingers(side, shown_[side].a, shown_[side].has);
			}
		}
	};
}
