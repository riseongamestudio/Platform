# RiseOn.Platform

What games and packs need from the device itself: its own dialogs, web and store pages that open over the game, and when the player really leaves the game and returns. In the Editor, stand-ins look and answer as the build target does.

Package `com.riseon.platform`, namespace `RiseOn.Platform`.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | Installation | Purpose |
|---|---|---|
| Unity 6000.7.0f1 or newer | Unity Hub | Editor and builds |
| [Odin Inspector](https://odininspector.com) 4.1 | By hand from the Asset Store, before this package | Every RiseOn package requires it |
| `com.riseon.core` | Automatic, RiseOn registry | Results, and the mark that keeps App Open ads away when the player comes back |
| `com.cysharp.unitask` | Automatic, OpenUPM registry | Async API |
| `com.unity.modules.androidjni`, `com.unity.modules.imageconversion`, `com.unity.modules.jsonserialize`, `com.unity.modules.uielements` | Automatic, built into Unity | Android bridge and the Editor's stand-ins |

The `ODIN_INSPECTOR_4_1` scripting symbol must be defined.

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.google", "com.cysharp", "com.annulusgames"] }
  ],
  "dependencies": {
    "com.riseon.platform": "1.8.0"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Platform.git`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.platform": "file:D:/path/to/Platform"`. Keep the registries above: the dependencies come from them.

## Overview

The package has no settings and needs no setup.

Android alerts use a Material window with a pack-owned centered layout: 28 dp corners, 24 dp padding, a scrolling message and fixed pill actions. The window uses the system sans-serif font. Back and outside taps do not dismiss an alert; cancellation still closes it.

`PlatformSdk.Colors` returns the semantic roles shared by pack UI. API 34 and newer read public semantic system resources; API 31–33 map the system tonal palettes as Compose does. Older Android versions and Android Editor stand-ins use [AOSP’s blue defaults](https://android.googlesource.com/platform/frameworks/base/+/a38d32bb09756370c5c28d210a051415e85e0be2/core/res/res/values/colors.xml). iOS keeps its pack colors.

This look is only for dialogs that RiseOn packs draw. A stand-in of a system or store screen, such as a permission or Google Play, is drawn from pictures of the real one and does not use `PlatformDialogStyle`. In a dialog with a long list of choices, the main and cancel actions stay in place while the others scroll.

The [Android compatibility rules](https://source.android.com/docs/compatibility/15/android-15-cdd#3_8_6_themes) prohibit OEM changes to Material theme attributes. The owned content avoids DeviceDefault widget and alert-layout variations. Device fonts and wallpaper colors still follow the player’s settings.

| | Android | iOS |
|---|---|---|
| `ShowAlertAsync` | The device's dialog | The device's alert |
| `OpenWebPageAsync` | The player's browser, in a tab over the game | Safari's page over the game |
| `OpenStorePageAsync` | The game's Google Play page in [Google's sheet](#google-plays-page) | The game's App Store page over the game |
| `RestartAppAsync` | A dialog with a single button that restarts the app | A dialog with a single button that [closes the app](#restarting-the-app) |

Closing a page returns to the game at once, except Google Play's, which can show its [home screen](#google-plays-page) first. Coming back from any of them does not count as a new visit, so RiseOn Ads shows no App Open ad.

On iOS the store page is found by the bundle identifier, so it works once the game is on sale.

### Google Play's page

The page is Google's [inline install](https://developer.android.com/distribute/marketing-tools/inline-installs) sheet. Google decides what is behind it:

| The game | Behind the sheet | Back to the game |
|---|---|---|
| Most games | Google Play's home screen | Back twice |
| Large games that Google accepts | The game | Back once |

- Google accepts a game that meets its [quality criteria](https://developer.android.com/quality/core-value/app-eligibility) and the thresholds of its [premium growth tools](https://google.play/business/guides/premium-growth-tools/), for example 1.6 million monthly players and as many active installs, or $40,000 a month in sales.
- Only for such a game, turn on [Inline install](https://play.google.com/console/developers/app/advanced-distribution?tab=inlineInstalls) in the Play Console. For other games the choice can be ticked but changes nothing.
- Open the page only when the player taps a button, and give no reward for it.
- Google Play before version 40.4 opens the page in its own app instead, and Back can show its home screen before the game. A phone without Google Play opens the page in the browser.

### Restarting the app

For a change the running game cannot follow, such as another player's save. The dialog has one button, so the player cannot go on without it. iOS lets no app start itself again: the button closes it, and the player opens it again. The words are yours, so choose them by `IsIOS`:

```csharp
using Cysharp.Threading.Tasks;
using RiseOn.Platform;

public static class AccountRestart {
    public static UniTask AskAsync() => PlatformSdk.IsIOS
        ? PlatformSdk.RestartAppAsync("Account changed", "Close the game, then open it again.", "Close game", reopen: "Tap to continue playing.")
        : PlatformSdk.RestartAppAsync("Account changed", "Restart the game to continue.", "Restart");
}
```

The game still runs behind the dialog. When it can save then, pass the save as `beforeRestart`: it runs once the player has pressed the button. `PlayerPrefs` are saved for you.

On iOS, pass `reopen`, such as "Tap to continue playing", to show a notification right after the app closes. Tapping it opens the app again. Only players who already allowed notifications see it: the package never asks for the permission, so keep the words of the dialog complete without it. It needs no other package, and RiseOn Notification does not report it to the game.

Apple [advises against](https://developer.apple.com/library/archive/qa/qa1561/_index.html) apps that close themselves, so keep it for the rare case that needs it. In the Editor, Play mode starts again, or stops when it looks like iOS.

### In the Editor

| | What Play mode shows |
|---|---|
| Look | iOS or Android, as the active build target is; light or dark, as the Editor's theme is |
| Dialog | A stand-in that returns the chosen action |
| Permission | A stand-in of the system's question, for the packs that ask one. The game stops behind it, as on a device |
| Web page | The page itself, which can be scrolled and tapped, at the size of the Game view |
| Store page | A stand-in with the game's name and icon. On Android, closing it shows Google Play's home screen first, as on a phone |

The web page is drawn by a browser of the computer that runs hidden: the default one when it is based on Chromium, such as Chrome, Edge or Brave, otherwise another installed one that is. On a computer without one, such as a Mac that only has Safari, the stand-in shows the address and a button that opens it in the browser.

`PermissionQuestion.Screen = PermissionQuestion.Form.Friends` selects the captured Game Center alert or Play Games gaming-community sheet. Set `PlayerName` from the simulated signed-in account; the Android card stays white in either theme. Other permission forms keep their own appearance.

In batch mode a page counts as closed at once.

## Quick start

```csharp
using Cysharp.Threading.Tasks;
using RiseOn.Platform;
using UnityEngine;

public sealed class SettingsScreen : MonoBehaviour {
    public void OnSupportClicked() { OpenSupportAsync().Forget(); }

    private async UniTaskVoid OpenSupportAsync() {
        var page = await PlatformSdk.OpenWebPageAsync("https://example.com/support", destroyCancellationToken);
        if (!page.IsSuccess) Debug.LogWarning(page.Error);
    }

    public async UniTask<bool> ConfirmResetAsync() {
        var chosen = await PlatformSdk.ShowAlertAsync(new PlatformAlert("Reset progress?", "This cannot be undone.", new[] {
            new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel),
            new PlatformAlertAction("Reset", PlatformAlertActionStyle.Destructive)
        }), destroyCancellationToken);
        return chosen == 1;
    }
}
```

## Components

| Component | Purpose |
|---|---|
| `PlatformSdk.ShowAlertAsync` | Shows the device's dialog and returns the index of the chosen action. |
| `PlatformSdk.OpenWebPageAsync` | Opens a web page over the game and completes when the player is back. |
| `PlatformSdk.OpenStorePageAsync` | The same for the game's store page. |
| `PlatformSdk.RestartAppAsync` | Shows a dialog with a single button, then [restarts the app](#restarting-the-app); on iOS it closes it. |
| `PlatformSdk.LeaveAsync` | For a screen that other code opens, such as the system's settings: marks it, opens it, and completes when the player is back. |
| `PlatformSdk.ObservePlayer` | Tells when the player really leaves for the home screen or another app, and returns. A screen over the game is not a leave. |
| `PlatformSdk.IsIOS`, `IsDark` | What the device is, or what the Editor stands in for. |
| `PlatformSdk.Colors` | Semantic roles for pack UI, read again on each redraw. |
| `PlatformDialogStyle` | Shared Android card, type and pill styling for UI Toolkit. |
| `PlatformStandIn` | Editor only: base class for a pack's own stand-in of a system or store screen, including a banner at the top that leaves game input available. |
| `PermissionStandIn.AskAsync` | Editor only: the system's question whether the game may do something, such as send notifications. |

`OpenWebPageAsync` and `OpenStorePageAsync` return a `PlatformCode`:

| Code | When | What the game does |
|---|---|---|
| Closed | The page opened and the player is back | Go on |
| Unavailable | No connection, no browser, or a game that the store does not list yet | Tell the player to try again later |
| Unsupported | Not on Android, iOS or in the Editor | Hide the button |

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT; see [LICENSE.md](LICENSE.md). The Android CAM16 implementation is adapted from [AndroidX Core](https://android.googlesource.com/platform/frameworks/support/+/androidx-main/core/core/src/main/java/androidx/core/content/res/CamColor.java) under the [Apache License 2.0](Runtime/Platforms/Android/RiseOnPlatform.androidlib/LICENSE-AndroidX.txt).

The captured Play Games stand-ins use static instances of [Google Sans](https://github.com/google/fonts/tree/main/ofl/googlesans), distributed under [SIL OFL 1.1](Runtime/Platforms/Editor/Fonts/OFL.txt). Other stand-ins retain their typefaces.

Editor rendering and reference measurements are described in the [stand-in notes](Runtime/Platforms/Editor/README.md).
