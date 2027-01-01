// pretend_game.cpp -- a game that is not a game: it fills in evp_half.h's short list with one pistol made of numbers, so
// the shared half can be run against the real app (and against the app's words spoken by a test) with nothing started.
//
//   pretend_game.exe <the data folder> [seconds to run, 0 = until the file "stop" appears there]
//
// What it pretends: a LEMI (Village's number 3046) held still in the room, six rows as Village has them, a slide that
// can be pulled, two controllers, fingers that take what they are given. It has no hand code of its own: it uses the
// half's own dock and the half's own shot clock. A test steers it through pretend_cmd.json in the same folder:
//   { "gun": 0 | 3046, "lhand": [x, y, z], "trigger": 0..1, "lgrip": true, "pull": 0..1, "shot": <a new number = a shot>,
//     "docked": "<row>" (the game's OWN dock says so) }
//     "rhand": [x, y, z], "room": [x, y, z, yaw degrees] (where the room stands in the pretend world: a player who walked),
//     "level": "<name>" ("" = not known yet) }
// Step F: it has a flat hand of 17 shapes on each controller and a body standing under the head, so the Body and Spheres
// tabs' files have something to land on; what it was told is under "pretend_f".
// What it shows back, in the state file under "pretend": how often a hand was held and given back and where, the part's
// pull, the zone shown and its nodes, the last nudge, the aim, the kick.
#include "evp_half.h"

#include <chrono>
#include <cstdio>
#include <thread>

using namespace evph;

struct Pretend : Game
{
	fs::path dir;
	Watched cmd;
	unsigned gun = 3046;
	Pose lhand, rhand, gunPose, head;
	bool held = false, flying = false, fingersSet[2] = { false, false }, lgrip = false, nudged = false, aimOn = false;
	int holds = 0, givenBack = 0, shownNodes = 0, fires = 0, nudges = 0, kicks = 0;
	double appPull = 0, ownPull = 0, trigger = 0, fingers[2][45] = {}, shotSeq = 0, aim[7] = {};
	bool pulling = false, shotAsked = false, ownGame = false;
	Vec3 heldAt, nudge;
	double heldTurn[3] = { 0, 0, 0 };
	std::string docked, heldRow, shownRow;
	FireSay lastFire;
	ShotNow kick;
	// step F: what the half told it from body.json, handzones.json and solids.json
	bool bodyTold = false, roomMoves = false, pushed[2] = { false, false };
	int bodyCalls = 0, handSpheres[2] = { 0, 0 }, pushes = 0;
	limbs::Factors arm[2], leg[2];
	fm::Tube firstSphere[2] = {};
	Pose room;
	std::string level = "world";
	Vec3 push[2];

	Pretend()
	{
		gunPose.ok = true; gunPose.p = { 0.02, 1.30, -0.45 };
		rhand.ok = true; rhand.p = { 0.02, 1.25, -0.40 };
		lhand.ok = true; lhand.p = { -0.15, 1.25, -0.30 };
		head.ok = true; head.p = { 0, 1.7, 0 };
	}

	void Steer()
	{
		if (!cmd.Look(dir / "pretend_cmd.json") || cmd.root() == nullptr) return;
		const Node* r = cmd.root();
		gun = (unsigned)r->Number("gun", gun);
		trigger = r->Number("trigger", 0);
		lgrip = r->Yes("lgrip");
		ownPull = r->Number("pull", 0);
		docked = r->Text("docked");
		const double shot = r->Number("shot", shotSeq);
		if (shot != shotSeq) { shotSeq = shot; shotAsked = true; }
		double p[3];
		if (Numbers(r->Kid("lhand"), 3, p)) lhand.p = { p[0], p[1], p[2] };
		if (Numbers(r->Kid("rhand"), 3, p)) rhand.p = { p[0], p[1], p[2] };
		double w[4];
		if (Numbers(r->Kid("room"), 4, w))
		{
			const double half = w[3] * 3.14159265358979 / 360.0;
			roomMoves = true; room.ok = true; room.p = { w[0], w[1], w[2] };
			room.q[0] = 0; room.q[1] = std::sin(half); room.q[2] = 0; room.q[3] = std::cos(half);		// turned about up
		}
		const Node* lv = r->Kid("level");
		if (lv != nullptr && lv->kind == Node::Str) level = lv->str;
	}
	double Pull() const { return pulling ? appPull : ownPull; }

