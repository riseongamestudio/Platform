# Editor stand-ins

The [Platform host](../../../README.md) follows the active build target and Editor theme. iOS system prompts use one iOS 26 card for both alerts and permission questions. Older captures supply words and action order only. The iOS card is 320 points wide, has a 36-point radius, 17-point title, 15-point message and 48-point pill targets. Its light glass is white at 79 percent over the captured dark probe background; light pills use 14 percent black. Dark pills use 10 percent white over the dark card.

`StandInSurface` rasterizes the content into a gamma UNORM texture. At the final UI pass it copies the current game image, blends the surface in gamma and converts back to the project color space. This keeps glyph coverage identical for light and dark text, including in a Linear project. The display routes pointer and keyboard input to the content panel; a top banner leaves game input available. The surface owns and releases its two render textures, material and panels. It runs only in the Editor.

Play Games fonts are [Google Sans Stand-in subsets](Fonts/README.md). Glyphs outside the subset use Unity's original LegacyRuntime font. Font weights are selected independently of the theme. Editor code loads the fonts and shader through AssetDatabase; they are outside Resources and no player assembly or serialized player asset references them.

Web frames preserve their aspect ratio while the viewport changes. The hidden browser restarts its screencast after the [CDP viewport-metrics acknowledgement](https://chromedevtools.github.io/devtools-protocol/tot/Emulation/#method-setDeviceMetricsOverride).

Scroll bars are hidden for every ScrollView drawn by a stand-in. Drag and wheel scrolling remain active. Each pack keeps its own decisions and data; the host only draws and routes input.

References: owner-supplied iOS 26 simulator alert/notification captures and Redmi Play Games captures; [Unity gamma panel rendering](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/UIElements.PanelSettings-forceGammaRendering.html); [Apple's current Game Center overlay](https://developer.apple.com/design/human-interface-guidelines/game-center); [Google Play in-app reviews](https://developer.android.com/guide/playcore/in-app-review). Game Center screens use pretend players and local entries; no captured account or avatar is bundled.
