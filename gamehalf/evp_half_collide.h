// evp_half_collide.h -- the shared half's side of the Body tab and the Spheres tab (2027-01-01, step F): body.json,
// handzones.json and solids.json read once for every game, and what the game is told from them.
//
// The sums are The Darkness's, lifted (evp_half_body.h, evp_half_spheres.h). This file is only the part every game wrote
// again around them: reading the three files by the half's file rules, asking the game where an arm's shapes, a body part
// and the room are, telling it what came out, and the state file's pieces. A part of evp_half.h (taken in after struct Game).
//
// WHAT A GAME FILLS IN (struct Game; each has a "does nothing" default):
//   Body          the Body tab's numbers, told when body.json changes. The game lays them on its own bones in two steps, as
//                 The Darkness does: an arm's LENGTHS are shown to its arm solve BEFORE the solve (limbs::MovesOf), the
//                 widths and a hand's size are laid on AFTER the hand is placed (limbs::ScaleChain, limbs::KeepSize).
//   ArmShapes     an arm's 17 shapes and each finger's bending line, in the room: the hand's added spheres ride them.
//   HandSpheres   that arm's added spheres this frame, in the room: the OTHER hand's fingers meet them (fm::measure).
//   BodyJoint     one of the app's fifteen body parts: its place and its right, up and front, in the room.
//   RoomInWorld   where the room stands in the game's world (a player who walks); not filled in = the room is the world.
//   Level         the level's name; a world sphere counts in the level it was made in. "" = not known yet: none placed.
//   PushHand      a hand's target moved out of the deepest shape by this much (room metres), before the game's arm solve.
//
// WHICH STEP RUNS LAST: Half::Tick places the hands (a row's hold, a nudge), THEN this push. A hand that is held on a row
// is not pushed (The Darkness's rule: a docked hand is where the gun is, not where a sphere lets it be).
//
// A WORLD SPHERE is made by the app at a ROOM place ("wx" "wy" "wz"). The first time it is seen its place and the room's
// axes of that moment are turned into the game's world and kept in solids_world.txt beside the app's files, so it stays on
// its wall when the player walks and is there again at the next start. Only places within 8 m of the head are looked at.
#pragma once
// (no variable here is named near, far, in, out or small: a Windows plugin has those as macros)

namespace evph
{
	const char* const kKeptFile = "solids_world.txt";

	inline fm::V ToF(const Vec3& v) { return { (float)v.x, (float)v.y, (float)v.z }; }
	inline Vec3 ToD(const fm::V& v) { return { v.x, v.y, v.z }; }
	// a frame of the room as a frame of the world the room stands in, and back
	inline spheres::Frame FrameToWorld(const spheres::Frame& f, const Pose& room)
	{
		return { ToF(Out(room, ToD(f.o))), ToF(Turned(room.q, ToD(f.x))), ToF(Turned(room.q, ToD(f.y))), ToF(Turned(room.q, ToD(f.z))) };
	}
	inline spheres::Frame FrameToRoom(const spheres::Frame& f, const Pose& room)
	{
		return { ToF(In(room, ToD(f.o))), ToF(TurnedBack(room.q, ToD(f.x))), ToF(TurnedBack(room.q, ToD(f.y))), ToF(TurnedBack(room.q, ToD(f.z))) };
	}
	// the room's own right, up and front at a place (OpenXR: -z is ahead): a world sphere's axes when it is first seen
	inline spheres::Frame RoomAxesAt(const fm::V& at) { return { at, { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, -1 } }; }

	class Collide
	{
	public:
		void UseSolids(bool on) { solidsOn_ = on; }				// a game's own switch (its collide.solids value)
		void SetHandBall(float metres) { handR_ = metres; }		// a hand's ball (Village's 0.035)
		const limbs::Body* Body() const { return haveBody_ ? &body_ : nullptr; }
		Vec3 Push(int side) const { return push_[side]; }
		int SolidTubes() const { return solidN_; }
		const fm::Tube* Solids() const { return solidTube_; }

