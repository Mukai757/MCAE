"""Build verified Windows and Unity archives after Tools/Playtest.ps1.

Use --independent for a clean checkout or explicitly choose --local for
a private build containing the owner's optional textures and sound.
"""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import argparse, base64, csv, hashlib, html, json, re, shutil, struct

root = Path(__file__).resolve().parents[1]
version = "1.1.1"
release = root / "Release" / version
player = release / "FullPower"
sources = root / "FullPower"
resources = sources / "Assets/Resources"
logs = root / "BuildLogs"
shots = logs / "Shots"
guide = root / "游玩指南.md"
credits = root / "材质来源.tsv"
png = b"\x89PNG\r\n\x1a\n"
classic_credits = root / "经典材质来源.tsv"

def require(test, message):
    if not test:
        raise SystemExit(str(message))

def hash_file(file):
    with file.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()

def check_resources(local):
    qa = json.loads((logs / "PlayerQA.json").read_text(encoding="utf-8-sig"))
    require(qa["version"] == version, "Client version differs from the package")
    require(qa["clicks"] >= 70 and qa["checks"] >= 861, "Run Tools/Playtest.ps1 first")
    require(qa["centering"]["controls"] >= 9 and qa["centering"]["words"] >= 936 and qa["centering"]["icons"] >= 699, "Missing rendered alignment checks")
    require(len(qa["sha256"]) >= 4, "Missing player checksums")
    for name, digest in qa["sha256"].items():
        require(hash_file(player / name) == digest, "Player changed since tests. Run Playtest again.")
    expected = (106, 11) if local else (0, 0)
    require((qa["local"], qa["sounds"]) == expected, "Wrong edition. Use a clean, tested player for the selected archive.")
    originals = list((resources / "MCAE").glob("*.bytes"))
    require(len(originals) == qa["original"] >= 239, "Original art incomplete")
    gemini_dir = resources/"Styles/Gemini"
    commissioned = list((gemini_dir/"Tiles").glob("*.bytes"))
    require(qa["styles"]==3 and qa["gemini"]==len(commissioned) and
            {f.name for f in originals}=={f.name for f in commissioned}, "Incomplete theme assets")
    require(qa["classicLocal"]==(127 if local else 0), "Incorrect classic variant")
    require(json.loads((gemini_dir/"theme.json").read_text(encoding="utf-8-sig"))["name"]=="星穹曜石","Missing palette")
    for p in originals + commissioned:
        require(p.read_bytes().startswith(png), p)
    if not local:
        for f in (resources/"Pixels", resources/"Pixels.meta", resources/"SFX",
                  resources/"SFX.meta", resources/"ClassicLocal", resources/"ClassicLocal.meta",
                  credits, player/credits.name, classic_credits, player/classic_credits.name):
            require(not f.exists(), "Independent edition requires a clean checkout without " + f.name)
        return qa
    with credits.open(encoding="utf-8-sig") as stream:
        rows = list(csv.reader(stream, delimiter="\t"))[1:]
    manifest = set()
    for name, origin, form in rows:
        is_sound = form == "OGG"
        path = resources / (name + ".ogg") if is_sound else resources / "Pixels" / (name + ".bytes")
        require(origin and path.read_bytes().startswith(b"OggS" if is_sound else png), path)
        manifest.add(path)
    local_files = set((resources/"Pixels").glob("*.bytes")) | set((resources/"SFX").glob("*.ogg"))
    require(manifest == local_files and len(rows) == len(manifest) == sum(expected), "Asset manifest mismatch")
    with classic_credits.open(encoding="utf-8-sig") as stream:
        extra=list(csv.reader(stream,delimiter="\t"))[1:]
    classic_paths={resources/"ClassicLocal"/(key+".bytes") for key,origin,size in extra if origin and size}
    require(len(extra)==len(classic_paths)==qa["classicLocal"] and classic_paths==set((resources/"ClassicLocal").glob("*.bytes")), "Classic manifest mismatch")
    for p in classic_paths:
        require(p.read_bytes().startswith(png),p)
    require(not {hash_file(p) for p in originals + commissioned} & {hash_file(p) for p in manifest | classic_paths}, "Duplicate private textures in fallback art")
    return qa