	const char* Id() const override { return "pretend"; }
	const char* Engine() const override { return "none"; }
	unsigned Caps() const override { return CapZones | CapPoses | CapWeapon | CapTimings | CapFreeze | CapBody | CapSpheres; }
	// ---- step F ----
	void Body(const limbs::Body* body) override
	{
		bodyCalls++;
		bodyTold = body != nullptr;
		for (int side = 0; side < 2; ++side)
		{
			arm[side] = body ? limbs::ArmOf(body->t[side]) : limbs::Factors();
			leg[side] = body ? limbs::LegOf(body->t[side]) : limbs::Factors();
		}
	}
	// a flat hand on the controller: fingers ahead (the room's -z), side by side along +x, bending about +x
	bool ArmShapes(int side, fm::Arm* armOut, fm::V axis[fm::FINGERS], spheres::Signs*) override
	{
		const Pose& h = side == Left ? lhand : rhand;
		const fm::V w = ToF(h.p), dir = { 0, 0, -1 }, across = { 1, 0, 0 };
		const float bone[3] = { 0.04f, 0.025f, 0.02f };
		fm::V finger[fm::FINGERS][fm::BONES];
		for (int f = 0; f < fm::FINGERS; ++f)
		{
			fm::V at = w + dir * (f == 4 ? 0.03f : 0.09f) + across * (f == 4 ? -0.035f : 0.02f * f - 0.03f);
			axis[f] = across;
			for (int j = 0; j < fm::BONES; ++j) { finger[f][j] = at; at = at + dir * bone[j]; }
		}
		*armOut = fm::build(finger, w, w - dir * 0.25f, fm::Sizes{ 0.009f, 0.008f, 0.007f, 0.010f, 0.035f, 0.035f });
		return true;
	}
	void HandSpheres(int side, const fm::Tube* tubes, const int*, int n) override
	{
		handSpheres[side] = n;
		firstSphere[side] = n > 0 ? tubes[0] : fm::Tube{};
	}
	// a body standing under the head: the chest 40 cm below it, the stomach and the hips below that; right +x, up +y, front -z
	bool BodyJoint(int joint, spheres::Frame* f) override
	{
		const float down = joint == spheres::kHead ? 0.0f : joint == spheres::kNeck ? 0.15f : joint == spheres::kChest ? 0.40f : joint == spheres::kStomach ? 0.55f : 0.70f;
		*f = { ToF(head.p) + fm::V{ 0, -down, 0 }, { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, -1 } };
		return true;
	}
	bool RoomInWorld(Pose* where) override { if (!roomMoves) return false; *where = room; return true; }
	std::string Level() override { return level; }
	void PushHand(int side, const Vec3* by) override
	{
		if (by != nullptr && !pushed[side]) pushes++;
		pushed[side] = by != nullptr;
		push[side] = by ? *by : Vec3();
	}
	std::string StepF()
	{
		char s[700];
		std::snprintf(s, sizeof(s), "\"pretend_f\":{\"body_told\":%s,\"body_calls\":%d,\"arm_l_along\":%.3f,\"arm_l_across\":%.3f,\"arm_r_hand\":%.3f,\"leg_l_across\":%.3f,\"arm_l_lengths\":%s,"
			"\"spheres_l\":%d,\"spheres_r\":%d,\"sphere_l_at\":[%.4f,%.4f,%.4f],\"sphere_l_r\":%.4f,\"pushed_l\":%s,\"pushed_r\":%s,\"push_l\":[%.4f,%.4f,%.4f],\"push_r\":[%.4f,%.4f,%.4f],\"pushes\":%d},",
			bodyTold ? "true" : "false", bodyCalls, arm[Left].along_root, arm[Left].across_root, arm[Right].end_size, leg[Left].across_root, arm[Left].Lengths() ? "true" : "false",
			handSpheres[Left], handSpheres[Right], firstSphere[Left].a.x, firstSphere[Left].a.y, firstSphere[Left].a.z, firstSphere[Left].r, pushed[Left] ? "true" : "false", pushed[Right] ? "true" : "false",
			push[Left].x, push[Left].y, push[Left].z, push[Right].x, push[Right].y, push[Right].z, pushes);
		return s;
	}
	bool Head(Pose* kept, Pose* real) override { *kept = head; *real = head; return true; }
	bool Gun(unsigned* number, std::string* name, Pose* room) override
	{
		if (gun == 0) return false;
		*number = gun; *name = "LEMI"; *room = gunPose;
		return true;
	}
	bool Hand(int side, Pose* room) override { *room = side == Left ? lhand : rhand; return true; }		// the controllers
	void Zones(std::vector<ZoneDef>* out) override
	{
		// Village's six rows on the LEMI; the gun's axes: +x left, y up, z forward
		auto row = [out](const char* r, const char* spot, const char* part, Vec3 at, double size, const char* move, const char* title, const char* label = "")
		{
			ZoneDef z; z.row = r; z.spot = spot; z.part = part; z.at = at; z.r = size; z.move = move; z.moveTitle = title; z.label = label; out->push_back(z);
		};
		row("mag", "magazine", "", { 0, -0.12, 0.03 }, 0.12, "", "");
		row("well", "the well", "", { 0, -0.14, 0.03 }, 0.16, "", "");
		row("part", "slide", "Slide", { 0, 0, 0 }, 0.14, "slide-rack", "Slide rack", "slide, right");
		row("slide-left", "slide from the left", "Slide", { 0.04, 0, 0 }, 0.10, "slide-rack", "Slide rack", "slide, left");
		row("grip", "front grip", "", { 0, -0.04, 0.15 }, 0.10, "", "");
		row("mag-hc", "magazine", "", { 0, -0.13, 0.03 }, 0.12, "", "", "big magazine");
		// as a game of its own: a row this app was never told about
		if (ownGame) row("stock", "stock", "", { 0, -0.02, -0.20 }, 0.09, "", "", "the stock");
	}
	bool Part(const std::string& part, Pose* inGun, double* pulled) override
	{
		if (part != "Slide") return false;
		inGun->ok = true;
		inGun->p = { 0, 0.03, -0.05 - 0.03 * Pull() };		// the slide's middle; pulled 3 cm back
		*pulled = Pull();
		return true;
	}
	bool Docked(int side, std::string* row) override { if (side != Left || docked.empty()) return false; *row = docked; return true; }
	double Trigger(int side) override { return side == Right ? trigger : 0; }
	bool GripHeld(int side) override { return side == Left && lgrip; }
	void Fly(bool on) override { flying = on; }
	void HoldHand(int side, const Hold* hold) override
	{
		if (side != Left) return;
		if (hold == nullptr) { if (held) givenBack++; held = false; heldRow.clear(); return; }
		if (!held || heldRow != hold->row) holds++;
		held = true; heldRow = hold->row; heldAt = hold->inGun;
		for (int i = 0; i < 3; ++i) heldTurn[i] = hold->turnDeg[i];
	}
	void NudgeHand(int side, const Hold* shift) override
	{
		if (side != Left) return;
		if (shift != nullptr && !nudged) nudges++;
		nudged = shift != nullptr;
		nudge = shift ? shift->inGun : Vec3();
	}
	void PullPart(const std::string& part, bool on, double pulled) override { if (part == "Slide") { pulling = on; appPull = on ? pulled : 0; } }
	bool Fingers(int side, double out[45]) override { for (int i = 0; i < 45; ++i) out[i] = fingers[side][i]; return true; }
	void SetFingers(int side, const double* a45, const bool* has15) override
	{
		fingersSet[side] = a45 != nullptr;
		for (int k = 0; k < 15; ++k) for (int i = 0; i < 3; ++i) fingers[side][k * 3 + i] = a45 && has15[k] ? a45[k * 3 + i] : 0;
	}
	void ShowZone(const ZoneDef* zone, const Shape* shape, const Pose*) override
	{
		shownRow = zone ? zone->row : "";
		shownNodes = shape ? (int)shape->nodes.size() : 0;
	}
	void Aim(const double* seven) override { aimOn = seven != nullptr; for (int i = 0; i < 7; ++i) aim[i] = seven ? seven[i] : 0; }
	void Fire(const FireSay& say) override { lastFire = say; fires++; }
	void KickNow(const ShotNow& now) override { kick = now; kicks++; }
	std::string MoreState() override
	{
		char s[800];
		std::snprintf(s, sizeof(s), "\"pretend\":{\"holds\":%d,\"given_back\":%d,\"held\":%s,\"held_row\":\"%s\",\"held_at\":[%.4f,%.4f,%.4f],\"held_turn\":[%.1f,%.1f,%.1f],\"pull\":%.4f,\"pulling\":%s,"
			"\"shown\":\"%s\",\"shown_nodes\":%d,\"fly\":%s,\"fires\":%d,\"fingers_l\":%s,\"fingers_r\":%s,\"nudged\":%s,\"nudges\":%d,\"nudge\":[%.4f,%.4f,%.4f],"
			"\"aim\":%s,\"aim_pitch\":%.2f,\"aim_size\":%.2f,\"kicks\":%d,\"kick_back\":%.3f,\"kick_pitch\":%.3f,\"kick_in_shot\":%s},",
			holds, givenBack, held ? "true" : "false", heldRow.c_str(), heldAt.x, heldAt.y, heldAt.z, heldTurn[0], heldTurn[1], heldTurn[2], Pull(), pulling ? "true" : "false",
			shownRow.c_str(), shownNodes, flying ? "true" : "false", fires, fingersSet[Left] ? "true" : "false", fingersSet[Right] ? "true" : "false",
			nudged ? "true" : "false", nudges, nudge.x, nudge.y, nudge.z, aimOn ? "true" : "false", aim[0], aim[6], kicks, kick.kick.back, kick.kick.pitch,
			kick.in_shot ? "true" : "false");
		return s + StepF();
	}
	void Log(const std::string& line) override { std::printf("%s\n", line.c_str()); std::fflush(stdout); }
};

