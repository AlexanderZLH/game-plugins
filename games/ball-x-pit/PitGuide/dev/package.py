"""Create clean-install and plugin-only archives from pinned, locally supplied files."""
import hashlib
from pathlib import Path
import sys
import zipfile

base = Path(__file__).resolve().parents[1]
cache = Path(sys.argv[1])
exe = base / "src/bin/Release/net6.0/PitGuide.dll"
payload = base / "deploy"
license_file = base.parents[2] / "LICENSE"
if b"LicenseRef-MITNC-1.0" not in license_file.read_bytes():
    raise ValueError("expected the repository's MITNC-1.0 LICENSE")
digest = lambda data: hashlib.sha256(data).hexdigest()
loader = cache / "be.zip"
library = cache / "6000.0.62.zip"
if digest(loader.read_bytes()) != "5b63d7d0e92a2448ccd13b738ff95ff1cc1026c6d718555d4df8e6c824953ac4":
    raise ValueError("unexpected BepInEx archive")
if digest(library.read_bytes()) != "a3c6490d9692d8cf22930b10c80081d1b3c5e93ce98c8306562e77accf2bd268":
    raise ValueError("unexpected base library cache")
root = "BepInEx/plugins/PitGuide/"
paths = {root+"licenses/PitGuide-LICENSE.txt": license_file,
         root+"PitGuide.dll": exe, "PitGuide.html": base / "掌机指南.html",
         "PitGuide-README-zh.txt": payload / "使用说明.txt", "PitGuide-LaunchOptions.txt": payload / "启动选项.txt"}
for file in (payload / "third-party").glob("*.txt"):
    paths[root+"licenses/"+file.name] = file

def write(z, name, data):
    if name.startswith("/") or ".." in name.split("/") or chr(92) in name:
        raise ValueError(name)
    zi=zipfile.ZipInfo(name,(2026,12,26,0,0,0))
    zi.create_system=3
    zi.external_attr=(0o40755 if name.endswith("/") else 0o100644) << 16
    z.writestr(zi,data,zipfile.ZIP_DEFLATED,compresslevel=6)

dist = base / "dist"
standalone = dist / "PitGuide.dll"
standalone.parent.mkdir(exist_ok=True)
standalone.write_bytes(exe.read_bytes())
checks=[digest(standalone.read_bytes())+"  "+standalone.name]
for variant in ("Full","PluginOnly"):
    full = variant == "Full"
    path = dist / ("PitGuide-1.3.0-"+variant+".zip")
    with zipfile.ZipFile(path,"w") as z:
        if full:
            with zipfile.ZipFile(loader) as src:
                for entry in src.namelist():
                    write(z,entry,src.read(entry))
            write(z,"BepInEx/config/BepInEx.cfg",(payload/"BepInEx.cfg").read_bytes())
            write(z,"BepInEx/unity-libs/6000.0.62.zip",library.read_bytes())
        for key, file in sorted(paths.items()):
            if not full and "/licenses/" in key and file.name not in ("LICENSE","EvoHelper-LICENSE.txt","SOURCES.txt","PitGuide-Glyphs-OFL.txt"):
                continue
            write(z,key,file.read_bytes())
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None
        members=z.namelist()
        assert len(set(k.casefold() for k in members))==len(members)
        assert z.read(root+"PitGuide.dll")==exe.read_bytes()==standalone.read_bytes()
        assert "进化树" in z.read("PitGuide.html").decode()
        assert all(t in z.read("PitGuide-README-zh.txt").decode() for t in ("PitGuide 1.3.0", "Windows", "SteamOS", "纯图标", "原生中文字体", "燃烧 + 时间 = 炼狱", "风暴来源", "优雅刺枪来源", "靶眼刺针"))
        assert z.read(root+"licenses/PitGuide-LICENSE.txt")==license_file.read_bytes()
        assert z.read(root+"licenses/PitGuide-Glyphs-OFL.txt") in exe.read_bytes()
        assert (base/"src/PitGuide.glyphs").read_bytes() in exe.read_bytes()
        assert z.read("PitGuide.html")==(base/"掌机指南.html").read_bytes()
        assert z.read("PitGuide-LaunchOptions.txt").decode().strip()=='WINEDLLOVERRIDES="winhttp.dll=n,b" %command%'
        assert not any(k.endswith(("Assembly-CSharp.dll","EvoHelper.dll","GameAssembly.dll","Balls.exe")) or "/interop/" in k for k in members)
        if full:
            assert {"winhttp.dll","doorstop_config.ini","BepInEx/core/BepInEx.Unity.IL2CPP.dll","dotnet/coreclr.dll"} <= set(members)
            with zipfile.ZipFile(loader) as src:
                assert all(z.read(k)==src.read(k) for k in src.namelist())
        else:
            assert [k for k in members if k.endswith(".dll")]==[root+"PitGuide.dll"]
    print(path.name, path.stat().st_size,"bytes",len(members),"entries")
    checks.append(digest(path.read_bytes())+"  "+path.name)
(dist/"SHA256SUMS.txt").write_text("\n".join(checks)+"\n",encoding="utf8")
