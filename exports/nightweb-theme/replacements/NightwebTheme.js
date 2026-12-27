// Nightweb theme tokens. Original design, no third-party artwork or fonts.
// Paste into the player's Assets folder next to the sidebar and Settings QML.
.pragma library

var colors = {
    bg:        "#07070d",   // near-black base
    panel:     "#0e0f18",   // cards and panels
    panelHi:   "#161829",   // hover / selected card
    line:      "#23253a",   // hairlines
    text:      "#e9ebf5",
    textDim:   "#8a8fa8",
    ember:     "#ff4d3d",   // primary accent (signal red-orange)
    ionBlue:   "#3b8cff",   // secondary accent (ion blue)
    ok:        "#3ddc97"
};

// Windows ships Bahnschrift (display) and Segoe UI (body), so no font files are bundled.
var fonts = {
    display: "Bahnschrift SemiBold Condensed",
    body:    "Segoe UI"
};

var radius = { small: 8, card: 14, pill: 999 };
var spacing = { xs: 4, s: 8, m: 14, l: 22 };

function withAlpha(hex, a) {
    var r = parseInt(hex.substr(1, 2), 16);
    var g = parseInt(hex.substr(3, 2), 16);
    var b = parseInt(hex.substr(5, 2), 16);
    return "rgba(" + r + "," + g + "," + b + "," + a + ")";
}
