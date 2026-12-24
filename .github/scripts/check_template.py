"""Exercise the actual GUID-free skeleton through the pinned init and validator."""
import argparse
import hashlib
import json
import importlib.metadata
import os
import re
from pathlib import Path
import subprocess
import sys
import tempfile
import urllib.request

ROOT = Path(__file__).resolve().parents[2]


def run(args, cwd=ROOT):
    result = subprocess.run(list(map(str, args)), cwd=cwd, capture_output=True, timeout=180, env=dict(os.environ, GIT_OPTIONAL_LOCKS="0", GIT_TERMINAL_PROMPT="0", GCM_INTERACTIVE="Never", GIT_ASKPASS=""), creationflags=(subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0))
    if result.returncode:
        sys.stderr.write(result.stdout.decode("utf-8", "replace"))
        sys.stderr.write(result.stderr.decode("utf-8", "replace"))
        result.check_returncode()
    if result.stderr:
        sys.stderr.write(result.stderr.decode("utf-8", "replace"))
    return result.stdout


def fixture_meta(root, folder):
    package = root if folder == "." else root / folder
    # These GUIDs exist only in disposable static fixtures. Unity import/compile
    # remains a separate sandbox check with the project's licensed SDKs.
    leaves = [p for p in package.rglob("*") if p.is_file()
              and not any(part.startswith((".", "~")) or part.endswith("~") for part in p.relative_to(package).parts)
              and not p.name.endswith(".meta")]
    paths = set(leaves)
    for path in leaves:
        paths.update(p for p in path.parents if p != package and package in p.parents)
    for path in paths:
        identity = root.name + "/" + path.relative_to(root).as_posix()
        guid = hashlib.sha256(identity.encode()).hexdigest()[:32]
        Path(str(path) + ".meta").write_bytes(("fileFormatVersion: 2\nguid: " + guid + "\n").encode())


def check_standards(contributing, pin, tooling_root, documents):
    links = re.findall(r"https://github.com/riseongamestudio/upm/blob/([^/)]+)/([^\s)#]+)", contributing)
    assert links, "CONTRIBUTING must link to immutable RiseOn standards"
    assert all(sha == pin["commit"] for sha, _ in links), "Standards links differ from the tooling pin"
    assert (pin["commit"], "CONTRIBUTING.md") in links

    # Read committed documents, never an unrelated working tree or main.
    for relative in dict.fromkeys([path for _, path in links] +
                                 ["CONTRIBUTING.md", "docs/standards/code.md", "docs/standards/documentation.md"]):
        if relative in documents:
            continue
        if tooling_root:
            source = run(["git", "-C", tooling_root, "show", pin["commit"] + ":" + relative])
        else:
            url = "https://raw.githubusercontent.com/" + pin["repository"] + "/" + pin["commit"] + "/" + relative
            with urllib.request.urlopen(url, timeout=30) as response:
                source = response.read(1024 * 1024 + 1)
            assert len(source) <= 1024 * 1024, "Standards document exceeds budget"
        documents[relative] = source.decode("utf-8")
    entry = documents["CONTRIBUTING.md"]
    assert entry.lstrip().startswith("# "), "Canonical contribution document must have a title"
    for relative in ("docs/standards/code.md", "docs/standards/documentation.md"):
        # The current English entry does not repeat the old Vietnamese link
        # table. Verify these exact immutable documents directly instead.
        assert documents[relative].lstrip().startswith("# "), "Canonical standard must have a title: " + relative
    code = documents["docs/standards/code.md"]
    # Generated pack entries link to canonical standards; the template's own
    # contribution guide carries the additional author/reviewer instructions.
    for document in (code, (ROOT / "CONTRIBUTING.md").read_text(encoding="utf-8-sig")):
        assert "profile shell" in document or "shell profiles" in document, "Account settings policy must protect shell profiles"
        for phrase in ("HKCU\\Environment", "/etc/paths.d", "EditorPrefs/registry",
                       "git config --global", "dotnet_env", "guard_user_wide_state"):
            assert phrase in document, "Account settings policy is incomplete: " + phrase
    for phrase in ("Runtime/", "interface", "base abstract", "Concretes/", "SetupEditor", "Reset",
                   "`virtual`", "protected virtual", "`protected`", "đối xứng",
                   "UpcaseFirst", "DowncaseFirst", "UpcaseLast", "DowncaseLast"):
        assert phrase in code, "Code standard is incomplete: " + phrase
    documentation = documents["docs/standards/documentation.md"]
    # Check stable contracts, not the wording of a historical translation.
    for token in ("package.json.description", "README", "CHANGELOG"):
        assert token in documentation, "Documentation standard is incomplete: " + token


