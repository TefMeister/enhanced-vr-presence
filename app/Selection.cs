// Selection.cs -- Enhanced VR Presence, step 2 (plan 2026-12-06b, D3): ONE picked thing at a time, shared by every tab.
// Picking anything, anywhere (a zone's button, a key's mark, later a click in the game's picture, 2d) comes here: the
// selection is set and the tab that owns that kind comes to the front. The tab itself lights its row and the game its sphere.
partial class MainWindow {
    string selKind = "", selId = "";       // "zone" / "key" (later "pose", "shape", "holster"), and which one

    void Select(string kind, string id) {
        selKind = kind; selId = id;
        // 2026-12-13 (F-434, Tefa: opening Magazine "automatically opens the Hand Poses tab"): the numbers here were the
        // tabs' places before they were reordered; named now. A key's mark lives in the always-shown Moves band: no jump.
        int tab = kind == "zone" ? TAB_ZONES : -1;
        if (tab >= 0 && tab != tabNow) ShowTab(tab);
    }
}