def inline(s):
    escaped = html.escape(s)
    escaped = re.sub(r"\*\*(.*?)\*\*", r"<strong>\1</strong>", escaped)
    return re.sub(r"`([^`]+)`", r"<code>\1</code>", escaped)

# Screens come exclusively from the player of the selected edition.
scenes = {
    0: ("coast", "沿海示范工厂。上方是高炉、装配线和发电区，下方是光伏阵列、合成网络和轨道发射场。"),
    1: ("tour", "示范导览有九个站点。点击「打开设备」，可直接接手这条产线。"),
    2: ("craft-3x3", "工作台提供 3×3 制作格。左侧选择配方，右侧核对数量和缺料。"),
    3: ("queue-modern", "终端的「进行中」可以检查加工批次、剩余工序和实际占用的设备。"),
    4: ("mine-cards", "矿区卡并列显示已发现的矿脉。选中一条，检查可用钻位和接替策略。"),
    5: ("production-layout", "蓝图会把设备的工位、仓口和升级材料计入总价。旋转后可按新朝向复建。"),
    6: ("parallel", "九工位装配机。生产进度、扩展槽、当前负载和样板都在同一页。"),
    7: ("card-links", "在 ME 子网的「已接仓口」中查找这张卡用在哪里。选择设备可以跳到相应仓口。"),
    8: ("wireless", "点选能源输入仓，核对本地功率与无线频道。切换频道后要应用设置。"),
    9: ("structure", "逐层核对多方块的机壳、线圈和仓口。组装前可以检查缺件。"),
    12: ("packs", "三张卡片各自展示同一条示范产线。进入全景对比后，按数字键切换风格。"),
    13: ("material-index", "材质图鉴可以查询物品、设备、地形与界面图。更换个人图片后点击重新加载。"),
    14: ("forks", "复制进度和恢复上一版都会另存为独立世界。要从零开始，选择同种子新建。"),
    10: ("helios", "在八段恒星环闭合后，全环发电达到 100 MW。完成结算仍可回到工厂。"),
}
style = """
:root{color-scheme:dark;--a:#6de8c5;--paper:#102028;--line:#304852}
*{box-sizing:border-box}html{scroll-padding-top:1.4rem}
body{margin:0;background:#0b161c;color:#dce9ea;font:16px/1.85 "Microsoft YaHei UI","Microsoft YaHei",sans-serif}
main{max-width:1130px;margin:auto;padding:36px clamp(15px,4vw,46px) 86px}
header{display:flex;justify-content:space-between;gap:12px;align-items:baseline;flex-wrap:wrap;letter-spacing:.12em;
font-size:13px;font-weight:bold;color:var(--a);border-bottom:1px solid var(--line);padding-bottom:16px}
header span{letter-spacing:.03em;color:#acbec7}h1,h2{line-height:1.45;color:#f3fbff}
h1{font-size:clamp(27px,4vw,46px);margin:24px 0 12px}h2{font-size:clamp(21px,3vw,30px);margin:0 0 22px}
section{border-top:1px solid var(--line);margin-top:38px;padding-top:36px}
h2 small,nav small{font: bold .75em Consolas,monospace;color:var(--a);margin-right:15px}
nav{display:grid;grid-template-columns:repeat(auto-fit,minmax(222px,1fr));gap:6px;margin:22px 0 28px}
a{color:#bde4e5;text-decoration:none}nav a{display:flex;align-items:center;background:#19313b;padding:9px 15px;font-size:15px}
a:hover,a:focus{color:#fff;text-decoration:underline}nav a:hover,nav a:focus{background:#1d4852;outline:1px solid var(--a)}
strong,td:first-child{color:#ffd18a}code{background:#1a343d;padding:2px 5px;color:#bde9fc;overflow-wrap:anywhere}
p,li,td{overflow-wrap:anywhere}li{padding:5px 0}li::marker{color:var(--a);font-weight:bold}ol,ul{padding-left:24px}
figure{margin:25px 0 18px}img{width:100%;height:auto;display:block;border:1px solid var(--line)}
figcaption{background:#1b3039;color:#bed6dd;padding:10px 16px;font-size:14px}summary{color:var(--a);cursor:pointer}
.scroll{overflow-x:auto}table{width:100%;min-width:550px;border-collapse:collapse;background:var(--paper)}
td,th{padding:9px 13px;border:1px solid #39505b;text-align:left;vertical-align:top}th{color:var(--a);background:#172e36}
footer{margin-top:28px;border-top:1px solid var(--line);padding-top:16px;color:#96b3bf;font-size:14px}
@media print{*{color:#111!important;background:white!important}figure,table,li{break-inside:avoid}
nav,a[href="#top"]{display:none}section{break-before:page;margin:0;padding:0}main{padding:0}table{min-width:0}}
"""
def handout(qa, local):
    edition = "本机材质版" if local else "独立素材版"
    lines = guide.read_text(encoding="utf-8-sig").splitlines()
    topics = [s[3:] for s in lines if s.startswith("## ")]
    require(len(topics) == 14, "Update guide chapter images")
    out = ['<!doctype html><html lang="zh-CN"><head><meta charset="UTF-8">',
           '<meta name="viewport" content="width=device-width,initial-scale=1">',
           f'<title>能量全满！ · 工厂指南</title><style>{style}</style></head><body><main id="top">',
           f'<header>MCAE　/　工厂指南<span>{edition}　 ·　{version}　 ·　 Windows x64</span></header>']

    def end_chapter(number):
        if number in scenes:
            key, caption = scenes[number]
            path = shots / (key + ".png")
            require(path.name in qa["frames"], "Missing fresh frame " + path.name)
            data = path.read_bytes()
            require(data.startswith(png), path)
            w, h = struct.unpack_from(">II", data, 16)
            pixels = base64.b64encode(data).decode("ascii")
            lazy = ' loading="lazy"' if number else ""
            out.append(f'<figure><img width="{w}" height="{h}"{lazy} src="data:image/png;base64,{pixels}" alt="{caption}"><figcaption>{caption}</figcaption></figure>')
        if number:
            out.append('<a href="#top">回到目录 ↑</a></section>')

    state = ""
    def change(mode=""):
        nonlocal state
        if state == mode:
            return
        if state:
            out.append("</table></div>" if state == "table" else "</"+state+">")
        if mode:
            out.append('<div class="scroll"><table>' if mode == "table" else "<"+mode+">")
        state = mode

    chapter = 0
    for line in lines:
        if line.startswith("|"):
            if re.fullmatch(r"[\|:\- ]+", line):
                continue
            tag = "td" if state == "table" else "th"
            change("table")
            out.append("<tr>"+"".join(f"<{tag}>"+inline(v.strip())+f"</{tag}>" for v in line.strip("|").split("|"))+"</tr>")
        elif line.startswith("- "):
            change("ul")
            out.append("<li>"+inline(line[2:])+"</li>")
        elif re.match(r"^\d+\. ", line):
            change("ol")
            out.append("<li>"+inline(line.split(". ", 1)[1])+"</li>")
        else:
            change()
            if line.startswith("# "):
                out.append("<h1>"+inline(line[2:])+"</h1>")
                out.append('<nav aria-label="章节目录">'+"".join(f'<a href="#part{i}"><small>{i:02}</small>{inline(name)}</a>' for i,name in enumerate(topics, 1))+"</nav>")
            elif line.startswith("## "):
                end_chapter(chapter)
                chapter += 1
                out.append(f'<section id="part{chapter}"><h2><small>{chapter:02}</small>{inline(line[3:])}</h2>')
            elif line:
                out.append("<p>"+inline(line)+"</p>")
    change()
    end_chapter(chapter)
    out.append('<footer>Mine. Craft. Automate Everything!　 ·　以上截图取自随附客户端的测试世界。</footer></main></body></html>')
    book = player / "游玩指南.html"
    book.write_text("\n".join(out), encoding="utf-8")
    shutil.copy2(book, release/book.name)
    shutil.copy2(guide, player/guide.name)
    if local:
        shutil.copy2(credits, player/credits.name)
        shutil.copy2(classic_credits, player/classic_credits.name)
    shutil.copy2(shots/"coast.png", release/"实机预览.png")