		// At every look at the files (twenty times a second).
		void Look(Game& g, Files& files, const fs::path& dir)
		{
			const unsigned caps = g.Caps();
			if ((caps & CapBody) && bodyFile_.Look(files, dir / "body.json"))
			{
				limbs::Body b;
				haveBody_ = bodyFile_.root() != nullptr && limbs::From(*bodyFile_.root(), &b);
				body_ = haveBody_ ? b : limbs::Body();
				g.Body(haveBody_ ? &body_ : nullptr);
				g.Log(haveBody_ ? "[EVP] body.json read: " + std::to_string(limbs::NotYet(body_)) + " number(s) no build does (a leg's length or size)" : "[EVP] body.json is gone: the game's own body");
			}
			if ((caps & CapSpheres) && handFile_.Look(files, dir / "handzones.json"))
			{
				hands_ = spheres::HandFile();
				if (handFile_.root() != nullptr) spheres::HandZonesFrom(*handFile_.root(), &hands_);
				g.Log("[EVP] handzones.json: " + std::to_string(hands_.zones.size()) + " sphere(s) on the hands");
			}
			if (caps & (CapSpheres | CapCollision))
			{
				if (solidFile_.Look(files, dir / "solids.json"))
				{
					solids_ = spheres::SolidFile();
					if (solidFile_.root() != nullptr) spheres::SolidsFrom(*solidFile_.root(), &solids_);
					ReadKeptOnce(dir);
					g.Log("[EVP] solids.json: " + std::to_string(solids_.shapes.size()) + " shape(s) on the body and in the world");
				}
				if (keptDirty_ && WriteWhole(dir / kKeptFile, spheres::WriteKept(kept_))) keptDirty_ = false;		// not written: the next look tries again
			}
		}

		// EVERY FRAME, after the hands are placed. hand = the controllers' places; held = a hand that is on a row (not pushed).
		void Step(Game& g, const Pose hand[2], const bool held[2], const Pose& head)
		{
			const unsigned caps = g.Caps();
			// the spheres added on the hands
			handN_ = 0;
			handSel_ = spheres::Sel();
			for (int side = 0; side < 2; ++side)
			{
				int n = 0;
				bool any = false;
				for (const auto& z : hands_.zones) any = any || z.side == side;
				spheres::Signs signs;
				if ((caps & CapSpheres) && any && g.ArmShapes(side, &arm_, axis_, &signs))
				{
					spheres::Sel sel;
					n = spheres::PlaceHand(hands_, side, arm_, axis_, signs, handTube_, handSrc_, fm::EXTRA_MAX, &sel);
					if (sel.ok) handSel_ = sel;
					g.HandSpheres(side, handTube_, handSrc_, n);
				}
				else if (handHad_[side]) g.HandSpheres(side, nullptr, nullptr, 0);		// told once that they are gone
				handHad_[side] = n > 0;
				handN_ += n;
			}
			// the body's and the world's shapes
			solidN_ = 0;
			worldNear_ = 0;
			solidSel_ = spheres::Sel();
			if ((caps & (CapSpheres | CapCollision)) && solidsOn_ && !solids_.shapes.empty())
			{
				Pose room;
				const bool moves = g.RoomInWorld(&room) && room.ok;
				const std::string level = g.Level();
				bool asked[spheres::kBodyJoints] = {}, there[spheres::kBodyJoints] = {};
				spheres::Frame joint[spheres::kBodyJoints];
				for (int i = 0; i < (int)solids_.shapes.size() && solidN_ < spheres::kSolidTubes; ++i)
				{
					const spheres::Solid& s = solids_.shapes[i];
					spheres::Frame f;
					if (s.world)
					{
						if (level.empty()) continue;
						f = WorldPlace(g, s, level, moves ? &room : nullptr);
						if (moves) f = FrameToRoom(f, room);
						if (head.ok && fm::len(f.o + f.x * s.z.off.x + f.y * s.z.off.y + f.z * s.z.off.z - ToF(head.p)) > spheres::kSolidNear) continue;
						++worldNear_;
					}
					else
					{
						if (s.joint < 0) continue;
						if (!asked[s.joint]) { asked[s.joint] = true; there[s.joint] = g.BodyJoint(s.joint, &joint[s.joint]); }
						if (!there[s.joint]) continue;
						f = joint[s.joint];
					}
					const int made = spheres::PlaceSolid(s.z, f, solidTube_ + solidN_, spheres::kSolidTubes - solidN_);
					if (i == solids_.sel && made > 0)
					{
						solidSel_.ok = true;
						solidSel_.at = (solidTube_[solidN_].a + solidTube_[solidN_].b) * 0.5f;
						solidSel_.frame = f;
					}
					solidN_ += made;
				}
			}
			for (int side = 0; side < 2; ++side)
			{
				float deep = 0;
				Vec3 push;
				if (solidN_ > 0 && hand[side].ok && !held[side])
				{
					const fm::V way = spheres::PushOut(solidTube_, solidN_, ToF(hand[side].p), handR_, &deep);
					if (deep > 0) push = ToD(way);
				}
				pushMm_[side] = deep * 1000.0f;
				if (deep > 0) g.PushHand(side, &push);
				else if (pushing_[side]) g.PushHand(side, nullptr);
				pushing_[side] = deep > 0;
				push_[side] = push;
			}
		}