def require_dependencies(requirements, offline):
    if not offline:
        run([sys.executable, "-m", "pip", "install", "-r", requirements])
        return
    for line in Path(requirements).read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        name, version = line.split("==", 1)
        assert importlib.metadata.version(name) == version, "Missing installed pinned dependency: " + line



def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tooling-root", type=Path)
    parser.add_argument("--candidate-tooling-root", type=Path,
                        help="Exercise new init/validation without changing the consumer tooling pin")
    parser.add_argument("--offline", action="store_true", help="Use verified local tooling and installed pinned requirements")
    parser.add_argument("--fixture-work-root", type=Path)
    args = parser.parse_args()
    if args.offline and not args.tooling_root:
        parser.error("--offline requires --tooling-root at the active verified pin")
    launcher = [sys.executable, "-B", ROOT / "tools/riseon.py"]
    if args.tooling_root:
        launcher += ["--tooling-root", args.tooling_root]
    pin = json.loads((ROOT / "riseon-tooling.json").read_bytes())
    for kind in ("lint", "release"):
        caller = (ROOT / ".github/workflows" / (kind + ".yml")).read_text(encoding="utf-8")
        assert ".yml@" + pin["commit"] in caller and "tooling-sha: " + pin["commit"] in caller
    documents = {}
    check_standards((ROOT / "CONTRIBUTING.md").read_text(encoding="utf-8"), pin, args.tooling_root, documents)
    assert not run(["git", "ls-files", "*.meta"]).strip(), "Skeleton must stay GUID-free"
    bundle = json.loads(run(launcher + ["bootstrap"]))
    require_dependencies(bundle["requirements"], args.offline)
    if not args.tooling_root:
        # Preserve the public pin check without cli.main's account PATH repair.
        dispatch = ("import sys; sys.path.insert(0, sys.argv.pop(1)); "
                    "from riseon.cli import create_parser; args = create_parser().parse_args(); "
                    "assert args.command == 'check-tooling-pin'; raise SystemExit(args.func(args))")
        public_check = [sys.executable, "-B", "-c", dispatch, Path(bundle["root"]) / "tools"]
        assert json.loads(run(public_check + ["check-tooling-pin", "--root", ROOT]))["state"] == "PUBLIC_TOOLING_VERIFIED"
    if args.candidate_tooling_root:
        # Fixture repositories are local only. Exercise actual init file writes,
        # but do not project their metadata onto GitHub. Keep generated pins unchanged.
        candidate = args.candidate_tooling_root.resolve()
        require_dependencies(candidate / "tools/riseon/requirements.txt", args.offline)
        print("Candidate tooling: " + run(["git", "-C", candidate, "rev-parse", "HEAD"]).decode().strip(), flush=True)
    template_sha = run(["git", "rev-parse", "HEAD"]).decode().strip()
    expected_npmignore = run(["git", "show", template_sha + ":.npmignore"])
    evidence = {"templateSha": template_sha, "activeToolingPin": pin["commit"],
                "classification": [], "generated": [], "idempotent": [], "validation": []}
    with tempfile.TemporaryDirectory(prefix="template-fixtures-", dir=args.fixture_work_root) as temp:
        (Path(temp) / ".riseon-template-fixture").write_text("PackageTemplate CI disposable fixtures\n", encoding="utf-8")
        engine = args.candidate_tooling_root.resolve() if args.candidate_tooling_root else Path(bundle["root"])
        launcher = [sys.executable, "-B", ROOT / ".github/scripts/template_fixture_cli.py",
                    "--tooling-root", engine, "--fixture-area", temp, "--source-template", ROOT]
        # GitHub's real isTemplate flag is authoritative. Neither the repository
        # name nor a copied template keyword determines package classification.
        for name, is_template in (("PackageTemplate", True), ("FixtureRepository", True),
                                  ("PackageTemplate", False)):
            receipt = Path(temp) / (name + "-" + str(is_template) + ".json")
            options = ["--receipt", receipt] + (["--is-template"] if is_template else [])
            report = json.loads(run(launcher + options + ["repo-meta", "--apply", "--repo", name,
                                    "--local", "--root", ROOT]))
            assert report["ok"] and report["rows"], report
            recorded = json.loads(receipt.read_bytes())["metadataWritesRecorded"]
            assert len(recorded) == 1
            topics = recorded[0]["metadata"]["topics"]
            assert ("package" not in topics and "project" not in topics) if is_template else "package" in topics
            evidence["classification"].append({"name": name, "isTemplate": is_template, "topics": topics})
        checkout = Path(temp) / "autocrlf-template"
        run(["git", "clone", "--no-hardlinks", "-c", "core.autocrlf=true", ROOT, checkout])
        assert run(["git", "rev-parse", "HEAD"], cwd=checkout).decode().strip() == template_sha
        assert run(["git", "config", "--get", "core.autocrlf"], cwd=checkout).strip() == b"true"
        checkout_npmignore = (checkout / ".npmignore").read_bytes()
        assert b"\r\n" in checkout_npmignore and checkout_npmignore != expected_npmignore, "Regression needs a CRLF checkout and different Git blob bytes"
        assert checkout_npmignore.replace(b"\r\n", b"\n") == expected_npmignore.replace(b"\r\n", b"\n"), "Checkout must differ only in line endings"
        for checkout_name, template_root in (("source", ROOT), ("autocrlf", checkout)):
            for layout, folders in (("root", ["."]), ("mono", ["Core", "RemoteConfig"])):
                destination = Path(temp) / checkout_name / layout
                for i, folder in enumerate(folders):
                    leaf = "fixture" if folder in (".", "Core") else "fixture.remoteconfig"
                    namespace = "RiseOn.Fixture" if i == 0 else "RiseOn.Fixture.RemoteConfig"
                    init = ["init", "--root", destination, "--repo", "riseongamestudio/TemplateFixture", "--package", "com.riseon." + leaf,
                            "--namespace", namespace, "--path", folder, "--description", "Exercises package initialization.",
                            "--template-root", template_root, "--template-sha", template_sha, "--tooling-sha", pin["commit"], "--apply"]
                    if i:
                        init.append("--add-package")
                    init_receipt = Path(temp) / (checkout_name + "-" + layout + "-" + str(i) + "-init.json")
                    state = json.loads(run(launcher + ["--receipt", init_receipt] + init))
                    assert state["state"] == "COMPLETE", state
                    metadata = json.loads(init_receipt.read_bytes())["metadataWritesRecorded"]
                    assert len(metadata) == 1 and len(metadata[0]["repositoryVerification"]) == 1, metadata
                    evidence["generated"].append({"checkout": checkout_name, "layout": layout,
                                                  "path": folder, "state": state["state"], "repoMeta": state["repoMeta"],
                                                  "repositoryVerification": metadata[0]["repositoryVerification"]})
                    assert (destination / folder / ".npmignore").read_bytes() == expected_npmignore, "Init must copy package tooling exclusions"
                    check_standards((destination / "CONTRIBUTING.md").read_text(encoding="utf-8"), pin, args.tooling_root, documents)
                    for kind in ("lint", "release"):
                        caller = (destination / ".github/workflows" / (kind + ".yml")).read_text(encoding="utf-8")
                        assert ".yml@" + pin["commit"] in caller and "tooling-sha: " + pin["commit"] in caller
                    assert "template" not in json.loads((destination / folder / "package.json").read_bytes())["keywords"]
                    fixture_meta(destination, folder)
                for folder in folders:
                    leaf = "fixture" if folder in (".", "Core") else "fixture.remoteconfig"
                    namespace = "RiseOn.Fixture.RemoteConfig" if folder == "RemoteConfig" else "RiseOn.Fixture"
                    rerun = ["init", "--root", destination, "--repo", "riseongamestudio/TemplateFixture", "--package", "com.riseon." + leaf,
                             "--namespace", namespace, "--path", folder, "--description", "Exercises package initialization.",
                             "--template-root", template_root, "--template-sha", template_sha, "--tooling-sha", pin["commit"], "--apply"]
                    rerun_receipt = Path(temp) / (checkout_name + "-" + layout + "-" + leaf + "-rerun.json")
                    assert json.loads(run(launcher + ["--receipt", rerun_receipt] + rerun))["state"] == "ALREADY_INITIALIZED"
                    recorded = json.loads(rerun_receipt.read_bytes())["metadataWritesRecorded"]
                    assert len(recorded) == 1 and len(recorded[0]["repositoryVerification"]) == 1, recorded
                    evidence["idempotent"].append({"checkout": checkout_name, "layout": layout,
                                                   "path": folder, "state": "ALREADY_INITIALIZED",
                                                   "repositoryVerification": recorded[0]["repositoryVerification"]})
                run(["git", "init", "-q"], cwd=destination)
                run(["git", "add", "--", "."], cwd=destination)
                # Track generated tooling pairs too: .gitignore must not hide the ref regression.
                metas = [path.relative_to(destination).as_posix() for path in destination.rglob("*.meta")]
                run(["git", "add", "--force", "--", *metas], cwd=destination)
                run(["git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit", "-qm", "Initialized fixture"], cwd=destination)
                # Simulate Python cache imported by Unity after the source commit.
                cache = destination / "tools/__pycache__"
                cache.mkdir(parents=True)
                (cache / "riseon.pyc").write_bytes(b"fixture bytecode")
                Path(str(cache) + ".meta").write_bytes(b"fileFormatVersion: 2\nguid: 12345678901234567890123456789012\n")
                ignored = run(["git", "check-ignore", "--", "tools/__pycache__/riseon.pyc", "tools/__pycache__.meta"], cwd=destination)
                assert len(ignored.splitlines()) == 2, "Both cache and Unity sidecar must be ignored"
                # Reproduce workspace artifacts that the reusable lint checkout creates.
                nested = destination / ".upm"
                nested.mkdir()
                run(["git", "init", "-q"], cwd=nested)
                (nested / "tooling.py").write_bytes(b"# unrelated checkout\n")
                temporary = destination / folders[0] / "Runtime/compiler-cache"
                temporary.mkdir(parents=True)
                (temporary / "untracked.cs").write_bytes(b"not package source")
                for source in (["--worktree"], ["--ref", "HEAD"]):
                    report = json.loads(run(launcher + ["check", "--root", destination, "--all", "--repository", "riseongamestudio/TemplateFixture"] + source))
                    assert report["ok"], report
                    evidence["validation"].append({"checkout": checkout_name, "layout": layout, "source": source, "ok": report["ok"]})
                orphan = destination / folders[0] / "Runtime/missing.cs.meta"
                orphan.write_bytes(b"fileFormatVersion: 2\nguid: 12345678901234567890123456789013\n")
                run(["git", "add", "--", orphan.relative_to(destination)], cwd=destination)
                result = subprocess.run(list(map(str, launcher + ["check", "--root", destination, "--all", "--worktree",
                                         "--repository", "riseongamestudio/TemplateFixture"])), capture_output=True, timeout=180,
                                        creationflags=(subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0))
                report = json.loads(result.stdout)
                errors = [d for d in report["diagnostics"] if d["severity"] == "error"]
                assert result.returncode == 3 and [(d["code"], d["path"]) for d in errors] == [("E_META", orphan.relative_to(destination).as_posix())], report
                print(checkout_name + "/" + layout + ": init, pinned standards and callers, GUID fixtures, idempotent rerun, nested checkout, untracked cache, staged orphan, worktree and Git validation passed", flush=True)
    print(json.dumps({"templateFixture": evidence}, sort_keys=True), flush=True)


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(str(error), file=sys.stderr)
        sys.exit(1)
