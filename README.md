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
    "com.riseon.platform": "1.2.0"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Platform.git`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.platform": "file:D:/path/to/Platform"`. Keep the registries above: the dependencies come from them.

## Overview

The package works without setup. For an Android game, turn on [Inline install](#google-play-over-the-game) in the Play Console and say so in **Project Settings > RiseOn > Platform**; every Android build reminds you until then.

| | Android | iOS |
|---|---|---|
| `ShowAlertAsync` | The device's dialog | The device's alert |
| `OpenWebPageAsync` | The player's browser, in a tab over the game | Safari's page over the game |
| `OpenStorePageAsync` | The game's Google Play page [over the game](#google-play-over-the-game) | The game's App Store page over the game |

Closing a page returns to the game at once. Coming back from any of them does not count as a new visit, so RiseOn Ads shows no App Open ad.

On iOS the store page is found by the bundle identifier, so it works once the game is on sale.

### Google Play over the game

The page uses Google's [inline install](https://developer.android.com/distribute/marketing-tools/inline-installs), which Google calls a test feature:

- Turn it on once for each game in the Play Console: [Test and release > Advanced settings > Inline install](https://play.google.com/console/developers/app/advanced-distribution?tab=inlineInstalls). The link asks for the developer account and the game, then opens that tab. Turning it on accepts Google's terms.
- Then tick **Inline install is on** in **Project Settings > RiseOn > Platform**, or run the CLI action `platform.inline-install.confirm` with `{"on":true}`. No API can check the Play Console, so every Android build reminds you until then: Unity's Build buttons show a window that can open the Console, tick it or skip this time, and builds from code, the CLI and CI log a warning. No build stops. The tick is saved in `ProjectSettings/RiseOnPlatform.asset` for the current package name: commit it. A project copied for another game is reminded again.
- While it is off, a published game still gets the sheet, but over Google Play's home screen instead of over the game, and the player presses Back twice to return.
- Open the page only when the player taps a button, and give no reward for it.
- Google Play before version 40.4 opens the page in its own app instead, and Back can show its home screen before the game. A phone without Google Play opens the page in the browser.

### In the Editor

| | What Play mode shows |
|---|---|
| Look | iOS or Android, as the active build target is; light or dark, as the Editor's theme is |
| Dialog | A stand-in that returns the chosen action |
| Web page | The page itself, which can be scrolled and tapped, at the size of the Game view |
| Store page | A stand-in with the game's name and icon |

The web page is drawn by a browser of the computer that runs hidden: the default one when it is based on Chromium, such as Chrome, Edge or Brave, otherwise another installed one that is. On a computer without one, such as a Mac that only has Safari, the stand-in shows the address and a button that opens it in the browser.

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
| `PlatformSdk.LeaveAsync` | For a screen that other code opens, such as the system's settings: marks it, opens it, and completes when the player is back. |
| `PlatformSdk.ObservePlayer` | Tells when the player really leaves for the home screen or another app, and returns. A screen over the game is not a leave. |
| `PlatformSdk.IsIOS`, `IsDark` | What the device is, or what the Editor stands in for. |
| `PlatformStandIn` | Editor only: base class for a pack's own stand-in of a system or store screen. |

`OpenWebPageAsync` and `OpenStorePageAsync` return a `PlatformCode`:

| Code | When | What the game does |
|---|---|---|
| Closed | The page opened and the player is back | Go on |
| Unavailable | No connection, no browser, or a game that the store does not list yet | Tell the player to try again later |
| Unsupported | Not on Android, iOS or in the Editor | Hide the button |

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT; see [LICENSE.md](LICENSE.md).