		// The state file's pieces: "body", "handzones", "solids" (each with its comma), for the tabs the game answers.
		std::string StateJson(unsigned caps) const
		{
			std::string o;
			if (caps & CapBody)
			{
				char s[420];
				const limbs::Factors al = limbs::ArmOf(body_.t[0]), ar = limbs::ArmOf(body_.t[1]), ll = limbs::LegOf(body_.t[0]), lr = limbs::LegOf(body_.t[1]);
				// an arm: the shoulder, the upper arm along and across, the forearm along and across, the hand; a leg: thigh and shin across
				std::snprintf(s, sizeof(s), "\"body\":{\"file\":%s,\"not_yet\":%d,\"arm_l\":[%.3f,%.3f,%.3f,%.3f,%.3f,%.3f],\"arm_r\":[%.3f,%.3f,%.3f,%.3f,%.3f,%.3f],\"leg_l\":[%.3f,%.3f],\"leg_r\":[%.3f,%.3f]},",
					haveBody_ ? "true" : "false", limbs::NotYet(body_), al.before, al.along_root, al.across_root, al.along_mid, al.across_mid, al.end_size,
					ar.before, ar.along_root, ar.across_root, ar.along_mid, ar.across_mid, ar.end_size, ll.across_root, ll.across_mid, lr.across_root, lr.across_mid);
				o += s;
			}
			if (caps & CapSpheres) o += spheres::HandZonesJson(handN_, hands_.sel, handSel_);
			if (caps & (CapSpheres | CapCollision)) o += spheres::SolidsJson(solidN_, (int)solids_.shapes.size(), worldNear_, solids_.sel, solidSel_, pushMm_);
			return o;
		}

	private:
		Watched bodyFile_, handFile_, solidFile_;
		limbs::Body body_;
		bool haveBody_ = false;
		spheres::HandFile hands_;
		spheres::SolidFile solids_;
		std::vector<spheres::Kept> kept_;			// the world places, in the game's world
		bool keptRead_ = false, keptDirty_ = false, solidsOn_ = true;
		float handR_ = spheres::kSolidHandR;
		// this frame
		fm::Arm arm_;
		fm::V axis_[fm::FINGERS];
		fm::Tube handTube_[fm::EXTRA_MAX], solidTube_[spheres::kSolidTubes];
		int handSrc_[fm::EXTRA_MAX];
		int handN_ = 0, solidN_ = 0, worldNear_ = 0;
		bool handHad_[2] = { false, false }, pushing_[2] = { false, false };
		spheres::Sel handSel_, solidSel_;
		float pushMm_[2] = { 0, 0 };
		Vec3 push_[2];

		// A world shape's place and axes in the game's world: kept, or made now from the room place the app wrote.
		spheres::Frame WorldPlace(Game& g, const spheres::Solid& s, const std::string& level, const Pose* room)
		{
			const std::string key = s.Key();
			for (const spheres::Kept& k : kept_)
				if (k.key == key && k.level == level) return k.f;
			spheres::Kept k;
			k.level = level;
			k.key = key;
			k.f = RoomAxesAt(s.made);
			if (room != nullptr) k.f = FrameToWorld(k.f, *room);
			kept_.push_back(k);
			keptDirty_ = true;
			char t[200];
			std::snprintf(t, sizeof(t), "[EVP] a world shape made at %s in %s stands at %.2f %.2f %.2f", key.c_str(), level.c_str(), k.f.o.x, k.f.o.y, k.f.o.z);
			g.Log(t);
			return k.f;
		}
		// The kept places of the last run, once; the ones no shape asks for any more are let go.
		void ReadKeptOnce(const fs::path& dir)
		{
			if (keptRead_) return;
			keptRead_ = true;
			std::string text;
			if (!ReadAll(dir / kKeptFile, &text)) return;
			for (spheres::Kept& k : spheres::ReadKept(text))
			{
				bool asked = false;
				for (const spheres::Solid& s : solids_.shapes) asked = asked || (s.world && s.Key() == k.key);
				if (asked) kept_.push_back(std::move(k));
			}
		}
	};
}
