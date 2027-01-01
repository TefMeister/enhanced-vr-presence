// evp_half_test.cpp -- the number checks of evp_half.h and evp_half_shapes.h. No game, no app, no files.
//   run_test.bat      builds and runs it; exit code 0 = every line PASS
#include "evp_half.h"

#include <cstdio>

using namespace evph;

static int g_pass = 0, g_fail = 0;
static void check(bool ok, const char* what)
{
	std::printf("%s  %s\n", ok ? "PASS" : "FAIL", what);
	if (ok) g_pass++; else g_fail++;
}
static bool near(double a, double b, double eps = 1e-3) { return std::fabs(a - b) <= eps; }

int main()
{
	// ---- shapes ----
	{
		const Shape ball = Ball(0.10);
		check(ball.Holds({ 0.05, 0, 0 }) && !ball.Holds({ 0.11, 0, 0 }), "a ball holds a point 5 cm in and not one 11 cm out");
		check(near(ball.Distance({ 0.15, 0, 0 }), 0.05), "5 cm outside a 10 cm ball reads 5 cm");
		check(near(ball.Depth({ 0.10, 0, 0 }), 0, 0.01) && near(ball.Depth({ 0.05, 0, 0 }), 0.5, 0.01) && near(ball.Depth({ 0, 0, 0 }), 1), "a ball's depth: 0 at the edge, 0.5 half way, 1 in the middle");
		check(ball.Depth({ 0.2, 0, 0 }) == 0, "outside, the depth is 0");

		const Shape sausage = Sausage({ 0, 0, -0.10 }, { 0, 0, 0.10 }, 0.03);
		check(sausage.Holds({ 0.02, 0, 0.08 }) && sausage.Holds({ 0, 0, 0.125 }) && !sausage.Holds({ 0.04, 0, 0 }) && !sausage.Holds({ 0, 0, 0.14 }), "a sausage along the barrel: its tube and its round ends");
		check(near(sausage.Depth({ 0, 0, 0.065 }), 0.5, 0.01), "half way along a sausage's long side the depth is 0.5");
		check(near(sausage.Depth({ 0.015, 0, 0 }), 0.5, 0.01), "half way across its thin side the depth is 0.5 too");

		Shape taper;		// thick at one end, thin at the other
		taper.nodes = { { { 0, 0, 0 }, 0.06 }, { { 0, 0, 0.20 }, 0.02 } };
		taper.links = { { 0, 1 } };
		check(taper.Holds({ 0.035, 0, 0.10 }) && !taper.Holds({ 0.045, 0, 0.10 }), "a link between a thick and a thin node is 4 cm thick half way");

		Shape star;			// a middle and six tips
		star.nodes.push_back({ { 0, 0, 0 }, 0.03 });
		const Vec3 tips[6] = { { 0.12, 0, 0 }, { -0.12, 0, 0 }, { 0, 0.12, 0 }, { 0, -0.12, 0 }, { 0, 0, 0.12 }, { 0, 0, -0.12 } };
		for (int i = 0; i < 6; ++i) { star.nodes.push_back({ tips[i], 0.01 }); star.links.push_back({ 0, i + 1 }); }
		check(star.Holds({ 0.10, 0, 0 }) && star.Holds({ 0, 0, -0.10 }), "a 3D star holds a point out along an arm");
		check(!star.Holds({ 0.06, 0.06, 0 }) && !star.Holds({ 0.05, 0.05, 0.05 }), "and not one between two arms at the same distance");
		check(near(star.Depth({ 0.065, 0, 0 }), 0.5, 0.02), "half way out along an arm the star's depth is 0.5");
		double last = 2; bool falls = true;
		for (int i = 0; i <= 13; ++i) { const double d = star.Depth({ 0.01 * i, 0, 0 }); if (d > last + 1e-9) falls = false; last = d; }
		check(falls && near(last, 0, 0.01), "walking out along an arm the depth only falls, down to 0 at the tip");

		Shape two;			// two balls with a gap, the middle in the first
		two.nodes = { { { 0, 0, 0 }, 0.04 }, { { 0.12, 0, 0 }, 0.04 } };
		check(!two.Holds({ 0.06, 0, 0 }) && two.Holds({ 0.12, 0, 0 }), "two unlinked nodes leave the gap between them outside");
		check(two.Depth({ 0.12, 0, 0 }) > 0 && two.Depth({ 0.12, 0, 0 }) < 0.5, "a point in the far ball is shallow, measured against the far edge");
	}

	// ---- json ----
	{
		check(Parse("{\"fly\":true,\"zone\":\"part\",\"step\":30,\"show_spot\":{\"hand\":\"l\",\"spot\":\"free\"}}") != nullptr, "the app's evp.json reads");
		check(Parse("{\"fly\":true,\"zone\":\"pa") == nullptr && Parse("") == nullptr && Parse("{\"a\":1}{") == nullptr, "a half-written file is 'not yet', never a file");
		auto n = Parse("{\"fly\":true,\"puppet\":false,\"zone\":\"part\",\"step\":30.5}");
		check(n && n->Yes("fly") && !n->Yes("puppet") && n->Text("zone") == "part" && near(n->Number("step", 0), 30.5) && n->Number("none", 7) == 7, "yes / no, text and numbers by key");
		check(Escaped("a\"b\\c") == "a\\\"b\\\\c", "quotes and backslashes are escaped going out");
		check(GunNumber("Shotgun") == GunNumber("SHOTGUN") && GunNumber("Shotgun") != 0 && GunNumber("") == 0, "a name's number: the same in any letter case, never 0, 0 for no name");
	}

	// ---- zones.json ----
	{
		ZoneDef def;
		def.row = "part"; def.at = { 0, 0, 0 }; def.r = 0.14;
		auto root = Parse("{\"default\":{\"slide\":{\"r\":0.2}},"
			"\"3046\":{\"slide\":{\"x\":0.01,\"y\":0.02,\"z\":0.03,\"nodes\":[{\"x\":0,\"y\":0,\"z\":-0.05,\"r\":0.03},{\"x\":0,\"y\":0,\"z\":0.05,\"r\":0.03}],\"links\":[[0,1],[0,9]],"
			"\"anim\":[{\"x\":0,\"y\":0,\"z\":0,\"r\":0.2}]}}}");
		check(root != nullptr, "a zones.json with nodes and an animation zone reads");
		const ZoneNow none = Merged(def, nullptr, 3046, "slide");
		check(near(none.r, 0.14) && !none.tuned && none.shape.nodes.size() == 1 && near(none.shape.nodes[0].r, 0.14), "no file: the game's own numbers, a plain ball");
		const ZoneNow other = Merged(def, root.get(), 1, "slide");
		check(near(other.r, 0.2) && near(other.at.x, 0) && other.tuned && near(other.shape.nodes[0].r, 0.2), "another gun takes 'default' (its size, the built-in place)");
		const ZoneNow own = Merged(def, root.get(), 3046, "slide");
		check(near(own.at.x, 0.01) && near(own.at.z, 0.03) && near(own.r, 0.2), "the gun's own place wins, the default's size stays");
		check(own.shape.nodes.size() == 2 && own.shape.links.size() == 1, "its nodes are taken; a link to a node that is not there is dropped");
		auto old = Parse("{\"3046\":{\"slide\":{\"r\":0.03,\"len\":0.2,\"axis\":\"y\"}},\"default\":{\"slide\":{\"len\":0.1}}}");
		const ZoneNow stretched = Merged(def, old.get(), 3046, "slide"), byDefault = Merged(def, old.get(), 7, "slide");
		check(stretched.shape.nodes.size() == 2 && stretched.shape.Holds({ 0, 0.09, 0 }) && !stretched.shape.Holds({ 0, 0, 0.09 }) && !stretched.shape.Holds({ 0, 0.14, 0 }),
			"today's stretched zone (len 20 cm, axis y) is a tube up and down, centred, with round ends");
		check(byDefault.shape.nodes.size() == 2 && byDefault.shape.Holds({ 0, 0, 0.05 + 0.13 }) && !byDefault.shape.Holds({ 0, 0.16, 0 }), "a length from 'default' lies along the barrel");
		check(own.hasAnim && own.anim.nodes.size() == 1 && near(own.anim.Depth({ 0.1, 0, 0 }), 0.5, 0.01), "its animation zone is taken and gives a depth");
	}

	// ---- tracks.json ----
	{
		auto root = Parse("{\"3046\":{\"slide-rack\":{\"steps\":60,\"keys\":[{\"at\":60,\"pos\":[0,0,-0.03],\"rot\":[0,40,0]},{\"at\":0,\"pos\":[0,0,0]},{\"at\":30,\"pos\":[0.01,0,-0.01],\"rot\":[0,20,0]}]},"
			"\"old\":{\"steps\":60,\"start\":[0,-0.1,0],\"end\":[0,0,0]}}}");
		const auto keys = ReadKeys(root.get(), 3046, "slide-rack");
		check(keys.size() == 3 && keys[0].at == 0 && keys[2].at == 60, "three keys, put in order");
		const Key k15 = AtStep(keys, 15), k45 = AtStep(keys, 45), k99 = AtStep(keys, 99);
		check(near(k15.pos[0], 0.005) && near(k15.rot[1], 10) && near(k45.pos[2], -0.02) && near(k45.rot[1], 30), "straight between neighbours, place and turn");
		check(near(k99.pos[2], -0.03), "past the last key: the last key");
		const auto old = ReadKeys(root.get(), 3046, "old");
		check(old.size() == 2 && near(AtStep(old, 30).pos[1], -0.05), "the first form (a start and an end) reads as two keys");
		check(ReadKeys(root.get(), 3046, "none").empty() && ReadKeys(root.get(), 1, "slide-rack").empty() && AtStep({}, 10).pos[0] == 0, "no move, no gun, no keys: nothing added");
	}

	// ---- the pose files' names ----
	{
		auto has = [](const std::vector<std::string>& v, size_t i, const char* s) { return v.size() > i && v[i] == s; };
		const auto free = PoseNames("LEMI", "", false, false);
		check(has(free, 0, "LEMI @ free") && has(free, 1, "any gun @ free"), "the left hand in no zone is the spot 'free': a zone of its own");
		const auto slide = PoseNames("LEMI", "slide", false, false);
		check(has(slide, 0, "LEMI @ slide") && has(slide, 1, "any gun @ slide"), "on a row: the gun's own file, then any gun's");
		const auto grip = PoseNames("LEMI", "", true, false), pulled = PoseNames("LEMI", "", true, true);
		check(has(grip, 0, "LEMI") && grip.size() == 1 && has(pulled, 0, "LEMI @ trigger pulled") && has(pulled, 2, "LEMI"), "the gun hand: the gun's own file; trigger pulled first while pulled");
		check(has(PoseNames("", "", false, false), 0, "no gun @ empty hand"), "no gun out: the empty hand");
		check(KeyPoseName("LEMI", "slide", 0) == "LEMI @ slide" && KeyPoseName("LEMI", "slide", 20) == "LEMI @ slide @ 20", "a move's key poses by frame; frame 0 is the spot's own file");
		check(SafeName("M1911 \"Special\": a/b") == "M1911 _Special__ a_b", "a name that cannot be a file name is made one");
		Fingers f;
		check(ReadFingers("{\"joints\":{\"L_IndexF1\":[60,1,2],\"L_Thumb3\":[5,6,7],\"R_IndexF1\":[9,9,9]}}", Left, &f) && f.has[0] && near(f.a[0], 60) && f.has[14] && near(f.a[44], 7) && !f.has[1],
			"a pose file: the left hand's joints only, in the state file's order, the rest left to the game");
		check(!ReadFingers("{\"joints\":{\"R_IndexF1\":[9,9,9]}}", Left, &f) && !ReadFingers("{\"joints\":", Left, &f), "no joint of that hand, or a cut-off file: no pose");
	}

	// ---- places ----
	{
		Pose gun;
		gun.ok = true; gun.p = { 1, 2, 3 };
		const double h = std::sqrt(0.5);
		gun.q[0] = 0; gun.q[1] = h; gun.q[2] = 0; gun.q[3] = h;		// a quarter turn about up
		const Vec3 out = Out(gun, { 0, 0, 1 });
		check(near(out.x, 2) && near(out.y, 2) && near(out.z, 3), "a point out of a turned gun's axes into the room");
		const Vec3 back = In(gun, out);
		check(near(back.x, 0) && near(back.y, 0) && near(back.z, 1), "and back in again is the same point");
	}

	// ---- the room in the world (evp_half_collide.h: a world sphere stays on its wall when the player walks) ----
	{
		Pose room;
		room.ok = true; room.p = { 10, 0, -4 };
		const double h = std::sqrt(0.5);
		room.q[0] = 0; room.q[1] = h; room.q[2] = 0; room.q[3] = h;		// the room turned a quarter about up
		const spheres::Frame made = RoomAxesAt({ 0.5f, 1.2f, -0.5f });
		check(near(made.x.x, 1) && near(made.y.y, 1) && near(made.z.z, -1), "a world sphere's axes when first seen: the room's right, up and front (-z is ahead)");
		const spheres::Frame w = FrameToWorld(made, room);
		check(near(w.o.x, 10 - 0.5) && near(w.o.y, 1.2) && near(w.o.z, -4 - 0.5) && near(w.y.y, 1) && near(w.x.z, -1), "a room place in a room that stands elsewhere, turned: its world place and axes");
		const spheres::Frame back = FrameToRoom(w, room);
		check(near(back.o.x, 0.5) && near(back.o.y, 1.2) && near(back.o.z, -0.5) && near(back.x.x, 1) && near(back.z.z, -1), "and back into the room is the place it was made at");
		Pose walked = room;
		walked.p = { 11, 0, -4 };
		const spheres::Frame later = FrameToRoom(w, walked);
		check(near(Length(ToD(later.o) - ToD(back.o)), 1.0) && near(later.o.y, 1.2), "the player a metre on: the sphere is a metre away from where it was in the room, at the same height");
	}

	std::printf("\n%d PASS, %d FAIL\n", g_pass, g_fail);
	return g_fail ? 1 : 0;
}
