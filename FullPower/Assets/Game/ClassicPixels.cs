using System;
using UnityEngine;

namespace FullPower {
    // Small pixel surfaces for the grey industrial pack. The independent player
    // has complete controls and labelled machines even with no local overrides.
    internal static class ClassicPixels {
        sealed class Canvas {
            internal readonly int size;
            internal readonly Color32[] pixels;
            internal Canvas(int n){size=n;pixels=new Color32[n*n];}
            internal void Rect(int x,int y,int w,int h,int rgb){
                var c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                for(int j=0;j<h;++j)for(int i=0;i<w;++i)pixels[(size-1-y-j)*size+x+i]=c;
            }
            internal void Stroke(int margin,int hi,int lo,int thickness){
                int w=size-margin*2,t=thickness;
                Rect(margin,margin,w,t,hi);
                Rect(margin,margin,t,w,hi);
                Rect(margin,size-margin-t,w,t,lo);
                Rect(size-margin-t,margin,t,w,lo);
                if(hi==lo)return;
                for(int k=0;k<t;k++){
                    Rect(margin+k,size-margin-t+k,1,t-k,lo);
                    Rect(size-margin-t+k,margin,1,t-k,hi);
                }
            }
            internal Texture2D Finish(string name){
                var result=new Texture2D(size,size,TextureFormat.RGBA32,false){
                    name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp
                };
                result.SetPixels32(pixels);result.Apply(false);
                return result;
            }
        }
        // The supplied pack uses a colourable mineral mask and ingot. Keep
        // the source pixels intact on disk and composite once at load time.
        internal static void Tungsten(Texture2D tile,Texture2D rock){
            var pixels=tile.GetPixels32();
            Color32[] background=rock?rock.GetPixels32():null;
            for(int i=0;i<pixels.Length;i++){
                var c=pixels[i];
                float l=c.r/255f;
                Color32 metal=Color.Lerp(new Color(.085f,.112f,.18f),new Color(.66f,.72f,.85f),l*l);
                if(background==null)metal.a=c.a;
                else{
                    int u=i%tile.width*rock.width/tile.width,v=i/tile.width*rock.height/tile.height;
                    metal=Color32.Lerp(background[v*rock.width+u],metal,c.a/255f);
                }
                pixels[i]=metal;
            }
            tile.SetPixels32(pixels);tile.Apply(false);
        }
        internal static Texture2D Frame(string key){
            var c=new Canvas(32);
            switch(key){
                case "skin_panel":
                    c.Rect(0,0,32,32,0xc6c6c6);c.Stroke(0,0x171717,0x171717,2);c.Stroke(2,0xffffff,0x555555,3);
                    break;
                case "skin_well":
                case "skin_slot":
                    c.Rect(0,0,32,32,key=="skin_well"?0xb6b6b6:0xb2b2b2);
                    c.Stroke(0,0x525252,0xffffff,2);
                    c.Rect(0,30,2,2,0xbdbdbd);c.Rect(30,0,2,2,0xbdbdbd);break;
                case "skin_active":
                    c.Rect(0,0,32,32,0xd0d9ef);c.Stroke(0,0x1e2946,0x1e2946,2);c.Stroke(2,0x7986a3,0xf3f7ff,2);break;
                case "skin_button":
                case "skin_tab":
                    c.Rect(0,0,32,32,0xbcbcbc);c.Stroke(0,0x202020,0x202020,2);c.Stroke(2,0xf2f2f2,0x676767,2);break;
                default:return null;
            }
            return c.Finish(key);
        }

