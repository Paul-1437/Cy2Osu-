"""Build and verify the desktop release using a clean copy of public sources."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

root = Path(__file__).resolve().parent
dll = "osu.Game.Rulesets.Cy2Osu.dll"
version = ET.parse(root / "Cy2Osu/Cy2Osu.csproj").findtext(".//Version")
prefix = f"Cy2Osu-{version}"


def archive(path, files):
    with ZipFile(path, "w") as output:
        for name, data in sorted(files.items()):
            entry = ZipInfo(name)
            entry.create_system = 3
            entry.external_attr = (0o100755 if name.endswith(".sh") else 0o100644) << 16
            output.writestr(entry, data, compress_type=ZIP_DEFLATED)
    with ZipFile(path) as check:
        if check.testzip() or {n: check.read(n) for n in check.namelist()} != files:
            raise RuntimeError(f"Archive verification failed for {path.name}")


def release(work):
    env = os.environ.copy()
    if sys.platform == "darwin":
        env.setdefault("LazerDir", "/Applications/osu!.app/Contents/MacOS")
    if not env.get("LazerDir") or not (Path(env["LazerDir"]) / "osu.Game.dll").is_file():
        sys.exit("Set LazerDir to the directory containing osu.Game.dll.")
    env["LazerDir"] = str(Path(env["LazerDir"]).resolve())
    loader = {"darwin": "DYLD_LIBRARY_PATH", "win32": "PATH"}.get(sys.platform, "LD_LIBRARY_PATH")
    dotnet = shutil.which("dotnet")
    if not dotnet:
        sys.exit("Install the .NET 10 SDK and put dotnet on PATH.")

    # An explicit set keeps handoffs, local notes and client binaries out of releases.
    patterns = ["Cy2Osu/Fonts/Cy2Mods*", "Cy2Osu/Fonts/generate.py", "Cy2Osu/*.cs", "Cy2Osu/*.csproj", "Cy2Osu/sh_Cy2Oval.fs", "Tests/*.cs",
                "Tests/*.csproj", "Cy2Osu.slnx", "Directory.Build.props", "LICENSE", "README.md",
                "MOD-COMPATIBILITY.md", "RELEASE.md", ".gitignore", "check.sh", "bridge.py", "release.py"]
    sources = {p.relative_to(root).as_posix(): p.read_bytes() for pattern in patterns for p in root.glob(pattern)}
    for name, data in sources.items():
        path = work / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    subprocess.run([dotnet, "build", "Cy2Osu.slnx", "-c", "Release", "-m:1", "-warnaserror",
                    "-p:UseSharedCompilation=false"], cwd=work, env=env, check=True)
    env[loader] = os.pathsep.join(filter(None, [env["LazerDir"], env.get(loader)]))
    output = Path("bin/Release/net10.0")
    args = [("@" + str(Path(a[1:]).resolve())) if a.startswith("@") else str(Path(a).resolve())
            for a in sys.argv[1:]]
    subprocess.run([dotnet, str(Path("Tests") / output / "Tests.dll"), *args], cwd=work, env=env, check=True)
    binary = (work / "Cy2Osu" / output / dll).read_bytes()
    if binary != (work / "Tests" / output / dll).read_bytes():
        raise RuntimeError("Tested assembly differs from release assembly")
    if any(str(p).encode() in binary for p in (work, root, Path.home())):
        raise RuntimeError("Build path in assembly")

    bundle = work / "out"
    bundle.mkdir()
    (bundle / dll).write_bytes(binary)
    archive(bundle / f"{prefix}-desktop.zip", {dll: binary, "LICENSE": sources["LICENSE"],
                                                "RELEASE.md": sources["RELEASE.md"]})
    archive(bundle / f"{prefix}-source.zip", {f"{prefix}/{name}": data for name, data in sources.items()})
    sums = "".join(f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}\n" for p in sorted(bundle.iterdir()))
    (bundle / "SHA256SUMS.txt").write_bytes(sums.encode())
    destination = root / "dist" / prefix
    destination.mkdir(parents=True, exist_ok=True)
    for p in bundle.iterdir():
        shutil.copyfile(p, destination / p.name)
    print(destination, sums, sep="\n")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="cy2-release-") as directory:
        release(Path(directory))
