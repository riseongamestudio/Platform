# Create and contribute to a RiseOn package

Authors and reviewers read the [UPM contribution rules](https://github.com/riseongamestudio/upm/blob/2692da467eb5cc036c07d7bcb757260535cedaba/CONTRIBUTING.md), [code standard](https://github.com/riseongamestudio/upm/blob/2692da467eb5cc036c07d7bcb757260535cedaba/docs/standards/code.md), [Editor UI standard](https://github.com/riseongamestudio/upm/blob/2692da467eb5cc036c07d7bcb757260535cedaba/docs/standards/editor-ui.md), [documentation standard](https://github.com/riseongamestudio/upm/blob/2692da467eb5cc036c07d7bcb757260535cedaba/docs/standards/documentation.md), and [release standard](https://github.com/riseongamestudio/upm/blob/2692da467eb5cc036c07d7bcb757260535cedaba/docs/standards/release.md).

Keep const names PascalCase, private/internal fields lowerCamelCase, comments in American English, and C# files in UTF-8 BOM + CRLF without a final newline. Reviewers check real extension roles, SDK errors, and fallbacks that hide errors. Direct API or data changes require migration notes in `[Unreleased]` and may require a major version; compatible API additions are minor; bug, documentation, and byte changes are patch. UI changes use Utils and preserve screenshots and interaction evidence. Lint does not prove UX or native runtime behavior.

## Preparation

Authors, reviewers, and tooling/test runners must not change machine-wide or account-wide settings such as PATH, account environment variables (`HKCU\Environment`), shell profiles, `/etc/paths.d`, certificate stores, Unity EditorPrefs/registry, or `git config --global`. Configure only child processes. Route dotnet through `riseon.dotnet_process.dotnet_env`; real-tool tests use `guard_user_wide_state` and prove that the guard catches changes with a fake registry or temporary HOME. The Unity harness and PowerShell/sh scripts follow the same rule. The tooling may remove only obsolete analyzer PATH/profile entries that it created, once, and reports the count; contributors do not perform a general cleanup.

When a test opens Unity, pass `unity=True` to the guard and avoid another Editor writing state at the same time. Do not attribute an external Unity session's project, license, or session changes to the tool under test; never print registry values that may contain credentials.

Keep diagnostics for every prepush run, including native exit code, stdout/stderr, job/command/cleanup markers, session IDs, and payload checksums. Do not discard a failed run because a rerun passed. Release gates check every command in order with workflow, job, matrix, ref, and OS.

Coverage accepts direct workflow commands when scripts contain control flow or dynamic commands. Static coverage accepts only unconditional shell commands and Python subprocesses with literal argv/cwd and error propagation. A docstring, comment, or uncalled function does not prove that a test ran.

Console contracts use `dotnet run --project <literal.csproj>` with assertions in `Main`. `dotnet test <literal.csproj>` counts only for a VSTest project with a supported framework and adapter declared directly and unconditionally. Restore, build, `IsTestProject=true`, or exit 0 alone do not prove execution. Use the canonical parser for configuration/framework/runtime/verbosity/architecture/OS and no-build/no-restore; application arguments require an adapter. A project using imported props/targets, a custom SDK, conditional MSBuild, excluded assets, or an unsupported test platform is not covered merely because its directory is named `Tests`.

The prepush command runs from the pinned UPM revision and checks all workflow jobs on each configured OS. A failed or missing job blocks release. Every project test, including `Tests~` and `Generator~/Tests`, must execute through `dotnet run` or `dotnet test`.

Run `python <clone-upm>/tools/riseon/cli.py prepush --root <repo-pack> --tag <tag-to-release>` for the exact committed SHA before pushing. The command expands every workflow job, matrix, and reusable workflow at its pin. Windows runs locally; macOS and Linux use hosts configured outside the repository in `~/.riseon/prepush.json` or `RISEON_PREPUSH_CONFIG`. Do not commit host addresses, keys, or credentials. A missing host, missing local equivalent, or failed OS blocks release, and `release`/`--resume` repeats this gate before publishing.

Keep diagnostics for green and failed runs: session IDs, payload checksums, job/command/cleanup markers, native exit codes, and redacted stdout/stderr. A `SERVED_VERIFIED` result requires the exact tag SHA and all tag/main push workflows to be completed successfully (or validly skipped).

## Optional modules and separate packs

Keep an extension as a module in the main pack only when all three conditions hold: another RiseOn pack is required to enable it, that pack means the feature is wanted, and the module adds no third-party SDK or native dependency. Give the module its own asmdef with the other pack reference, supported-major `versionDefines`, and `defineConstraints`; do not declare the optional pack in the main package manifest. Keep `#if` out of the core and connect the module to the core extension point.

Store module fields in the main pack's settings asset using a type owned by the main pack so removing and reinstalling the optional pack preserves configuration. Show the module beside the related setting. When missing, show the required package/version and an Install action using the Utils PackAdapters pattern. Warn about an incompatible major version in Issues rather than disabling silently. CI compiles and tests with and without the optional pack.

Create a separate pack when any condition is missing. Provider features such as Ads mediation or Analytics providers are listed through PackAdapters with Install/Update/Uninstall. A self-contained pack such as Data or Achievement must not mention or suggest its optional cloud pack; the extension has its own settings page. The monorepo README still lists every package.

Install Git, Python 3.11+, Unity Hub, and Unity 6000.7.0f1 with Android/iOS modules and a valid Unity license. Declare `"unity": "6000.7"` and `"unityRelease": "0f1"` in `package.json`. Use Unity 6000.7.0f1 or later for development, CI, sandbox and consumer checks. This baseline increase is a breaking change for existing packages: raise their major version and document the upgrade. Do not add compatibility branches for older editors. Odin profile runs require a licensed Odin SDK. Release and registry work require repository/Actions access and approved source ownership.

Review optional module APIs, settings and extension points against the code standard. Keep provider features in PackAdapters with Install/Update/Uninstall actions. A self-contained pack must not mention an optional cloud extension in its core README or manifest. Reviewers check real SDK errors and fallbacks; lint does not prove UX, native behavior, or accessibility.

## Template and package versions

PackageTemplate is a GUID-free starter. Its `package.json` version `1.0.0` is the default for a new independent package; it is not the release version of this template repository. Init selects the target version with `--version` and replaces the installation example and manifest together. Do not tag or publish the placeholder package. Existing packages that raise their Unity minimum to 6000.7.0f1 need a new major version and migration notes; keep old tags and released assets immutable.

Before init or release, regenerate each caller's own tooling pin with the approved public updater, review its dry-run and verify the generated pin and workflow files. The reviewed tooling must use the same minimum Unity editor. A template source change alone does not update a generated pin or prove a hosted/Unity gate.

## Initialize from the template

Clone PackageTemplate as a read-only source and keep its complete Git history so init can read a pinned blob. Run the following from the template clone and choose a new empty destination outside it:

```powershell
$source = (Get-Location).Path
$templateSha = git rev-parse HEAD
$toolingSha = (Get-Content -Raw riseon-tooling.json | ConvertFrom-Json).commit
$bundle = python -B tools/riseon.py bootstrap | ConvertFrom-Json
python -m pip install -r $bundle.requirements
$destination = Join-Path (Split-Path $source -Parent) 'Studio Toolkit'
```

`bootstrap` downloads the pinned bundle, checks its digest, and reports the requirements path. The launcher uses `.riseon-cache/<SHA>` and stops on a digest mismatch. A local UPM clone at the pinned SHA may be selected with `--tooling-root <clone-upm>`; the launcher checks both HEAD and bytes. Update `riseon-tooling.json`, workflow `uses`, and `with.tooling-sha` together. The pinned UPM commit must be public before bootstrap on a new machine or in Actions.

## Validate a pin

Use a copy containing only the launcher and pin so the current clone cache cannot hide a download failure:

```powershell
$probe = Join-Path ([IO.Path]::GetTempPath()) ('riseon-bootstrap-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path "$probe/tools" | Out-Null
Copy-Item -LiteralPath tools/riseon.py -Destination "$probe/tools/riseon.py"
Copy-Item -LiteralPath riseon-tooling.json -Destination "$probe/riseon-tooling.json"
python -B "$probe/tools/riseon.py" bootstrap
if ($LASTEXITCODE -ne 0) { throw 'Pinned tooling bootstrap failed; integration is incomplete.' }
$pin = Get-Content -Raw riseon-tooling.json | ConvertFrom-Json
$remote = "https://raw.githubusercontent.com/$($pin.repository)/$($pin.commit)"
foreach ($relative in @('CONTRIBUTING.md', 'docs/standards/code.md', 'docs/standards/editor-ui.md', 'docs/standards/documentation.md', 'docs/standards/release.md', 'docs/access.md', 'docs/sandbox.md', '.github/workflows/pack-lint.yml', '.github/workflows/pack-release.yml')) {
    Invoke-WebRequest -Uri "$remote/$relative" -Method Head -ErrorAction Stop | Out-Null
}
```

Keep the bootstrap output and link results for the same SHA. An HTTP 404 blocks handoff until the approved revision is available remotely; `--tooling-root` proves only the local copy. When changing a revision, review the bundle and update its SHA/digest, both workflow pins, and every revision link together.

## One package at the repository root

Keep repository name, package ID, and namespace independent. For `StudioToolkit`, `com.riseon.widget`, and `RiseOn.Widget`:

```powershell
python -B tools/riseon.py init --root "$destination" --repo riseongamestudio/StudioToolkit --package com.riseon.widget --namespace RiseOn.Widget --path . --description 'Reusable widget controls for Unity' --template-root "$source" --template-sha $templateSha --tooling-sha $toolingSha --dry-run
python -B tools/riseon.py init --root "$destination" --repo riseongamestudio/StudioToolkit --package com.riseon.widget --namespace RiseOn.Widget --path . --description 'Reusable widget controls for Unity' --template-root "$source" --template-sha $templateSha --tooling-sha $toolingSha --apply
```

## Monorepositories

Use a separate empty destination and place each package one level below the root. For `StudioFirebase` with `Core` and `RemoteConfig`, run init once for each package, using `--add-package` for the second package. Verify Git URLs use `?path=/Core` or `?path=/RemoteConfig`, repository.directory matches the folder, and documentation URLs use the package tag and folder. Declare a dependency only when code really needs it; package IDs are not inferred from repository names. The root README must list every package and the release tag is `<package-id>/<version>`.

## Finish a new repository

Repeat the same init arguments before customization to check `ALREADY_INITIALIZED`; init preserves existing metadata and refuses different file contents. Use `--add-package` for another package and merge a customized root README manually. If a write is interrupted, inspect `.riseon-state/init.json` and the diff before retrying; do not reset the repository to hide the transaction.

Init creates the package, configuration, workflow, and standard guidance. Copy `tools/riseon.py`, `riseon-tooling.json`, and the pull-request template only after confirming that the destination paths are empty. Add export-ignore rules for tooling, configuration, and documentation that must not enter the package archive. Keep the generated `*.cs -text whitespace=cr-at-eol` rule. If a write is interrupted, inspect `.riseon-state/init.json` and the diff; do not reset the repository to hide the transaction.

The archive normally excludes `.github`, `tools`, `riseon-pack.json`, `riseon-tooling.json`, `CONTRIBUTING.md`, and the editor configuration through `.gitattributes` export-ignore rules. The package `.npmignore` applies the same policy to npm archives while retaining runtime, editor, samples, and license files.

Write the real package README, description, dependency table, examples, and `[Unreleased]` notes. The root README of a monorepo lists every package. The skeleton contains no GUID `.meta` files; Unity must assign a unique GUID to each new pack.

## Sandbox and pre-commit checks

Use the [public sandbox recipe](https://github.com/riseongamestudio/upm/blob/2692da467eb5cc036c07d7bcb757260535cedaba/docs/sandbox.md) with a new output directory outside the repository and a finite timeout. Check both `no-odin` and `odin` profiles; for monorepos pass one `--source` per package. Unity creates `.meta` files in the copy; compare the inventory and copy only the required new sidecars back, preserving existing GUIDs and checking for duplicates. Keep evidence outside the repository and never upload a licensed SDK.

For a Windows check, use `python -B tools/riseon.py check --root <destination> --all --worktree --json-output <outside-repository>/worktree.json`, then run the same command with `--ref HEAD`. The no-Odin profile may report only the documented Requirements diagnostics. The Odin profile must compile the full closure and import its Unity assets; parse or import errors block acceptance even when Unity exits zero.

Run the validator on the worktree and after commit on `--ref HEAD`. Do not upload the sandbox or a licensed SDK. Release uses the shared runbook, approves semver and dependencies before tagging, and verifies assets, Index, and served receipts. A root pack uses `v<version>`; a monorepo uses `<package-id>/<version>`.

## Sorting and Bootstrap

Use sorting ranges 0-9999 for game UI, 10000-19999 for Scene overlays, 20000-29999 for Debug, and 30000-32767 for native/OS emulation in the Editor. Each pack documents only its own range.

For a boot step, copy `Templates~/BootStep.cs.txt` into the runtime assembly and replace `#SCRIPTNAME#` and `#NAMESPACE#`. Add `com.riseon.bootstrap` and `com.cysharp.unitask` to the package dependencies, reference `RiseOn.Bootstrap` and `UniTask` in the asmdef, and implement `ExecuteAsync`. The step reports every failure with the actions it supports; the project chooses what happens on the Bootstrap settings page, so a pack never decides that for the game. Add tests using `RiseOn.Bootstrap.Testing`, which compile when the project lists `com.riseon.bootstrap` under `testables`.

## Consumer acceptance and file format

Before release, run `consumer-check` once with Odin and once without Odin against exact registry versions, keeping evidence outside the project. The Odin profile must compile the complete RiseOn closure and load its Unity assets. The no-Odin profile may show only the documented Requirements errors. Parse/import errors block acceptance even when Unity exits 0.

Use `python <clone-upm>/tools/riseon/cli.py consumer-check --manifest <manifest.json> --project <fresh-project> --output <evidence> --profile odin --odin-source <licensed-Sirenix> --unity <Unity.exe> --timeout 900` and repeat with `--profile no-odin`. Do not use `file:` dependencies or testables in this fresh consumer check; unpublished packs are tested in a separate sandbox.

Apply BOM/CRLF/no-final-newline only to `.cs`. Unity YAML assets must end with a newline. Stage new source before worktree checks, sandbox creation, or analyzer fingerprints. Update tooling pins with `python <clone-upm>/tools/riseon/cli.py update-tooling --root <repo-pack> --tooling-root <clone-upm> --tooling-sha <40-hex-SHA> --dry-run`, review the files, then use `--apply`.

## Repository metadata

`package.json` must contain a non-empty English `description` and at least one lowercase domain `keyword`. After creating or releasing a repository, run:

```powershell
python <clone-upm>/tools/riseon/cli.py repo-meta --check --repo <RepoName>
python <clone-upm>/tools/riseon/cli.py repo-meta --apply --repo <RepoName>
```

The CLI reads `package.json` and `riseon-pack.json` as the source of truth and synchronizes description, topics, and homepage through GitHub. Repositories without a package manifest use a validated repository-owned `repo-meta.json`. Published and in-development packages and mirrors use `unity`, `upm`, and `package`. Templates keep `template` and omit both `package` and `project`. `openupm` and its homepage are added only after an OpenUPM lookup confirms registration. README, CHANGELOG, and CONTRIBUTING are English documentation for pack users and maintainers. Odin Inspector is required for every RiseOn package; install the licensed SDK before opening Unity.

Package `keywords` describe the domain. The tooling owns the infrastructure topics `unity`, `upm`, `package`, and `openupm`; writing them in `keywords` cannot claim registry registration. For a monorepo, the homepage targets a package whose registration was confirmed. Every configured package path must remain inside its checkout, including after resolving filesystem links. Local and remote checks use the same manifest selection and validation rules; unreadable or malformed sources fail the check.