def gallery(qa, local):
    """Self-contained comparison of the actual tested game, including orthographic and cutaway views."""
    require({"packs.png","material-index.png"}.issubset(qa["frames"]),"Missing picker images")
    scenes = ("yard","machines","terminal","bays","drive","craft","hud","top","cut")
    styles = ("factory","classic","gemini")
    grid = []
    size = None
    for scene in scenes:
        row = []
        for style in styles:
            filename = f"pack-{scene}-{style}.png"
            require(filename in qa["frames"], "Stale pack preview " + filename)
            data=(shots/filename).read_bytes()
            actual=struct.unpack_from(">II",data,16)
            size=size or actual
            require(data.startswith(png) and actual==size, "Invalid pack capture " + filename)
            row.append("data:image/png;base64,"+base64.b64encode(data).decode("ascii"))
        require(len(set(row))==3, "All 3 packs should be visually different")
        grid.append(row)
    template = (root/"Tools/pack_gallery.html").read_text(encoding="utf-8")
    template = template.replace("@@VERSION@@",version).replace("@@EDITION@@","本机材质版" if local else "独立素材版")
    template = template.replace("@@RATIO@@",format(size[0]/size[1],".9f"))
    target=player/"材质对比.html"
    target.write_text(template.replace("@@FRAMES@@",json.dumps(grid,separators=(",",":"))),encoding="utf-8")
    shutil.copy2(target,release/target.name)
    shutil.copy2(shots/"packs.png",release/"材质包.png")
    shutil.copy2(shots/"material-index.png",release/"材质图鉴.png")

