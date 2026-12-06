// Term.cs -- Enhanced VR Presence: the terminal look (Tefa, 2026-12-06: "if possible, please make it the whole app look like
// these sessions here, matrix and fallout 3 terminals themed"). Green on black, one monospace font, nothing that moves (the
// family rule for helper windows: no animations, no scan lines; they cost VR frames when shown through Window View).
//
// The kit (kit\Skin.cs) is a COPY of hand-poser-vr's and is not edited here: its slider keeps its own colours in static
// fields, so Kit() sets those few for this window's process only. Every other colour in the app comes from here.
using System;
using System.Drawing;
using System.Reflection;

static class Term {
    public static Color Back;
    public static Color BoxTint;         // a band's box (solid: no picture behind it)
    public static Color Ink;
    public static Color Dim;
    public static Color Off;               // a greyed-out button's words: a slightly darker green (Tefa 2026-12-06)
    public static Color OffEdge;            // and its edge
    public static Color Good;
    public static Color Warn;              // amber, as the Fallout terminals
    public static Color Bad;
    public static Color ButtonBack;
    public static Color Edge;
    public static Color Lit;                 // the open tab, the move under way
    public static Color Help;              // HELP & INFO's text: dark yellow, bold
    public static Color HelpBack;
    public static Theme Now;                                                       // the theme in use (Themes.cs)
    public static void Use(Theme t) {
        Now = t;
        Back = t.Back; BoxTint = t.BoxTint; Ink = t.Ink; Dim = t.Dim; Off = t.Off; OffEdge = t.OffEdge; Good = t.Good; Warn = t.Warn;
        Bad = t.Bad; ButtonBack = t.ButtonBack; Edge = t.Edge; Lit = t.Lit; Help = t.Help; HelpBack = t.HelpBack;
    }
    static Term() { Use(Theme.All[0]); }
    public const string FONT = "Consolas";

    public static Font F(float size) { return new Font(FONT, size); }
    public static Font Bold(float size) { return new Font(FONT, size, FontStyle.Bold); }

    // the kit's slider in the theme's colours: its static colours, for this process only
    public static void Kit() {
        Set(typeof(FancySlider), "TrackBack", Now.TrackBack);
        Set(typeof(FancySlider), "TrackEdge", Edge);
        Set(typeof(FancySlider), "FillA", Now.FillA);
        Set(typeof(FancySlider), "FillB", Now.FillB);
        Set(typeof(FancySlider), "ThumbFace", Now.Thumb);
        Set(typeof(FancySlider), "Off", Now.SliderOff);
    }
    static void Set(Type t, string name, Color c) {
        try { var f = t.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); if (f != null) f.SetValue(null, c); } catch (Exception) { }
    }
}
