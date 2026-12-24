# Change log

All notable changes to `com.riseon.packagename` are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Breaking baseline

- New packages require Unity 6000.7.0f1 or later (`unity: "6000.7"`, `unityRelease: "0f1"`). Development, CI and consumers share this minimum. Existing packages adopting this minimum must raise their major version.
- Template CI reads its candidate checkout revision from the caller's own immutable pin, rejects tooling configured with an older Unity host before init, and checks the minimum and root/monorepo init output. The template repository skips the package release job; its `1.0.0` is a new-package placeholder, not a new template release. No template tag is required.

- Do not use `dotnet test` to run a console contract, even when the project has the Test SDK and adapter; VSTest coverage requires a library or a project without an executable output type.

- Use `dotnet run` for console contracts; lint and prepush count `dotnet test` only when the project declares a supported VSTest SDK and framework adapter. An exit code of zero without running `Main` does not provide test coverage.

- Help-only commands, list-only commands, and dynamically selected project paths do not count as executed tests; analyzer contracts follow the CLI parser and retain the reusable workflow report path.

- Declare tests with a directly executable command when a script has no static contract; docstrings and unreachable branches do not count as coverage.

- Preserve diagnostics for every prepush run and verify every command, job, ref, and OS before release; the native session report states the limits of its evidence.

- Preserve all standards links with immutable tooling pins; prepush and new-module instructions remain inline. Release verification runs each required OS once on the exact candidate SHA, with an isolated environment for each job; retain failed evidence and rerun only the corrected affected step.

### Fixed

- Authors and publishers follow the optional-module and pack-specific rules, connect every test and contract to CI, and run prepush on every required OS before pushing; completion requires green CI at the tag SHA on both the tag and main. Documentation-only changes do not publish a package version.

- Maintainers use tooling that copies the specified Odin SDK even when the SDK or DLL is ignored by Git; sandbox documentation describes the no-Odin gate precisely. Pack authors keep the package snapshot according to Git policy and verify source safety. Tooling pin changes do not publish a package version.

- Tooling now distinguishes ignored cache metadata from real `E_META` errors and compiler diagnostics from Unity ILPP logs. Init fixtures cover root and monorepo caches with sidecars; a real orphan sidecar remains an error.

- Init checks root and monorepo files against Git blob bytes at the selected skeleton revision, including clean Windows checkouts with `core.autocrlf=true`; CRLF in the working tree does not change `.npmignore` comparison.

- Tooling sidecars follow one validator policy for worktree, ref, and archive; package archives exclude tooling sources and sidecars through `.npmignore` or export-ignore. Maintainers update the tooling pin together with launcher and workflow without publishing a package version.

- New Unity `.meta` files for validator-exempt template tooling are ignored while valid tracked sidecars are preserved. Init copies the complete `.gitignore` from the selected skeleton revision; existing packs merge those rules manually.

- A boot step starts from `Templates~/BootStep.cs.txt`, written for `com.riseon.bootstrap` 8: its defaults live in the step, it reports failures with the actions it supports, and the project decides what happens on the Bootstrap settings page.

- Template rollout uses a public UPM revision; the default check verifies the pin, bundle, and reusable workflow over the network before init, preventing a SHA that exists only locally.

- Authors and reviewers follow the template and init onboarding contract for commits, component layout and hooks, symmetric API families, and package/repository descriptions; the pin, digest, and both callers use the reviewed UPM revision.

- Template checks cover the CONTRIBUTING rules and init output for root and monorepo projects; the local check does not replace loading the pinned revision from the network before handoff.

- Template init preserves GUIDs on rerun and the validator passes on Windows and Linux; the skeleton has no shared `.meta` files.

- Launcher, lint, and release use one tooling revision; the validator checks metadata and GUIDs at the `.androidlib` plugin root.

### Shared

- The launcher, checklist, and lint/release workflows use one UPM revision with SHA and digest verification. Developers run `python tools/riseon.py check` as documented, while tooling remains outside the package archive.

- Users find the source repository from package metadata and install the manifest version shown in README examples. Maintainers verify C# bytes in the worktree, Git blob, and archive before release; the version stays unchanged until release.

### Added

- Authors select sorting order from CONTRIBUTING: game UI 0-9999, Scene overlays 10000-19999 (default 15000), Debug-drawn content 20000-29999, and native/OS simulation in the Editor 30000-32767; each pack documents only its own range.
- New packs include launcher SHA/digest checks, lint/release workflow pins at one revision, a review checklist, and root/monorepo/sandbox instructions.

### Fixed

- Integrators can validate the pin with an empty bootstrap cache and verify standards and workflow links; HTTP 404 keeps handoff incomplete.
- The C# skeleton uses BOM, CRLF, and no final newline, with repository metadata and a package-specific installation marker.
- Requirements documents the licensed Odin SDK installation for projects that do not have Odin yet.

### Upgrade

- Create an empty target repository with init, keep repository/package/namespace/path separate, and review the diff before applying it.
- Keep the same SHA in `riseon-tooling.json`, both workflows, and `tooling-sha`; install the pinned requirements, generate package metadata in a separate sandbox, and copy reviewed sidecars back.
- Keep the template placeholder at its current version; do not create a tag or release for template-only changes.

## [1.0.0] - YYYY-MM-DD

### Added

<!-- Record the first release contents here and replace YYYY-MM-DD with the tag date. -->