int main(int argc, char** argv)
{
	if (argc < 2) { std::printf("pretend_game <data folder> [seconds]\n"); return 2; }
	const double runFor = argc > 2 ? std::atof(argv[2]) : 0;
	Pretend game;
	game.dir = PathOf(argv[1]);
	Half half(game);
	half.SetFolder(argv[1]);
	// standing in for Village's plugin (the tests' stand-in Village folder): its key for the slide's row in zones.json.
	// Else a game of its own: it announces itself, and its rows keep their own names.
	game.ownGame = !std::getenv("PRETEND_AS_VILLAGE");
	if (!game.ownGame) half.SetFileKey("part", "slide");
	else if (std::getenv("EVP_GAMES_DIR")) std::printf("[pretend] announced: %s\n", half.Announce("Pretend Game", "pretend_game", 0) ? "yes" : "NO");
	half.UseDock(true);
	if (std::getenv("PRETEND_FILE_THREAD")) { half.UseFileThread(true); std::printf("[pretend] the files are read and written from the half's own threads\n"); }
	half.UseShotClock(true);
	std::error_code ec;
	fs::remove(game.dir / "stop", ec);
	const auto t0 = std::chrono::steady_clock::now();
	std::printf("[pretend] running on %s\n", argv[1]);
	std::fflush(stdout);
	for (int frame = 0;; ++frame)
	{
		const double now = std::chrono::duration<double>(std::chrono::steady_clock::now() - t0).count();
		if (frame % 4 == 0) game.Steer();
		if (game.shotAsked) { game.shotAsked = false; half.Shot(now); }
		half.Tick(now);
		if ((runFor > 0 && now > runFor) || (frame % 16 == 0 && fs::exists(game.dir / "stop", ec))) break;
		std::this_thread::sleep_for(std::chrono::milliseconds(5));
	}
	std::printf("[pretend] stopped after %d state files\n", half.StateWrites());
	return 0;
}
