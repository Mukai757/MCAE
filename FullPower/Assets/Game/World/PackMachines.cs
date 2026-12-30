using UnityEngine;

namespace FullPower {
    internal sealed partial class PlantRenderer {
        // Both alternate packs use one uniform cell for every single-block host.
        // Ports, grades, directions and bay indicators are still live mesh parts.
        void PackBody(Machine m){
            int first=mesh.Count;
            bool bench=m.id=="workbench",kiln=m.id=="kiln",classic=Art.Classic;
            string id=m.id=="controller"&&m.online?"controller_powered":m.id;
            if(bench||kiln){
                Block(0,0,0,16,16,16,Color.white,bench?classic?"wooden_side":"plank":"furnace_side");
                Front(0,0,-.052f,16,16,bright,bench?"crafting_table_front":"kiln");
                Lid(0,16.06f,0,16,16,Color.white,bench?"crafting_table_top":classic?"furnace_top":"kiln");
                Turn(first,m);return;
            }
            if(classic){
                Block(0,0,0,16,16,16,Color.white,m.id=="me_drive"||m.id=="terminal"?"drive_side":"machine_shell");
                // Dark inset behind transparent AE panels, then the corresponding face.
                if(id=="assembler")Front(.55f,.55f,-.045f,15.45f,15.45f,Color.white,"fluix_block");
                if(id!="generator"&&id!="miner"&&id!="furnace")
                    Front(0,0,-.095f,16,16,Color.white,id);
                if(id=="solar_panel")Lid(.05f,16.05f,.05f,15.95f,15.95f,Color.white,id);
                else{
                    string top=id=="generator"?"generator_top":id=="miner"?"miner_top":id=="me_drive"?"drive_top":"machine_shell";
                    Lid(.02f,16.05f,.02f,15.98f,15.98f,Color.white,top);
                    Lid(1.65f,16.12f,1.65f,14.35f,14.35f,baseSteel);
                    if(id=="assembler")Lid(2,16.16f,2,14,14,Color.white,"fluix_block");
                    Lid(2,16.2f,2,14,14,Color.white,id);
                }
                if(m.grade>0)Lid(1,16.26f,14,15,15,GradeTint(m));
            }else{
                var trim=m.grade>0?GradeTint(m):copper;
                if(!compact){
                    Block(.35f,0,.35f,15.65f,1.6f,15.65f,dark);
                    Block(.75f,1.6f,.75f,15.25f,2.25f,15.25f,trim);
                }
                Block(1,compact?0:2.25f,1,15,13.5f,15,Color.white,"casing");
                Front(1,1.55f,.92f,15,13.5f,bright,id);
                Block(.4f,13.5f,.4f,15.6f,14.25f,15.6f,trim);
                Block(.95f,14.25f,.95f,15.05f,15.4f,15.05f,dark);
                Lid(1,15.46f,1,15,15,Color.white,id);
                if(!compact){
                    for(int i=0;i<4;i++){
                        float a=i%2==0?.45f:13.95f,b=i<2?.45f:13.95f;
                        Block(a,1.7f,b,a+1.6f,15.75f,b+1.6f,trim);
                        Lid(a+.17f,15.81f,b+.17f,a+1.41f,b+1.41f,amber);
                    }
                }
            }
            Turn(first,m);
        }
        void PackMotion(Machine m,Color signal){
            if(m.id=="workbench")return;
            int first=mesh.Count;
            if(m.id=="kiln"){
                if(factory.kilnHeat>0){
                    if(Art.Classic)Front(0,0,-.16f,16,16,Color.white,"kiln_lit");
                    else Front(4,3,-.12f,12,4.5f,amber,"",3);
                    Lid(4,16.15f,1,12,1.9f,coral,"",3);
                }
                Turn(first,m);return;
            }
            bool active=m.enabled&&m.online&&(m.active||m.capacity>0&&m.id=="generator");
            float top=Art.Classic?16.4f:15.9f;
            if(Art.Classic&&(m.id=="generator"||m.id=="miner"||m.id=="furnace")){
                string face=active||Art.Current.Replaced(m.id)?m.id:
                    m.id=="generator"?"generator_idle":m.id=="miner"?"miner_idle":"furnace_idle";
                Front(0,0,-.18f,16,16,Color.white,face);
            }
            if(m.Stations>1)BayLights(m,top);
            else{
                if(Art.Gemini&&active){
                    float u=7+Mathf.Sin(clock*2.3f+m.uid)*4.6f;
                    Lid(u,top,14.12f,u+2,15.15f,violet,"",3);
                }
                float amount=active?Mathf.Max(.12f,Mathf.Clamp01(m.progress)):0;
                Lid(3,top,.52f,13,2.06f,dark);
                Lid(3.35f,top+.1f,.79f,12.65f,1.79f,signal,"",active?3:0);
                if(amount>0)Lid(3.35f,top+.17f,.79f,3.35f+9.3f*amount,1.79f,bright);
            }
            Front(11.5f,1.7f,Art.Classic?-.24f:.78f,14,3.1f,signal,"",active?3:0);
            Turn(first,m);
        }
    }
}
