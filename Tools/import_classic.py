"""Stage only additional textures from the user's local files, exclusively for the classic pack.
No downloads. No execution of code from an archive. All of this pack is Git-ignored.
"""
from pathlib import Path
from zipfile import ZipFile
from io import BytesIO
from argparse import ArgumentParser
import struct, csv

root = Path(__file__).resolve().parents[1]
p = ArgumentParser(description=__doc__)
p.add_argument("--textures", type=Path, default=Path.home()/"MCAE/PNG")
p.add_argument("--modpack", type=Path)
args = p.parse_args()
mc = args.textures/"minecraft/textures"
ae = args.textures/"ae/assets/appliedenergistics2/textures"
pack = args.modpack or next((Path.home()/"Downloads").glob("*NovaEngineering*/modpack.mrpack"))
out = root/"FullPower/Assets/Resources/ClassicLocal"
images, info = {}, {}
def add(key, data, path):
    if key in images or data[:8]!=b'\x89PNG\r\n\x1a\n':
        raise ValueError(path)
    w,h=struct.unpack_from(">II",data,16)
    if max(w,h)>4096 or (not key.startswith("ui_") and w>h):
        raise ValueError((path,w,h))
    images[key]=data
    info[key]=path,f"{w}x{h}"
def put(folder, entries):
    for pair in entries.split():
        key, _, target = pair.partition('=')
        path = folder/((target or key)+'.png')
        add(key,path.read_bytes(),path.relative_to(args.textures).as_posix())
put(mc/'block',"""diamond_ore emerald_ore lapis_ore plank=oak_planks brick=bricks workbench=crafting_table_top
    kiln=furnace_front kiln_lit=furnace_front_on glass concrete=light_gray_concrete tiles=polished_andesite
    steel_floor=iron_block grate=iron_trapdoor wooden_side=crafting_table_side machine_shell=iron_block""")
put(mc/'item',"""wood_pick=wooden_pickaxe stone_pick=stone_pickaxe iron_pick=iron_pickaxe diamond_pick=diamond_pickaxe
    stick diamond emerald lapis=lapis_lazuli rocket=firework_rocket coolant=water_bucket""")
put(mc/'gui/sprites',"""ui_hotbar=hud/hotbar ui_highlight=hud/hotbar_selection
    ui_button=widget/button ui_button_down=widget/button_highlighted ui_disabled=widget/button_disabled""")
put(mc/'gui/container','ui_inventory=generic_54')
put(mc/'font','ui_ascii=ascii')
put(ae/'items',"""cell_1k=storage_cell_1k cell_4k=storage_cell_4k cell_16k=storage_cell_16k
    cell_64k=storage_cell_64k ae_card=view_cell job_memory=material_cell64k_part coprocessor=material_calculation_processor
    etched=material_engineering_processor_print wafer=material_silicon_print""")
put(ae/'blocks','me_drive=drive_front long_side=drive_side')
with ZipFile(pack) as modpack:
    def mod(prefix, entries):
        name=next(f for f in modpack.namelist() if f.startswith('overrides/mods/'+prefix) and f.endswith('.jar'))
        with ZipFile(BytesIO(modpack.read(name))) as jar:
            files=[f for f in jar.namelist() if f.startswith('assets/') and '/textures/' in f]
            for part in entries.split():
                key,fn=part.split('=')
                target=next((n for n in files if n.endswith('/textures/'+fn+'.png')),None)
                if not target:
                    raise ValueError((name,fn))
                add(key,jar.read(target),name.split('/')[-1]+' / '+target)
    mod("ThermalFoundation-"," ".join(k+"_ore=blocks/ore/ore_"+k+" "+k+"_ingot=items/material/ingot_"+k for k in ("lead","aluminum","iridium"))+
        " steel_ingot=items/material/ingot_steel heat_alloy=items/material/ingot_signalum superalloy=items/material/ingot_enderium "+
        " ".join("frame_"+v+"=items/upgrade/incremental_"+str(i) for i,v in enumerate(("hardened","reinforced","signal","resonant"),1)))
    mod("Mekanism-","osmium_ore=blocks/osmiumore osmium_ingot=items/osmiumingot chassis=blocks/steelcasing")
    mod("ImmersiveEngineering-","uranium_ore=blocks/ore_uranium uranium_ingot=items/metal_ingot_uranium")
    mod("industrialcraft-","""advanced_circuit=items/crafting/advanced_circuit
        coal_generator=blocks/generator/electric/semifluid_generator_front_active
        pump=blocks/machine/fluid/pump_front_active solar_panel=blocks/generator/electric/solar_generator_top
        scanner=blocks/machine/uu/scanner_front uu_maker=blocks/machine/uu/matter_generator_front_active
        replicator=blocks/machine/uu/replicator_front_active reactor=blocks/generator/reactor/nuclear_reactor_front_active
        furnace_idle=blocks/machine/processing/basic/electric_furnace_front
        miner_idle=blocks/machine/resource/miner_front generator_idle=blocks/generator/electric/generator_front""")

out.mkdir(exist_ok=True,parents=True)
for k,data in images.items():
    file=out/(k+'.bytes')
    if not file.exists() or file.read_bytes()!=data:
        file.write_bytes(data)
with (root/'经典材质来源.tsv').open('w',encoding='utf-8-sig',newline='') as f:
    t=csv.writer(f,delimiter='\t')
    t.writerow(('经典材质标识','来源文件','原图尺寸'))
    t.writerows((k,*info[k]) for k in sorted(info))
print(len(images),'private classic resources')
