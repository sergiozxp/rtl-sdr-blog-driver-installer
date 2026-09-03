"""Publish an approved Actions artifact without recompiling its executables."""
import hashlib
import io
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import zipfile


def gh_json(*args):
    return json.loads(subprocess.check_output(["gh", *args], text=True))


def extract_checked(archive, destination):
    for entry in archive.infolist():
        path = PurePosixPath(entry.filename.replace("\\", "/"))
        if path.is_absolute() or ".." in path.parts or ":" in entry.filename:
            raise RuntimeError("Unexpected path in approved package")
    archive.extractall(destination)


def main():
    config = json.loads(Path("release.json").read_text())
    version = config["version"]
    if not re.fullmatch(r"v[0-9]+\.[0-9]+\.[0-9]+", version):
        raise RuntimeError("Invalid release version")
    repo = os.environ["GITHUB_REPOSITORY"]
    head = os.environ["GITHUB_SHA"]
    run_id = int(config["run_id"])
    artifact_id = int(config["artifact_id"])
    source = config["source_commit"]
    run = gh_json("api", f"repos/{repo}/actions/runs/{run_id}")
    if (run["conclusion"] != "success" or run["status"] != "completed"
            or run["head_sha"] != source or run["head_branch"] != "main"
            or run["repository"]["full_name"] != repo
            or run["path"] != ".github/workflows/build-windows.yml"):
        raise RuntimeError("Source is not the approved successful main build")
    artifact = gh_json("api", f"repos/{repo}/actions/artifacts/{artifact_id}")
    if artifact["expired"] or artifact["workflow_run"]["id"] != run_id:
        raise RuntimeError("Artifact is expired or belongs to another run")
    expected_digest = config["artifact_sha256"]
    if artifact.get("digest") != "sha256:" + expected_digest:
        raise RuntimeError("Artifact metadata digest mismatch")
    # The release tag includes documentation; its application source must still
    # match the tested build byte-for-byte, including csproj and manifest.
    subprocess.run(["git", "merge-base", "--is-ancestor", source, head], check=True)
    subprocess.run(["git", "diff", "--exit-code", source, head, "--", "src"], check=True)

    work = Path(os.environ["RUNNER_TEMP"]) / "approved-windows-release"
    work.mkdir()
    download = work / "artifact.zip"
    with download.open("wb") as stream:
        subprocess.run(["gh", "api", f"repos/{repo}/actions/artifacts/{artifact_id}/zip"],
                       stdout=stream, check=True)
    if hashlib.sha256(download.read_bytes()).hexdigest() != expected_digest:
        raise RuntimeError("Downloaded artifact checksum mismatch")
    with zipfile.ZipFile(download) as outer:
        inner_names = [n for n in outer.namelist() if n.lower().endswith(".zip")]
        if len(inner_names) != 1:
            raise RuntimeError("Expected exactly one packaged ZIP in the build artifact")
        package = work / "package"
        with zipfile.ZipFile(io.BytesIO(outer.read(inner_names[0]))) as inner:
            extract_checked(inner, package)
    for filename in ("RTL-SDR-Blog-Driver-Installer.exe", "wdi-simple.exe", "LICENSE"):
        if not (package / filename).is_file():
            raise RuntimeError("Missing required package file: " + filename)
    binary_hashes = {
        p.relative_to(package).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
        for p in package.rglob("*") if p.suffix.lower() in (".exe", ".dll")
    }
    # Replace the obsolete prototype README, including its unapproved signing claim.
    shutil.copyfile("README.md", package / "README.md")
    (package / "BUILDINFO.txt").write_text(
        f"Release: {version}\nRepository: https://github.com/{repo}\n"
        f"Application source commit: {source}\nRelease documentation commit: {head}\n"
        f"Approved build: https://github.com/{repo}/actions/runs/{run_id}\n"
        f"Build artifact SHA-256: {expected_digest}\n"
        "Executables preserved from the approved build; publisher signature not present.\n",
        encoding="utf-8")
    dist = work / "dist"
    dist.mkdir()
    output = dist / "RTL-SDR-Blog-Driver-Installer-Windows-x64.zip"
    with zipfile.ZipFile(output, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for path in sorted(package.rglob("*")):
            if path.is_file():
                archive.write(path, path.relative_to(package).as_posix())
    with zipfile.ZipFile(output) as archive:
        if archive.testzip() is not None:
            raise RuntimeError("Final ZIP integrity check failed")
        for filename, digest in binary_hashes.items():
            if hashlib.sha256(archive.read(filename)).hexdigest() != digest:
                raise RuntimeError("Approved binary changed: " + filename)
    checksums = dist / "SHA256SUMS.txt"
    checksums.write_text(hashlib.sha256(output.read_bytes()).hexdigest() + "  " + output.name + "\n")

    # Upload into a draft first so a partial download is never advertised.
    subprocess.run(["gh", "release", "create", version, str(output), str(checksums),
                    "--repo", repo, "--target", head, "--draft",
                    "--title", f"RTL-SDR Blog Driver Installer {version} — Windows 11 x64",
                    "--notes-file", "RELEASE_NOTES.md"], check=True)
    release = gh_json("release", "view", version, "--repo", repo, "--json", "assets,isDraft")
    uploaded = {asset["name"]: asset for asset in release["assets"]}
    for file in (output, checksums):
        if file.name not in uploaded or uploaded[file.name]["size"] != file.stat().st_size:
            raise RuntimeError("Release asset upload is incomplete; release remains a draft")
    subprocess.run(["gh", "release", "edit", version, "--repo", repo,
                    "--draft=false", "--latest"], check=True)
    print(f"Published https://github.com/{repo}/releases/tag/{version}")


if __name__ == "__main__":
    main()
