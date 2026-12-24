"""Run genuine CLI handlers with fixture-only metadata transport and no account repair."""
import argparse
from contextlib import ExitStack
import json
import os
from pathlib import Path
import socket
import subprocess
import sys
from unittest.mock import patch


def fixture_destination(root, area):
    root, area = Path(root).resolve(), Path(area).resolve()
    marker = area / ".riseon-template-fixture"
    if not marker.is_file() or marker.read_text(encoding="utf-8") != "PackageTemplate CI disposable fixtures\n":
        raise ValueError("Disposable fixture ownership marker is missing")
    if root == area or not root.is_relative_to(area):
        raise ValueError("Init destination must be below the disposable fixture area")
    current = root
    while current != area.parent:
        if current.exists() and (current.is_symlink() or
                getattr(current.stat(), "st_file_attributes", 0) & 0x400):
            raise ValueError("Fixture paths cannot contain links or reparse points")
        current = current.parent
    return root


def assert_topics(metadata, is_template):
    topics = metadata["topics"]
    if is_template:
        assert "package" not in topics and "project" not in topics, metadata
    else:
        assert "package" in topics and "project" not in topics, metadata


def invoke(tooling, arguments, area, source_template, is_template=False, repository_response=None):
    # Import the reviewed handler without cli.main's unrelated legacy PATH repair.
    sys.path.insert(0, str(Path(tooling) / "tools"))
    from riseon.cli import create_parser
    from riseon import repo_meta
    args = create_parser().parse_args(arguments)
    root = Path(args.root).resolve()
    if args.command == "init":
        fixture_destination(root, area)
        if (root / ".git").exists() and not (root / ".riseon-state/init.json").is_file():
            raise ValueError("Init cannot target an existing non-fixture Git repository")
        if not args.apply:
            raise ValueError("Init fixtures must exercise real --apply, not rewrite the parsed option")
    elif args.command in ("check", "repo-meta"):
        if root != Path(source_template).resolve():
            fixture_destination(root, area)
    else:
        raise ValueError("Unsupported fixture command: " + args.command)
    writes, reads = [], []

    def repository_get(*command, **kwargs):
        expected = ("gh", "api", "repos/riseongamestudio/TemplateFixture")
        if args.command != "init" or tuple(command) != expected or kwargs:
            raise AssertionError("Unexpected GitHub transport in fixture: " + repr(command))
        response = ({"full_name": "riseongamestudio/TemplateFixture", "is_template": False}
                    if repository_response is None else repository_response)
        reads.append({"command": list(command), "response": response})
        return json.dumps(response)

    def record_metadata(repo, metadata):
        if repo not in {"TemplateFixture", "PackageTemplate", "FixtureRepository"}:
            raise ValueError("Metadata target is not an explicit fixture repository")
        assert_topics(metadata, is_template)
        writes.append({"repository": repo, "metadata": metadata, "repositoryVerification": list(reads)})

    with ExitStack() as stack:
        # Only network boundaries are substituted. Manifest reads, keyword policy,
        # init transactions, validators and parsed --apply remain production code.
        stack.enter_context(patch.object(repo_meta, "_set", side_effect=record_metadata))
        stack.enter_context(patch.object(repo_meta, "_openupm", return_value=False))
        stack.enter_context(patch.object(repo_meta, "_run", side_effect=repository_get))
        if args.command == "repo-meta":
            name = args.repo[0]
            stack.enter_context(patch.object(repo_meta, "_repo_list", return_value=[{
                "name": name, "isPrivate": False, "isArchived": False,
                "isTemplate": is_template, "defaultBranchRef": {"name": "main"},
                "description": "", "repositoryTopics": [], "homepageUrl": ""}]))
        code = args.func(args)
    if args.command in ("init", "repo-meta"):
        assert writes, "Real apply did not reach the recording metadata boundary"
    return code, writes


def no_network(*args, **kwargs):
    raise AssertionError("Network is forbidden in a template fixture")


class FixtureProcess(subprocess.Popen):
    def __init__(self, arguments, *args, **kwargs):
        command = [str(value) for value in arguments]
        if kwargs.get("shell") or Path(command[0]).name.lower().removesuffix(".exe") != "git":
            raise AssertionError("Only local Git reads are permitted below the CLI fixture")
        if any(value in {"push", "fetch", "pull", "ls-remote"} or
               value.startswith(("http://", "https://", "git@", "ssh://", "git://")) for value in command):
            raise AssertionError("Remote Git is forbidden in a template fixture")
        if os.name == "nt":
            kwargs["creationflags"] = kwargs.get("creationflags", 0) | subprocess.CREATE_NO_WINDOW
        super().__init__(arguments, *args, **kwargs)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tooling-root", type=Path, required=True)
    parser.add_argument("--fixture-area", type=Path, required=True)
    parser.add_argument("--source-template", type=Path, required=True)
    parser.add_argument("--is-template", action="store_true")
    parser.add_argument("--receipt", type=Path)
    options, arguments = parser.parse_known_args()
    with patch.object(subprocess, "Popen", FixtureProcess), patch.object(socket.socket, "connect", no_network), \
            patch.object(socket, "getaddrinfo", no_network):
        code, writes = invoke(options.tooling_root, arguments, options.fixture_area,
                              options.source_template, options.is_template)
    if options.receipt:
        fixture_destination(options.receipt, options.fixture_area)
        options.receipt.write_text(json.dumps({"exitCode": code, "metadataWritesRecorded": writes}, indent=2))
    return code


if __name__ == "__main__":
    raise SystemExit(main())
