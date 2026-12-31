# Change log

## [1.8.1] - 2027-01-01

- Editor: a stand-in no longer copies the game's picture to draw over it. In URP the game behind turned black on Direct3D 12 and upside down on Direct3D 11, also after the screen closed. Stand-ins draw straight over the game again, with their see-through colors adjusted for a Linear project.
- Editor: text of a stand-in and of `PlatformDialogStyle` shows again from the second Play when the project skips the domain reload. It threw `MissingReferenceException`.

## [1.8.0] - 2026-12-31

- Editor: permissions and alerts share one iOS 26 card with the captured translucency and pill contrast. Play Games friends access stays white in either theme.
- Editor: blend stand-ins in gamma space through a shared surface so text retains its weight in a Linear project. Scroll views hide their idle bars while keeping drag and wheel input. Web frames keep their aspect ratio during viewport changes.
- Editor: bundle Latin and Vietnamese Google Sans Stand-in subsets under SIL OFL 1.1, with the original runtime font as fallback. The two fonts total 179,364 bytes and have no player references.
- Editor: add nonblocking top banners, shared Game Center headings and avatars, and constrained store sheets for pack-owned system screens.
- Editor: Google Play's screens use its current blue and dark page, as the store shows on a phone now. Play Games' own pages stay green.

## [1.7.0] - 2026-12-31

- Android: the dialog looks the same on every phone, whoever made it: Material 3 with pill buttons, in the colors of the player's wallpaper from Android 12. The Editor shows the same dialog.
- Android: a long message scrolls while the buttons stay in place.
- Add `PlatformSdk.Colors` and `PlatformDialogStyle`, for packs that draw a dialog of their own in the same look.

## [1.6.0] - 2026-12-28

- Add `PermissionStandIn`, the Editor's stand-in of the question iOS and Android ask before a permission, for packs that ask one.
- In the Editor, the two buttons of an iOS dialog stand one under another when a label does not fit in half the dialog, as on a device.
- Android: the dialog has Material 3's round corners and plain-case buttons on every phone. It is still the system's own, but many phone makers leave its old square corners and capitals. The buttons now fit side by side more often.
- Android: a dialog with a cancel and a destructive action shows them together at its end, the cancel one first.

## [1.5.0] - 2026-12-25

- iOS: `RestartAppAsync` can show a notification right after the app closes, which opens it again when tapped. Pass its words as `reopen`. Only players who already allowed notifications see it.

## [1.4.0] - 2026-12-25

- Add `PlatformSdk.RestartAppAsync`, for a change the running game cannot follow. A dialog with a single button restarts the app on Android. iOS lets no app do that, so there the button closes it.

## [1.3.0] - 2026-12-24

- Removed the build reminder about Inline install, its settings page and its CLI action. Google lets only large games open its sheet right over the game, so turning it on changes nothing for the others. Delete `ProjectSettings/RiseOnPlatform.asset` if you have it.
- In the Editor, closing the Google Play stand-in shows Google Play's home screen before the game, as on a phone.

## [1.2.0] - 2026-12-24

- Every Android build reminds you to turn on Inline install in the Play Console, until you say that it is on: Unity's Build buttons show a window, other builds log a warning. The answer is also in Project Settings > RiseOn > Platform. The CLI action is `platform.inline-install.confirm`.

## [1.1.1] - 2026-12-24

- Fixed: a web or store page that closes at once, as in batch mode, threw a `NullReferenceException`.
- The README says where to turn on the Google Play sheet for a game, and what players see while it is off.

## [1.1.0] - 2026-12-24

- Android: the game's Google Play page slides up over the game, and one Back returns to it. Google Play before version 40.4 opens the page in its own app as before. The owner of the Play Console account accepts Google's [Inline Install terms](https://developer.android.com/quality/core-value/app-eligibility).
- In the Editor, the stand-in of the Google Play page slides up over the game too.

## [1.0.0] - 2026-12-24

First version. It replaces `com.riseon.core.platformkit`.

- The device's own dialog, a web page and the store page over the game, and when the player really leaves the game and returns.
- In the Editor, stand-ins look and answer as the build target does, in the Editor's light or dark theme. A web page shows the real page.
