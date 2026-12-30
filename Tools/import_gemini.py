"""Import Gemini Neon's commissioned style in a separate, redistributable namespace."""
from pathlib import Path
from argparse import ArgumentParser
from hashlib import sha256
import json, struct, re, zlib

root = Path(__file__).resolve().parents[1]
ap = ArgumentParser(description=__doc__)
ap.add_argument("source", type=Path, nargs="?", default=root/"ArtDrop/Gemini")
src = ap.parse_args().source
resources = root/"FullPower/Assets/Resources"
out = resources/"Styles/Gemini"
keys = {p.stem for p in (resources/"MCAE").glob("*.bytes")}
images = {p.stem:p for p in (src/"textures").glob("*.png")}
if not keys or images.keys() != keys:
    raise ValueError(sorted(keys ^ images.keys()))
originals = {sha256(p.read_bytes()).digest() for folder in ("Pixels","ClassicLocal","MCAE")
             for p in (resources/folder).glob("*.bytes")}
theme = json.loads((src/"theme.json").read_text(encoding="utf-8-sig"))
required = "name description ink muted bg panel raised edge accent gold red blue grass leaves water wire".split()
for i,k in enumerate(required):
    value=theme.get(k)
    if not isinstance(value,str) or not value or (i>1 and not re.fullmatch("#[a-fA-F0-9]{6}",value)):
        raise ValueError(k)
batch = {}
for key, file in images.items():
    data = file.read_bytes()
    if len(data)<44 or data[:8] != b'\x89PNG\r\n\x1a\n' or sha256(data).digest() in originals:
        raise ValueError(file)
    w,h = struct.unpack_from(">II",data,16)
    if w!=h or w not in (16,32,64) or (key.startswith("skin_") and w!=32):
        raise ValueError((file,w,h))
    i=8
    while i < len(data):
        n=struct.unpack_from(">I",data,i)[0]
        if zlib.crc32(data[i+4:i+8+n])!=struct.unpack_from(">I",data,i+8+n)[0]:
            raise ValueError(file)
        i+=12+n
    batch[out/"Tiles"/(key+".bytes")]=data
batch[out/"theme.json"]=(json.dumps({k:theme[k] for k in required},ensure_ascii=False,indent=2)+"\n").encode()
(out/"Tiles").mkdir(parents=True,exist_ok=True)
for p,data in batch.items():
    if not p.exists() or p.read_bytes()!=data:
        p.write_bytes(data)
print(theme["name"],len(keys),"IDs, validated")
