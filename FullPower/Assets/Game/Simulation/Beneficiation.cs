using System;
using System.Collections.Generic;

namespace FullPower
{
    public sealed partial class Machine
    {
        // The residue belongs to the installed machine, never to its removable
        // parts. Swapping modules cannot copy residue or replay old production.
        public int separatorProgress,recoveryHalves,separatorMade,recoveryMade;
    }

    public sealed partial class Factory
    {
        public const string Separator="augment_separator",Recovery="augment_recovery";

        // One pending entry per ore, saved independently of physical rigs. This
        // covers the final 2x batch when only one raw unit fits below a target.
        public List<Stack> pendingRecovery=new List<Stack>();

        // Only products obtainable from starter or short-range deposits can
        // emerge as a by-product. Deep resources still need their own survey.
        public static string Companion(string ore)=>ore switch
        {
            "iron_ore" or "platinum_ore" or "osmium_ore"=>"nickel_ingot",
            "copper_ore" or "iridium_ore"=>"gold_ingot",
            "tin_ore" or "silver_ore" or "uranium_ore"=>"lead_ingot",
            "lead_ore" or "gold_ore"=>"silver_ingot",
            "coal_ore" or "quartz_ore"=>"redstone",
            "redstone_ore" or "lapis_ore"=>"quartz",
            "diamond_ore" or "emerald_ore"=>"lapis",
            "nickel_ore"=>"copper_ingot",
            "aluminum_ore"=>"iron_ingot",
            "tungsten_ore"=>"tin_ingot",
            _=>""
        };
        public static bool MinePart(string part)=>part==Separator||part==Recovery;
        public bool Separating(Machine m)=>ModernGeology&&m?.id=="miner"&&m.seam!=null&&m.Installed(Separator)>0;
        public float RecoveryFactor(Machine m)
        {
            if(!ModernGeology||m?.id!="miner"||m.seam==null||m.Installed(Recovery)==0)return 1;
            return m.grade>=4&&HasTech("full_recovery")?2f:1.5f;
        }
        public int RecoveryWaiting(string ore)
        {
            if(pendingRecovery!=null)
                foreach(var item in pendingRecovery)if(item.id==ore)return item.count;
            return 0;
        }
        static int RefinedYield(string product)=>Math.Max(1,Catalog.Recipe(product)?.count??1);

        // Compare like-for-like with MiningLevel. Keep fractional batches
        // (e.g. two redstone dust) without rounding them up to a raw block.
        int RecoveryRoom(MineDispatch rule,string product,int rawInBatch)
        {
            int have=Count(product);
            if(!rule.demand||!rule.includeRefined)return int.MaxValue-have;
            long available=(long)rule.high-Count(rule.ore)-rawInBatch;
            return Clamp(Math.Min(int.MaxValue-have,(available+1)*RefinedYield(product)-1-have));
        }
        void CreditRecovery(string product,int count)
        {
            if(count<=0)return;
            Add(product,count);
            Record(product,count);
            OnFactoryOutput(product,count,0);
        }
        void FlushRecovery(MineDispatch rule)
        {
            if(pendingRecovery==null||pendingRecovery.Count==0||!ModernGeology)return;
            int pending=RecoveryWaiting(rule.ore);
            if(pending<=0)return;
            string product=OreProduct(rule.ore);
            int paid=Math.Min(pending,RecoveryRoom(rule,product,0));
            if(paid<=0)return;
            Change(pendingRecovery,rule.ore,-paid);
            CreditRecovery(product,paid);
        }
        // Called after the ordinary ore has passed its capacity, remaining-stock
        // and dispatch checks, but before the common vein ledger is debited.
        bool AwardRecovery(Machine m,ref int extracted)
        {
            if(!ModernGeology||extracted<=0||m.seam==null||m.seam.ore!=m.ore||m.dispatch==null)return true;
            bool separate=Separating(m);
            float factor=RecoveryFactor(m);
            if(!separate&&factor<=1)return true;
            string product=OreProduct(m.ore),side=Companion(m.ore);
            if(product==""||side=="")return true;
            int half=(factor==2?2:factor>1?1:0)*RefinedYield(product);
            int prior=Math.Max(0,Math.Min(1,m.recoveryHalves));
            int split=Math.Max(0,Math.Min(7,m.separatorProgress));
            int units=extracted;
            int due=(prior+units*half)/2;
            // Trim the last batch, always allowing at least one physical unit.
            // Any indivisible refined output waits for the next demand cycle.
            while(units>1&&due>RecoveryRoom(m.dispatch,product,units))
            {
                units--;
                due=(prior+units*half)/2;
            }
            int bonus=separate?(split+units)/8:0;
            int grant=Math.Min(due,RecoveryRoom(m.dispatch,product,units));
            if((long)Count(side)+bonus>int.MaxValue||
                (long)Count(product)+RecoveryWaiting(m.ore)+due>int.MaxValue)return false;
            extracted=units;
            if(separate)
            {
                m.separatorProgress=(split+units)%8;
                m.separatorMade=Clamp((long)m.separatorMade+bonus);
                CreditRecovery(side,bonus);
            }
            if(half>0)
            {
                m.recoveryHalves=(prior+units*half)%2;
                m.recoveryMade=Clamp((long)m.recoveryMade+due);
                if(due>grant)
                {
                    pendingRecovery??=new List<Stack>();
                    Change(pendingRecovery,m.ore,due-grant);
                }
                CreditRecovery(product,grant);
            }
            return true;
        }
    }
}
