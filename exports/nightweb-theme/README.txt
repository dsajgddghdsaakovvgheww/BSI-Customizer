NIGHTWEB THEME (original design, version 4.1.5)

Files
  NightwebTheme.js   colour, font, radius and spacing tokens
  NightwebBoot.qml   animated boot screen, drawn in code

Install (player side, in the Assets folder next to the other QML files)
  1. Copy NightwebTheme.js and NightwebBoot.qml into Assets.
  2. Load NightwebBoot where the player shows its splash, and handle
     the finished() signal to continue to the normal screen.

Notes
  - No images, logos, or third-party fonts are included. Bahnschrift and
    Segoe UI ship with Windows 10 and 11.
  - This package has not been run on Windows yet. Test the boot screen
    in the player before relying on it.
