// TabSpots.cs -- Enhanced VR Presence, RE8-150 (2026-12-17): the Hand poses tab's SPOT LIST, a column at its left. Rules in
// SpotList.cs; design: visceral-re8-vr modding-notes/2026-12-16b-hand-tuning-grown-design.md section 5.
//
// Every spot of the picked hand for the gun in hand, with its number (Hand Poser's spot_numbers.json, so L5 stays L5), a
// filled dot when its pose file is there, and a mark (◀) on the spot the hand is at now. A click SHOWS the spot: evp.json
// "show_spot", the mod draws that spot's fingers on the hand wherever it is, and the tab's sliders write that spot's file.
// FOLLOW THE HAND gives the hand back to where it is. GO drives the robot into a spot the app can reach: a dock (HAND ON on
// its Grip zones row), the magazine in the hand (Magazine insert), a spare (AMMO, with the magazine still in the gun), the
// trigger pulled (RT HELD), "ready at" a part (HAND APPROACH, RE8-153). The rest have no GO: they are moments of a reload
// the robot cannot be put into by one button.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    const int SPOT_COL_W = 220, SPOT_ROWS = 14, SPOT_ROW_H = 21, SPOT_GO_W = 36;
    SkinPanel spotPanel;
    SkinLabel spotHead;
    SkinButton followButton;
    readonly SkinButton[] spotButtons = new SkinButton[SPOT_ROWS], spotGo = new SkinButton[SPOT_ROWS];
    List<string> spotRows = new List<string>();
    readonly Dictionary<string, string> spotCodes = new Dictionary<string, string>();
    string spotListKey = "", spotShownText, showGunKey = "";

    void BuildSpotColumn(Control page, int y, int h) {
        spotPanel = new SkinPanel { Location = new Point(10, y), Size = new Size(SPOT_COL_W, h), Tint = Term.BoxTint };
        page.Controls.Add(spotPanel);
        spotHead = Label("SPOTS   (click = SHOW)", 6, 3, SPOT_COL_W - 12, 18, Term.Ink, spotPanel);
        spotHead.Font = Term.Bold(9.5f);
        Say(spotHead, "Every spot of this hand on the gun in hand. ● = it has its own pose file, ○ = not yet (the game then uses the next one along). ◀ = the hand is there now.\nClick a spot: the hand SHOWS that spot's fingers right now, wherever it is, and the sliders tune that spot. FOLLOW THE HAND (above) gives the hand back to where it is.");
        for (int i = 0; i < SPOT_ROWS; i++) {
            int n = i, ry = 24 + i * SPOT_ROW_H;
            spotButtons[i] = Button("", 4, ry, SPOT_COL_W - SPOT_GO_W - 12, SPOT_ROW_H - 1, () => SpotClick(n), spotPanel);
            spotButtons[i].Font = Term.F(7.5f);
            spotButtons[i].Padding = Padding.Empty;   // 2026-12-17: with the default padding the text was cut at the bottom in a 19 px row
            spotButtons[i].TextAlign = ContentAlignment.MiddleLeft;
            Say(spotButtons[i], "SHOW: this spot's fingers on the hand now, wherever it is; the sliders then tune this spot's pose file.");
            spotGo[i] = Button("GO", SPOT_COL_W - SPOT_GO_W - 4, ry, SPOT_GO_W, SPOT_ROW_H - 1, () => SpotGo(n), spotPanel);
            spotGo[i].Font = Term.F(7.5f);
            Say(spotGo[i], "GO: the robot's hand is driven into this spot for real (a dock: HAND ON its zone; the magazine in the hand: Magazine insert; a spare: AMMO with the magazine still in the gun; the trigger: RT HELD). Shows how the pose sits on the part.");
        }
    }
    void BuildFollowButton(Control page, int x, int y) {
        followButton = Small("FOLLOW THE HAND", x, y, 150, SpotFollow, page, "FOLLOW THE HAND: stop showing a picked spot; the hand takes the pose of the spot it is really at, and the sliders tune that one. Lit = following.");
    }

    string HandLetter { get { return poseHand == 0 ? "l" : "r"; } }
    bool SpotGunOut { get { return state.Gun != 0 && state.GunName != ""; } }
    bool Showing { get { return link.ShowHand != "" && link.ShowSpot != ""; } }
    string HandPoserDir { get { return PoseGunsDir == null ? null : Path.GetDirectoryName(PoseGunsDir); } }

    // where the picked hand REALLY is: null = not known (a spot shown on it, and the mod does not say where it really is)
    string SpotHere() {
        string at = poseHand == 0 ? state.LSpotAt : state.RSpotAt;
        if (at == null) { if (Showing && link.ShowHand == HandLetter) return null; at = poseHand == 0 ? state.LSpot : state.RSpot; }
        return poseHand == 1 && SpotGunOut && at == "" ? SpotList.GRIP : at;
    }

    void SpotClick(int i) {
        if (i >= spotRows.Count) return;
        link.Show(HandLetter, spotRows[i]);
        showGunKey = state.Gun + "|" + state.GunName;
        poseLoadedFor = "";            // the sliders load the shown spot's pose
        spotShownText = null;
        Refresh2();
    }
    void SpotFollow() {
        if (!Showing) return;
        link.Show("", "");
        poseLoadedFor = "";
        spotShownText = null;
        Refresh2();
    }

    // a shared-half game's row: the hand's spot word there. The game says it (zones[].spot); an older game part says it only for
    // a row with a move (partmoves[].spot), and for the rest the row's name is the spot word unless the game gave it another
    string SharedSpot(ZoneSeen z) {
        if (z.Spot != "") return z.Spot;
        var pm = state.PartMoves.Find(m => m.Row == z.Id && !string.IsNullOrEmpty(m.Spot));
        return pm != null ? pm.Spot : z.Label != "" ? z.Label : z.Id;
    }

    // the robot into the spot for real, or null when the app cannot drive it there
    Action SpotGoFor(string spot) {
        if (vrFace || !SpotGunOut) return null;
        if (spot == "trigger pulled" && poseHand == 1) return () => { int k = Array.IndexOf(PAD_HELD, "rt"); if (!padHeld[k]) PadHold(k); };
        if (link.Kind == GameKind.Shared) {            // 2027-01-01: the game's own rows: a row's spot = HAND ON it, "ready at" it = HAND APPROACH
            var nearS = poseHand == 0 ? state.Zones.Find(z => z.Fitted && ReadyAtRow(z.Id) == spot) : null;
            if (nearS != null) { string nrow = nearS.Id; return () => { PickZone(nrow); ApproachStart(nrow); }; }
            var zoneS = state.Zones.Find(z => z.Fitted && SharedSpot(z) == spot && (z.Side == "r") == (poseHand == 1));
            if (zoneS != null) { string row = zoneS.Id; return () => { PickZone(row); ZoneHandOn(); }; }
            return null;
        }
        if (poseHand == 1) return null;
        if (spot == SpotList.MAG_IN_HAND) return () => { if (zonePicked != "") PickZone(""); StartMove(); };
        if (spot == SpotList.SPARE) return () => AmmoTrip();
        var near = state.Zones.Find(z => ApproachRow(z.Id) && ReadyAtRow(z.Id) == spot);   // 2026-12-17: "ready at" = HAND APPROACH
        if (near != null) { string nrow = near.Id; return () => { PickZone(nrow); ApproachStart(nrow); }; }
        var zone = state.Zones.Find(z => SpotList.PartOf(z.Id) == spot);
        if (zone != null) { string row = zone.Id; return () => { PickZone(row); ZoneHandOn(); }; }
        return null;
    }
    void SpotGo(int i) {
        if (i >= spotRows.Count) return;
        var go = SpotGoFor(spotRows[i]);
        if (go == null) return;
        if (Showing) link.Show("", "");   // GO is the real view: the hand follows where it is taken
        poseLoadedFor = "";
        go();
        spotShownText = null;
        Refresh2();
    }

    // five times a second, from RefreshPoses
    void RefreshSpots() {
        if (spotPanel == null) return;
        if (Showing && state.Alive && state.Gun + "|" + state.GunName != showGunKey) link.Show("", "");   // another gun: its own spots
        bool village = link.Kind == GameKind.Village && state.Alive;
        var zoneIds = new List<string>();
        foreach (var z in state.Zones) zoneIds.Add(z.Id);
        // 2027-01-01: a game on the shared half: its own rows' spots (SpotList.ForShared); a game on its own half keeps its list
        bool shared = link.Kind == GameKind.Shared && state.Alive;
        var sharedRows = new List<string[]>();
        if (shared) foreach (var z in state.Zones) sharedRows.Add(new[] { SharedSpot(z), z.Side, z.Side != "r" && ApproachRow(z.Id) ? "1" : "" });
        string key = village + "|" + shared + "|" + state.GunName + "|" + SpotGunOut + "|" + poseHand + "|" + string.Join(",", zoneIds);
        foreach (var r in sharedRows) key += "|" + r[0] + "/" + r[1] + r[2];
        if (key != spotListKey) {
            spotListKey = key;
            spotRows = village ? SpotList.For(poseHand, SpotGunOut, zoneIds) : shared ? SpotList.ForShared(poseHand, SpotGunOut, sharedRows) : new List<string>();
            spotCodes.Clear();
            string gun = SpotGunOut ? state.GunName : SpotList.NO_GUN;
            foreach (string s in spotRows) {
                string code = "";
                if (HandPoserDir != null)
                    try { code = SpotNumbers.Code(gun, HandLetter, SpotList.NumberName(poseHand, s), HandPoserDir); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                spotCodes[s] = code;
            }
        }
        string here = SpotHere();
        string shown = Showing && link.ShowHand == HandLetter ? link.ShowSpot : "";
        var texts = new string[SPOT_ROWS];
        var sb = new System.Text.StringBuilder(key + "|" + here + "|" + shown + "|" + vrFace);
        for (int i = 0; i < SPOT_ROWS; i++) {
            if (i >= spotRows.Count) { texts[i] = null; continue; }
            string s = spotRows[i], path = PosePath(SpotList.PoseName(state.GunName, SpotGunOut, poseHand, s));
            bool has = path != null && File.Exists(path);
            texts[i] = (has ? "● " : "○ ") + (spotCodes[s] != "" ? spotCodes[s] + "  " : "") + SpotList.Short(s) + (s == here ? "  ◀" : "");
            sb.Append('|').Append(texts[i]);
        }
        string all = sb.ToString();
        Lit(followButton, !Showing);
        if (all == spotShownText) return;
        spotShownText = all;
        spotHead.Text = spotRows.Count == 0 ? "SPOTS: in play" : here == null ? "SPOTS   (◀ not known while showing)" : "SPOTS   (click = SHOW)";
        if (spotRows.Count > SPOT_ROWS) spotHead.Text += "  +" + (spotRows.Count - SPOT_ROWS);
        for (int i = 0; i < SPOT_ROWS; i++) {
            bool on = texts[i] != null;
            spotButtons[i].Visible = on;
            if (!on) { spotGo[i].Visible = false; continue; }
            if (spotButtons[i].Text != texts[i]) spotButtons[i].Text = texts[i];
            Lit(spotButtons[i], spotRows[i] == shown);
            spotGo[i].Visible = SpotGoFor(spotRows[i]) != null;
        }
    }
}
