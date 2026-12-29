"""Bundle and verify the Windows player and a portable Unity source tree."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import re, csv, html, shutil, hashlib, base64

root = Path(__file__).resolve().parents[1]
release = root / "Release"
player = release / "FullPower"
sources = root / "FullPower"
shots = root / "BuildLogs" / "Interface"
guide = root / "游玩指南.md"
credits = root / "材质来源.tsv"

def hash_file(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()

def check_resources():
    with credits.open(encoding="utf-8-sig") as stream:
        rows = list(csv.reader(stream,delimiter="\t"))[1:]
    resource_root = sources / "Assets/Resources"
    png_digests=set()
    for name, origin, form in rows:
        if form=="OGG":
            assert (resource_root/(name+".ogg")).read_bytes().startswith(b"OggS")
        else:
            path=resource_root/"Pixels"/(name+".bytes")
            assert path.read_bytes().startswith(b"\x89PNG\r\n\x1a\n")
            png_digests.add(hash_file(path))
    print(len(rows), "image/sound entries;",len(png_digests),"unique PNGs")

def inline(s):
    return re.sub(r"\*\*(.*?)\*\*",r"<strong>\1</strong>",html.escape(s))

def handout():
    out=['''<!doctype html><html lang="zh-CN"><meta charset="UTF-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>能量全满！ · 工厂指南</title><style>
*{box-sizing:border-box}body{margin:0;background:#0e1921;color:#deedf1;font:16px/1.85 "Microsoft YaHei UI","Microsoft YaHei",sans-serif}
main{max-width:1032px;margin:auto;padding:32px 32px 90px}header{color:#59e7c4;letter-spacing:.16em;font-size:13px;font-weight:bold;border-bottom:1px solid #344954;padding-bottom:18px}
nav{display:flex;flex-wrap:wrap;gap:8px;margin:22px 0}a{color:#59e7c4;background:#1a3139;text-decoration:none;padding:6px 14px}a:hover{color:#0e1921;background:#59e7c4}
strong{color:#ffd48d}h1{font-size:clamp(25px,4vw,40px);line-height:1.4;color:#fff}h2{color:#ecfaff;border-left:5px solid #59e7c4;padding-left:14px;margin:46px 0 18px;line-height:1.45}
li{padding:4px 0}li::marker{color:#59e7c4}ol,ul{padding-left:24px}figure{margin:22px 0}img{width:100%;height:auto;display:block;border:1px solid #37515d}figcaption{background:#1a2b35;color:#bcd0d8;padding:9px 16px;font-size:14px}
.scroll{overflow-x:auto}table{width:100%;border-collapse:collapse;white-space:nowrap;background:#172832}td,th{padding:8px 12px;border:1px solid #39505b;text-align:left}th{color:#59e7c4}td:first-child{color:#ffd48d}
@media print{body{color:#111;background:#fff}figure,table,li{break-inside:avoid}nav{display:none}h1,h2,td,td:first-child,th,strong,figcaption,header{color:#111;background:white}}
</style><main id="top"><header>FULL POWER 　 / 　 0.9.0 　 + 　 WINDOWS x64</header>''']
    def figure(name,caption):
        path=shots/(name+".png")
        if path.is_file():
            data=base64.b64encode(path.read_bytes()).decode("ascii")
            out.append(f'<figure><img src="data:image/png;base64,{data}" alt="{caption}"><figcaption>{caption}</figcaption></figure>')
    screens={
        1:("game","铜铁生产线 · 两台矿机接入中央电网，右下角可见正在加工的工单。"),
        2:("terminal","合成终端 · 检查所需物资、缺少的样板与设备，再提交订单。"),
        3:("survey","地下剖面 · 在右侧选择矿种，金框会指向可开采的原生富矿。"),
        4:("contracts","工业委托 · 主线结算后仍可接取新的工厂目标。")
    }
    state=""
    def change(mode=""):
        nonlocal state
        if state==mode:return
        if state:out.append("</table></div>" if state=="table" else "</"+state+">")
        if mode:out.append('<div class="scroll"><table>' if mode=="table" else "<"+mode+">")
        state=mode
    lines=guide.read_text(encoding="utf-8").splitlines()
    topics=[s[3:] for s in lines if s.startswith("## ")]
    chapter=0
    for line in lines:
        if line.startswith("|"):
            if re.fullmatch(r"[\|\- ]+",line):continue
            tag="td" if state=="table" else "th"
            change("table")
            out.append("<tr>"+"".join("<"+tag+">"+inline(v.strip())+"</"+tag+">" for v in line.strip("|").split("|"))+"</tr>")
        elif line.startswith("- "):
            change("ul");out.append("<li>"+inline(line[2:])+"</li>")
        elif re.match(r"^\d+\. ",line):
            change("ol");out.append("<li>"+inline(line.split(". ",1)[1])+"</li>")
        else:
            change()
            if line.startswith("# "):
                out.append("<h1>"+inline(line[2:])+"</h1>")
                out.append("<nav>"+"".join(f'<a href="#part{i+1}">{inline(name)}</a>' for i,name in enumerate(topics))+"</nav>")
            elif line.startswith("## "):
                if chapter in screens:figure(*screens[chapter])
                chapter+=1
                out.append(f'<h2 id="part{chapter}">{inline(line[3:])}</h2>')
            elif line:out.append("<p>"+inline(line)+"</p>")
    change()
    out.append('<a href="#top">回到顶部 ↑</a></main></html>')
    (player/"游玩指南.html").write_text("\n".join(out),encoding="utf-8")
    shutil.copy2(guide,player/guide.name)
    shutil.copy2(credits,player/credits.name)
    if (shots/"game.png").is_file():shutil.copy2(shots/"game.png",release/"实机预览.png")

def files(folder):
    for p in sorted(folder.rglob("*")):
        if p.is_file() and not set(p.relative_to(folder).parts).intersection({"obj","bin",".qa","__pycache__"}):
            yield p

def archive(name,entries,base):
    target=release/name
    temp=release/(name+".new")
    with ZipFile(temp,"w",compression=ZIP_DEFLATED,compresslevel=7) as z:
        for f in entries:z.write(f,f.relative_to(base).as_posix())
    with ZipFile(temp) as z:
        assert z.testzip() is None
        assert len(z.namelist())==len(entries)==len(set(z.namelist()))
        for f in entries:
            assert z.read(f.relative_to(base).as_posix())==f.read_bytes(),f
    temp.replace(target)
    print(target.name,len(entries),"files",target.stat().st_size,"bytes; contents verified")
    return hash_file(target)+"  "+name

def main():
    for path in ["FullPower.exe","UnityPlayer.dll","FullPower_Data/Managed/Assembly-CSharp.dll"]:
        assert (player/path).is_file(),path
    check_resources()
    handout()
    project=[root/x for x in ["开发说明.md","游玩指南.md","游戏重做计划.md","材质来源.tsv",".gitignore"]]
    for folder in [sources/"Assets",sources/"Packages",sources/"ProjectSettings",root/"Tools"]:
        project.extend(files(folder))
    checks=[
        archive("能量全满-Windows-x64.zip",list(files(player)),release),
        archive("能量全满-Unity工程.zip",project,root)
    ]
    (release/"SHA256.txt").write_text("\n".join(checks)+"\n",encoding="utf-8")
if __name__=="__main__":main()