        internal static Texture2D Block(string key){
            // The central glyph identifies a machine from overhead. Frames are
            // aligned so that rows of connected machines have a common seam.
            switch(key){
                case "machine_shell":case "casing":case "iron_block":case "steel_floor":
                case "miner":case "generator":case "coal_generator":case "furnace":
                case "terminal":case "controller":case "controller_powered":case "assembler":case "molecular_assembler":
                case "energy_cell":case "cpu":case "generator_top":case "miner_top":case "chassis":case "me_drive":
                case "job_memory":case "coprocessor":case "flux_receiver":case "flux_sender":
                case "press":case "chemical":case "engineering":case "energy_hatch":case "input_hatch":
                case "output_hatch":case "fluid_port":case "pump":case "electrolyzer":case "turbine":
                case "condenser":case "high_furnace":case "steam_boiler":case "line_factory":case "exchange":
                case "scanner":case "replicator":case "uu_maker":case "reactor":case "fusion_plant":
                case "launchpad":case "dyson":case "coil":case "coil2":case "coil3":
                case "grate":case "tiles":case "concrete":case "capacitor":case "solar_panel":
                case "coal_generator_idle":case "generator_idle":case "miner_idle":case "furnace_idle":
                case "kiln_lit":case "wooden_side":break;
                default:return null;
            }
            var c=new Canvas(16);
            const int black=0x272b2c,white=0xf7f7f7,grey=0x9b9ea0,dark=0x505254,orange=0xea8230,
                purple=0xa16bd7,red=0xb22b30,green=0x63ca4a,blue=0x4d96cf,ice=0x99dcec,yellow=0xf6d14a;
            void B(int x,int y,int w,int h,int color)=>c.Rect(x,y,w,h,color);
            void Vent(int x,int y,int length,int rows){
                for(int i=0;i<rows;i++){B(x,y+i*2,length,1,dark);B(x+1,y+i*2,length-2,1,black);}
            }
            void Port(int color,int center){
                B(4,5,8,6,dark);B(5,4,6,8,dark);B(5,5,6,6,black);
                B(6,5,4,6,color);B(5,6,6,4,color);B(6,6,4,4,center);
            }
            void Cell(int color){
                B(4,4,8,8,dark);B(5,5,6,6,black);B(6,6,4,4,color);B(7,7,2,2,white);
            }
            void Arrow(bool down,int color){
                B(3,3,10,10,dark);B(4,4,8,8,black);
                for(int i=0;i<3;i++)B(5+i,down?8+i:7-i,6-i*2,1,color);
                B(7,down?5:8,2,3,color);
            }
            void Screen(int color){
                B(3,3,10,8,dark);B(4,4,8,6,black);B(5,5,5,1,color);B(5,7,3,1,color);
                B(3,12,7,1,dark);B(11,12,2,1,color);
            }
            void Band(int color){
                for(int i=0;i<3;i++){int y=3+i*4;B(3,y,10,2,black);B(4,y,7,1,grey);B(12,y,1,1,color);}
            }
            B(0,0,16,16,0xc2c5c6);c.Stroke(0,0x737779,0x444749,1);c.Stroke(1,0xf1f2f1,0x85898a,1);
            B(2,2,1,1,grey);B(13,2,1,1,grey);B(2,13,1,1,grey);B(13,13,1,1,grey);
            switch(key){
                case "machine_shell":case "casing":case "chassis":
                    c.Stroke(3,0xa6a9ab,0xdaddde,1);B(4,4,8,8,0xb8bbbc);break;
                case "iron_block":case "steel_floor": for(int i=0;i<3;i++)B(2,3+3*i,12,1,0xb5b8b9);break;
                case "tiles":B(7,0,1,16,dark);B(0,7,16,1,dark);break;
                case "concrete":B(0,0,16,16,0xa3a3a0);break;
                case "grate":B(1,1,14,14,0x51575b);for(int i=2;i<15;i+=3){B(i,1,1,14,grey);B(1,i,14,1,grey);}break;
                case "terminal":Screen(green);break;
                case "engineering": Screen(yellow);B(10,7,1,2,orange);break;
                case "scanner":Screen(ice);B(4,8,8,1,blue);break;
                case "exchange":Screen(orange);B(9,6,2,2,yellow);break;
                case "me_drive":Band(green);break;
                case "coprocessor":Band(orange);break;
                case "job_memory":Band(blue);break;
                case "cpu":Cell(purple);for(int i=0;i<4;i++){B(4+2*i,3,1,2,yellow);B(4+2*i,11,1,2,yellow);}break;
                case "controller":case "controller_powered":Cell(key=="controller"?grey:ice);
                    B(7,2,2,3,dark);B(7,11,2,3,dark);B(2,7,3,2,dark);B(11,7,3,2,dark);break;
                case "assembler":case "molecular_assembler":
                    B(3,3,10,10,black);for(int i=0;i<3;i++)for(int j=0;j<3;j++)B(4+3*i,4+3*j,2,2,(i==1&&j==1)?white:purple);break;
                case "generator":case "generator_idle":case "coal_generator":case "coal_generator_idle":
                    Vent(3,3,10,2);B(3,8,10,5,black);B(4,9,8,3,key.EndsWith("idle",StringComparison.Ordinal)?dark:key=="generator"?orange:red);
                    B(6,10,4,2,key.EndsWith("idle",StringComparison.Ordinal)?grey:yellow);break;
                case "miner":case "miner_idle":case "miner_top":
                    B(3,3,10,10,dark);B(4,4,8,8,black);
                    for(int i=0;i<4;i++)B(4+i,5+i*2,8-i*2,2,i%2==0?grey:white);
                    if(key!="miner_idle"){B(3,4,1,8,yellow);B(12,4,1,8,yellow);}break;
                case "generator_top":Vent(3,3,10,5);break;
                case "kiln_lit":case "furnace":case "furnace_idle":case "high_furnace":
                    B(3,4,10,8,dark);B(4,3,8,9,dark);B(4,5,8,6,black);
                    if(key!="furnace_idle"){B(5,8,6,3,red);B(6,8,4,2,orange);B(6,9,4,1,yellow);}
                    if(key=="high_furnace"){B(2,4,1,8,orange);B(13,4,1,8,orange);}break;
                case "solar_panel":
                    B(1,1,14,14,0x1a3468);for(int i=3;i<14;i+=3){B(1,i,14,1,0x4561a6);B(i,1,1,14,0x4561a6);}break;
                case "capacitor":case "energy_cell":B(5,4,6,9,dark);B(6,3,4,1,black);B(6,6,4,6,key=="energy_cell"?green:yellow);break;
                case "press":B(3,3,10,2,black);B(7,5,2,4,dark);B(4,8,8,2,grey);B(4,11,8,1,orange);B(3,12,10,1,dark);break;
                case "line_factory":B(3,3,10,10,dark);for(int i=3;i<=12;i+=3)B(4,i,8,2,grey);B(6,6,4,4,green);break;
                case "input_hatch":Arrow(true,green);break;
                case "output_hatch":Arrow(false,ice);break;
                case "flux_receiver":Arrow(true,red);B(2,2,12,1,red);break;
                case "flux_sender":Arrow(false,orange);B(2,13,12,1,red);break;
                case "energy_hatch":B(3,3,10,10,black);B(8,4,3,2,yellow);B(7,6,3,2,yellow);B(6,8,4,1,yellow);B(6,9,2,2,yellow);B(5,11,1,1,yellow);break;
                case "pump":Port(blue,black);B(7,2,2,6,ice);break;
                case "fluid_port":Port(ice,blue);break;
                case "turbine":Port(dark,grey);for(int i=0;i<3;i++){B(7,4+i,2,1,ice);B(4+i,7,1,2,ice);B(9+i,7,1,2,ice);B(7,9+i,2,1,ice);}break;
                case "condenser":Vent(3,3,10,5);B(5,3,1,10,ice);B(10,3,1,10,ice);break;
                case "electrolyzer":case "chemical":
                    B(4,3,3,10,dark);B(9,3,3,10,dark);B(5,6,1,6,blue);B(10,8,1,4,key=="chemical"?green:ice);break;
                case "steam_boiler":Port(white,grey);B(7,5,1,3,black);B(3,12,10,1,red);break;
                case "coil":case "coil2":case "coil3":B(1,2,14,12,black);for(int i=3;i<14;i+=3)B(1,i,14,2,key=="coil"?0xb16a32:key=="coil2"?0xbcd6d4:0x9455bd);break;
                case "reactor":Port(yellow,black);B(7,5,2,3,yellow);B(5,9,6,1,yellow);break;
                case "fusion_plant":Port(blue,ice);B(7,7,2,2,white);break;
                case "dyson":Port(orange,yellow);B(7,7,2,2,white);break;
                case "launchpad":B(3,3,10,10,dark);B(7,4,2,8,white);B(6,7,4,5,white);B(7,4,2,2,red);break;
                case "uu_maker":Cell(blue);B(7,5,2,6,ice);break;
                case "replicator":Cell(ice);B(3,7,10,2,blue);break;
                case "wooden_side":B(0,0,16,16,0x95603a);for(int i=2;i<15;i+=4)B(i,1,1,14,0x78492b);break;
            }
            return c.Finish(key);
        }
    }
}
