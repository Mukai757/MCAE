"""Read just the selected local PNGs. No code in any archive is executed."""
from pathlib import Path
from zipfile import ZipFile
from io import BytesIO
import sys, struct

root = Path(__file__).resolve().parents[1]
out = root / "FullPower/Assets/Resources/Pixels"
out.mkdir(exist_ok=True, parents=True)
src = Path(sys.argv[1]) if len(sys.argv)>1 else Path.home() / "MCAE/PNG"
pack = Path(sys.argv[2]) if len(sys.argv)>2 else next((Path.home()/"Downloads").glob("*NovaEngineering*/modpack.mrpack"))
mc = src/"minecraft/textures"
ae = src/"ae/assets/appliedenergistics2/textures"
inventory={}
def add(key,raw,origin):
    assert raw[:8] == b'\x89PNG\r\n\x1a\n' and key not in inventory, key
    width,height=struct.unpack(">II",raw[16:24])
    assert width<=512 and height<=4096
    dest=out/(key+".bytes")
    if not dest.exists() or dest.read_bytes()!=raw: dest.write_bytes(raw)
    inventory[key]=(origin,str(width)+"x"+str(height))
def local(folder,path):
    for item in path.split():
        name=item.split('=')[-1]+'.png'
        key=item.split('=')[0].split('/')[-1]
        f=folder/name
        add(key,f.read_bytes(),f.relative_to(src).as_posix())
local(mc/"block","""grass_block_top grass_block_side oak_leaves oak_log_top oak_log water_still dirt sand stone bedrock gravel
iron_block smooth_stone furnace_side furnace_top furnace_front blast_furnace_front cut_copper dark_oak_planks obsidian
coal_ore iron_ore gold_ore redstone_ore copper_ore grass=grass_block_side leaves=oak_leaves water=water_still log=oak_log
crafting_table_front crafting_table_top chest_face=barrel_top redstone_block glowstone""")
local(mc/"item","""iron_ingot copper_ingot gold_ingot coal redstone iron_pickaxe diamond_pickaxe iron_axe compass=compass_16
book writable_book knowledge_book paper map filled_map clock=clock_00 iron_shovel spyglass comparator ladder_icon=stick
torch_icon=flint_and_steel""")
local(ae/"blocks","""drive_top drive_side drive_front molecular_assembler controller controller_powered energy_cell energy_acceptor quartz_ore
fluix_block interface inscriber cpu=crafting/storage_64k assembler=molecular_assembler terminal=drive_front
quantum_link energy_cell7 channel=crafting/accelerator""")
local(ae/"items","""quartz=material_certus_quartz_crystal pattern=encoded_pattern processor=material_engineering_processor
core=material_formation_core material_blank_pattern material_logic_processor material_calculation_processor certus_quartz_wrench
storage_cell_64k portable_cell""")
with ZipFile(pack) as modpack:
    def mod(prefix,paths):
        jar=next(f for f in modpack.namelist() if f.startswith("overrides/mods/"+prefix) and f.endswith(".jar"))
        with ZipFile(BytesIO(modpack.read(jar))) as z:
            for part in paths.split():
                k,path=part.split("=")
                f=next(f for f in z.namelist() if f.startswith("assets/") and f.endswith("/textures/"+path+".png"))
                add(k,z.read(f),jar.split('/')[-1]+' / '+f)
    metals=['tin','nickel','platinum','silver']
    mod("ThermalFoundation-"," ".join(k+"_ore=blocks/ore/ore_"+k+" "+k+"_ingot=items/material/ingot_"+k for k in metals)+
        " plate=items/material/plate_iron alloy=items/material/ingot_invar gear=items/material/gear_iron")
    mod("industrialcraft-","""generator=blocks/generator/electric/generator_front_active generator_top=blocks/generator/electric/generator_top
        miner=blocks/machine/resource/miner_front_active miner_top=blocks/machine/resource/miner_top
        furnace=blocks/machine/processing/basic/electric_furnace_front_active motor=items/crafting/electric_motor
        battery=items/battery/re_battery_4 circuit=items/crafting/circuit electric=items/crafting/advanced_circuit
        cable_skin=blocks/wiring/cable/copper_cable_0""")
    mod("ImmersiveEngineering-","wire=items/material_wire_copper cable=items/wirecoil_copper_insulated")
    sounds = out.parent/"SFX"
    sounds.mkdir(exist_ok=True)
    for prefix,files in [
        ("ImmersiveEngineering-",dict(place="chute1",remove="chute2",spark="spark0",switch="dire_switch")),
        ("EnderIO-1",dict(tap="tabswitch",notify="darksteel/modules/nightvision/on")),
        ("industrialcraft-",dict(power="Generators/GeneratorLoop",drill="Tools/Drill/DrillSoft",minerloop="Machines/MinerOp",wrench="Tools/Crowbar")),
        ("ThermalExpansion-",dict(heat="blocks/machine/furnace"))]:
        name=next(f for f in modpack.namelist() if f.startswith("overrides/mods/"+prefix) and f.endswith(".jar"))
        with ZipFile(BytesIO(modpack.read(name))) as z:
            for key,path in files.items():
                f=next(f for f in z.namelist() if f.endswith("/sounds/"+path+".ogg"))
                (sounds/(key+".ogg")).write_bytes(z.read(f))
                inventory['SFX/'+key]=(name.split('/')[-1]+' / '+f,'OGG')
lines=["资源标识\t来源文件\t原图尺寸"]
for key,(origin,size) in sorted(inventory.items()): lines.append(key+"\t"+origin+"\t"+size)
(root/"材质来源.tsv").write_text("\n".join(lines)+"\n",encoding="utf-8-sig")
print(len(inventory),"local assets saved from",pack.parent.name)
