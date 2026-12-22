#!/usr/bin/env python3
# after dotnet restore and npm ci: python3 build/notices.py <output file>
import json, os, pathlib, re, shutil, subprocess, sys, tempfile

repo = pathlib.Path(__file__).resolve().parent.parent
mit = (repo / "LICENSE").read_text().split("\n\n", 2)[2].strip()
own_text = {
    "StbImageSharp": "Public domain, or MIT at your choice.\nhttps://github.com/StbSharp/StbImageSharp",
    "StbImageWriteSharp": "Public domain.\nhttps://github.com/StbSharp/StbImageWriteSharp",
}


def nuget():
    assets = json.loads((repo / "src/McWod/obj/project.assets.json").read_text())
    folders = [pathlib.Path(f) for f in assets["packageFolders"]]
    for key, lib in sorted(assets["libraries"].items()):
        name, version = key.split("/")
        if lib["type"] != "package" or name.startswith("StyleCop"):
            continue
        folder = next(f / lib["path"] for f in folders if (f / lib["path"]).exists())
        spec = next(folder.glob("*.nuspec")).read_text("utf-8-sig")
        license_file = next((f for f in folder.iterdir() if f.name.upper().startswith("LICENSE")), None)
        copyright_line = re.search(r"<copyright>(.*?)</copyright>", spec)
        if name in own_text:
            text = own_text[name]
        elif license_file:
            text = license_file.read_text("utf-8-sig").strip()
        elif 'type="expression">MIT<' in spec and copyright_line:
            text = f"MIT License\n\n{copyright_line[1]}\n\n{mit}"
        else:
            sys.exit(f"no license text for {key}, add it to own_text")
        yield f"{name} {version}", text


def web():
    with tempfile.TemporaryDirectory() as out:
        config = repo / "web/notices.config.ts"
        config.write_text(
            'import base from "./vite.config";\n'
            f'export default {{ ...base, build: {{ outDir: {json.dumps(out)}, emptyOutDir: true, license: {{ fileName: "l.md" }} }} }};\n'
        )
        try:
            subprocess.run(["npx", "vite", "build", "-c", config.name, "--logLevel", "error"], cwd=repo / "web", check=True)
        finally:
            config.unlink()
        parts = re.split(r"^## (.+) - (\S+) \((.+)\)$", pathlib.Path(out, "l.md").read_text(), flags=re.M)[1:]
    for name, version, kind, text in zip(*[iter(parts)] * 4):
        if not text.strip():
            sys.exit(f"no license text for {name}")
        yield f"{name} {version} ({kind})", text.strip()
    yield "Tailwind CSS", (repo / "web/node_modules/tailwindcss/LICENSE").read_text().strip()
    yield "Press Start 2P (font)", (repo / "web/src/fonts/OFL.txt").read_text().strip()


def dotnet():
    root = pathlib.Path(os.path.realpath(shutil.which("dotnet"))).parent
    yield ".NET and ASP.NET Core", (root / "LICENSE.txt").read_text("utf-8-sig").strip()
    yield "Notices of .NET", (root / "ThirdPartyNotices.txt").read_text("utf-8-sig").strip()


sections = [*nuget(), *web(), *dotnet()]
with open(sys.argv[1], "w") as f:
    f.write("McWOD contains the following third-party software.\n")
    for title, text in sections:
        f.write(f"\n{'=' * 78}\n{title}\n{'=' * 78}\n\n{text}\n")
print(len(sections), "licenses")