def files(folder):
    skip = {"obj", "bin", ".qa", "__pycache__", "results", "post-balance", ".vs", ".git"}
    for path in sorted(folder.rglob("*")):
        parts = set(path.relative_to(folder).parts)
        if not path.is_file() or parts & skip or path.is_symlink():
            continue
        if "recovery" in parts and not path.name.startswith("seed-411-"):
            continue
        yield path

def project_files(local):
    for name in (".gitignore", ".gitattributes", "README.md", "开发说明.md", "游玩指南.md", "验收报告.md"):
        yield root / name
    if local:
        yield credits
        yield classic_credits
    for folder in ("Assets", "Packages", "ProjectSettings"):
        for f in files(sources/folder):
            require(f.suffix.lower() in {".cs",".shader",".png",".unity",".asset",".meta",".bytes",".ogg",".txt",".json"}, f)
            yield f
    yield root/"Tools/pack_gallery.html"
    for f in files(root/"Tools"):
        if f.suffix.lower() in {".cs", ".csproj", ".ps1", ".py", ".cjs", ".md", ".csv", ".json"}:
            yield f
    for f in files(root/"Docs"):
        if f.suffix.lower() in {".png",".md"}:
            yield f

def archive(name, entries, base):
    target = release / name
    temp = release / (name + ".new")
    members = [(f, f.relative_to(base).as_posix()) for f in entries]
    with ZipFile(temp, "w", compression=ZIP_DEFLATED, compresslevel=7) as z:
        for f, member in members:
            z.write(f, member)
    with ZipFile(temp) as z:
        require(z.testzip() is None, "Bad ZIP checksum")
        require(len(z.namelist()) == len(members) == len({n.casefold() for n in z.namelist()}), "Duplicate files")
        for f, member in members:
            require(z.read(member) == f.read_bytes(), member)
    temp.replace(target)
    print(name, len(members), "files", target.stat().st_size, "bytes verified")
    return hash_file(target)+"  "+name

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--independent", action="store_true", help="Clean checkout and player with original artwork only")
    mode.add_argument("--local", action="store_true", help="Private copy including all locally supplied assets")
    args = parser.parse_args()
    qa = check_resources(args.local)
    handout(qa, args.local)
    gallery(qa, args.local)
    allowed = {"FullPower.exe","UnityPlayer.dll","UnityCrashHandler64.exe","FullPower_Data","MonoBleedingEdge","材质对比.html","游玩指南.html","游玩指南.md"}
    if args.local:
        allowed.update([credits.name,classic_credits.name])
    require({p.name for p in player.iterdir()} == allowed, "Check for stale files in the player output")
    prefix = "能量全满-"+version if args.local else "MCAE-"+version+"-独立素材"
    checks = [
        archive(prefix + "-Windows-x64.zip", list(files(player)), release),
        archive(prefix + "-Unity工程.zip", list(project_files(args.local)), root)
    ]
    (release/"SHA256.txt").write_text("\n".join(checks)+"\n", encoding="utf-8")
    print(f"Checksums in Release/{version}/SHA256.txt")

if __name__ == "__main__":
    main()
