# RiseOn.PackageName

<!-- Read CONTRIBUTING.md before creating a package. -->

Describe what the package does and when developers should use it.

Package `com.riseon.packagename`, namespace `RiseOn.PackageName`.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | How to provide it | Purpose |
|---|---|---|
| Unity 6000.7.0f1 or later | Install the editor and declare `unity: "6000.7"`, `unityRelease: "0f1"` in `package.json` | Minimum supported editor for development, CI, and consumers |
| Odin Inspector | Install the licensed SDK from the Asset Store before opening Unity | Required by every RiseOn package; the Requirements assembly reports a clear error when it is absent |

Every runtime and editor assembly must retain its `ODIN_INSPECTOR_4_1` define constraint. Only `Editor/Requirements` is allowed to compile without that define so a project receives the diagnostic instead of a hidden fallback.

## Installation

Add the RiseOn registry with scope `com.riseon` to `Packages/manifest.json`, then add:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [{"name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"]}],
  "dependencies": {"com.riseon.packagename": "1.0.0"}
}
```
<!-- /riseon:self-install -->

Git URL installation is also supported:

```text
https://github.com/riseongamestudio/PackageName.git
```

For local development use `"com.riseon.packagename": "file:D:/path/to/PackageName"`. Keep registry dependencies in the project manifest when installing by Git URL or by a local file.

## Overview

Describe the public runtime and editor components here. Keep this section limited to the current implementation.

## Quick start

Document the shortest working integration path here. Include a compiling example and the expected result.

## Components

| Component | Purpose | Details |
|---|---|---|

Link each component README from this table when a component has authoring guidance that cannot be inferred from its source.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT; see [LICENSE.md](LICENSE.md).
