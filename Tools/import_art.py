"""Validate and stage the original MCAE sprites separately from the local texture pack."""
from pathlib import Path
import struct
import hashlib
import argparse

root=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('source',type=Path,nargs='?',default=root/'ArtDrop')
args=parser.parse_args()
out=root/'FullPower/Assets/Resources/MCAE'
legacy={hashlib.sha256(p.read_bytes()).digest() for p in (out.parent/'Pixels').glob('*.bytes')}
ids={'drive':'me_drive','solar':'solar_panel','flux_plug':'flux_sender','flux_point':'flux_receiver',
     'speed_module':'augment_speed','efficiency_module':'augment_efficiency','steel':'steel_ingot'}
batch={}
for folder in ('stock','icons','gui'):
    data=list((args.source/folder).glob('*.png'))
    if not data:
        raise SystemExit(f'Missing art folder {folder}')
    for file in sorted(data):
        b=file.read_bytes()
        if b[:8]!=bytes.fromhex('89504e470d0a1a0a') or len(b)<40:
            raise ValueError(file)
        w,h=struct.unpack_from('>II',b,16)
        if w!=h or w not in (16,32,64) or folder=='gui' and w!=32:
            raise ValueError((file,w,h))
        if hashlib.sha256(b).digest() in legacy:
            raise ValueError(f'Refusing local pack duplicate {file}')
        key=('skin_'+file.stem if folder=='gui' else ids.get(file.stem,file.stem) if folder=='icons' else file.stem)
        batch[key]=b
out.mkdir(exist_ok=True)
for name,data in batch.items():
    path=out/(name+'.bytes')
    if not path.exists() or path.read_bytes()!=data:
        path.write_bytes(data)
print(f'{len(batch)} original sprites & skins staged in {out.relative_to(root)}')
