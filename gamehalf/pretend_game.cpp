// pretend_game.cpp -- a game that is not a game: it fills in evp_half.h's short list with one pistol made of numbers, so
// the shared half can be run against the real app (and against the app's words spoken by a test) with nothing started.
//
//   pretend_game.exe <the data folder> [seconds to run, 0 = until the file "stop" appears there]
//
// What it pretends: a LEMI (Village's number 3046) held still in the room, six rows as Village has them, a slide that
// the app can pull, two hands, fingers that take what they are given. A test may steer it through pretend_cmd.json in
// the same folder: { "gun": 0 | 3046, "lhand": [x, y, z], "trigger": 0..1, "docked": "<row>" }.
// What it shows back, in the state file under "pretend": how often a hand was held and given back, the part's pull,
// whether a zone's shape is shown and with how many nodes, how deep the left hand is in the open row's animation zone.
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
	Vec3 lhandFree = { -0.15, 1.25, -0.30 };
	Pose lhand, rhand, gunPose, head;
	bool held = false, flying = false, fingersSet[2] = { false, false }, shown = false;
	int holds = 0, givenBack = 0, shownNodes = 0, fires = 0;
	double pull = 0, trigger = 0, fingers[2][45] = {}, lastDepth = -1;
	bool pulling = false;
	std::string docked, heldRow, shownRow;
	FireSay lastFire;

	Pretend()
	{
		gunPose.ok = true; gunPose.p = { 0.02, 1.30, -0.45 };
		rhand.ok = true; rhand.p = { 0.02, 1.25, -0.40 };
		lhand.ok = true; lhand.p = lhandFree;
		head.ok = true; head.p = { 0, 1.7, 0 };
	}

	void Steer()
	{
		if (!cmd.Look(dir / "pretend_cmd.json") || cmd.root() == nullptr) return;
		const Node* r = cmd.root();
		gun = (unsigned)r->Number("gun", gun);
		trigger = r->Number("trigger", trigger);
		docked = r->Text("docked");
		double p[3];
		if (Numbers(r->Kid("lhand"), 3, p)) { lhandFree = { p[0], p[1], p[2] }; if (!held) lhand.p = lhandFree; }
	}

	const char* Id() const override { return "pretend"; }
	const char* Engine() const override { return "none"; }
	unsigned Caps() const override { return CapZones | CapPoses | CapTimings | CapFreeze; }
	bool Head(Pose* kept, Pose* real) override { *kept = head; *real = head; return true; }
	bool Gun(unsigned* number, std::string* name, Pose* room) override
	{
		if (gun == 0) return false;
		*number = gun; *name = "LEMI"; *room = gunPose;
		return true;
	}
	bool Hand(int side, Pose* room) override { *room = side == Left ? lhand : rhand; return true; }
	void Zones(std::vector<ZoneDef>* out) override
	{
		// Village's six rows on the LEMI; the gun's axes: +x left, y up, z forward
		auto row = [out](const char* r, const char* spot, const char* part, Vec3 at, double size, const char* move, const char* title)
		{
			ZoneDef z; z.row = r; z.spot = spot; z.part = part; z.at = at; z.r = size; z.move = move; z.moveTitle = title; out->push_back(z);
		};
		row("mag", "magazine", "", { 0, -0.12, 0.03 }, 0.12, "", "");
		row("well", "the well", "", { 0, -0.14, 0.03 }, 0.16, "", "");
		row("part", "slide", "Slide", { 0, 0, 0 }, 0.14, "slide-rack", "Slide rack");
		row("slide-left", "slide", "Slide", { 0.04, 0, 0 }, 0.10, "slide-rack", "Slide rack");
		row("grip", "front grip", "", { 0, -0.04, 0.15 }, 0.10, "", "");
		row("mag-hc", "magazine", "", { 0, -0.13, 0.03 }, 0.12, "", "");
	}
	bool Part(const std::string& part, Pose* inGun, double* pulled) override
	{
		if (part != "Slide") return false;
		inGun->ok = true;
		inGun->p = { 0, 0.03, -0.05 - 0.03 * pull };		// the slide's middle; pulled 3 cm back
		*pulled = pull;
		return true;
	}
	bool Docked(int side, std::string* row) override { if (side != Left || docked.empty()) return false; *row = docked; return true; }
	double Trigger(int side) override { return side == Right ? trigger : 0; }
	void Fly(bool on) override { flying = on; }
	void HoldHand(int side, const Hold* hold) override
	{
		if (side != Left) return;
		if (hold == nullptr) { if (held) givenBack++; held = false; heldRow.clear(); lhand.p = lhandFree; return; }
		if (!held || heldRow != hold->row) holds++;
		held = true; heldRow = hold->row;
		if (hold->room.ok) lhand.p = hold->room.p;
	}
	void PullPart(const std::string& part, bool on, double pulled) override { if (part == "Slide") { pulling = on; pull = on ? pulled : 0; } }
	bool Fingers(int side, double out[45]) override { for (int i = 0; i < 45; ++i) out[i] = fingers[side][i]; return true; }
	void SetFingers(int side, const double* a45, const bool* has15) override
	{
		fingersSet[side] = a45 != nullptr;
		for (int k = 0; k < 15; ++k) for (int i = 0; i < 3; ++i) fingers[side][k * 3 + i] = a45 && has15[k] ? a45[k * 3 + i] : 0;
	}
	void ShowZone(const ZoneDef* zone, const Shape* shape, const Pose*) override
	{
		shown = zone != nullptr;
		shownRow = zone ? zone->row : "";
		shownNodes = shape ? (int)shape->nodes.size() : 0;
	}
	void Fire(const FireSay& say) override { lastFire = say; fires++; }
	std::string MoreState() override
	{
		char s[500];
		std::snprintf(s, sizeof(s), "\"fire\":{\"state\":\"%s\",\"clip\":1,\"frames\":42,\"frame\":%.1f,\"body\":\"\"},"
			"\"pretend\":{\"holds\":%d,\"given_back\":%d,\"held\":%s,\"held_row\":\"%s\",\"pull\":%.4f,\"pulling\":%s,\"shown\":\"%s\",\"shown_nodes\":%d,"
			"\"fly\":%s,\"fires\":%d,\"fingers_l\":%s,\"fingers_r\":%s,\"anim_depth\":%.4f},",
			lastFire.fire ? "held" : "idle", lastFire.frame, holds, givenBack, held ? "true" : "false", heldRow.c_str(), pull, pulling ? "true" : "false",
			shownRow.c_str(), shownNodes, flying ? "true" : "false", fires, fingersSet[Left] ? "true" : "false", fingersSet[Right] ? "true" : "false", lastDepth);
		return s;
	}
	void Log(const std::string& line) override { std::printf("%s\n", line.c_str()); std::fflush(stdout); }
};

int main(int argc, char** argv)
{
	if (argc < 2) { std::printf("pretend_game <data folder> [seconds]\n"); return 2; }
	const double runFor = argc > 2 ? std::atof(argv[2]) : 0;
	Pretend game;
	game.dir = fs::u8path(argv[1]);
	Half half(game);
	half.SetFolder(argv[1]);
	half.SetFileKey("part", "slide");		// Village's key for the slide's row in zones.json
	std::error_code ec;
	fs::remove(game.dir / "stop", ec);
	const auto t0 = std::chrono::steady_clock::now();
	std::printf("[pretend] running on %s\n", argv[1]);
	std::fflush(stdout);
	for (;;)
	{
		const double now = std::chrono::duration<double>(std::chrono::steady_clock::now() - t0).count();
		game.Steer();
		half.Tick(now);
		// the grip animation zone: how deep the left hand is in the slide row's (when the row has one)
		game.lastDepth = -1;
		for (const auto& z : half.Zones())
			if (z.def.row == "part" && z.hasAnim)
			{
				Pose part; double pulled = 0;
				game.Part(z.def.part, &part, &pulled);
				game.lastDepth = z.anim.Depth(In(game.gunPose, game.lhand.p) - part.p);
			}
		if ((runFor > 0 && now > runFor) || fs::exists(game.dir / "stop", ec)) break;
		std::this_thread::sleep_for(std::chrono::milliseconds(5));
	}
	std::printf("[pretend] stopped after %d state files\n", half.StateWrites());
	return 0;
}
