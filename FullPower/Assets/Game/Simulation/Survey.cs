namespace FullPower {
    public sealed partial class Factory {
        public static readonly int[] SurveyTargets={3,6,10};
        public static readonly Stack[][] SurveyRewards={
            new[]{new Stack("generator",1),new Stack("cable",64)},
            new[]{new Stack("miner",2),new Stack("furnace",2),new Stack("cable",96)},
            new[]{new Stack("generator",3),new Stack("miner",4),new Stack("pattern",32),new Stack("platinum_ingot",12)}
        };
        public int DeepMade(string id)=>statistics.TryGetValue(id,out var f)?f.deep:0;
        public int SurveyCount {
            get {int count=0;foreach(var f in flows)if(f.deep>=64&&Catalog.IsOre(f.id))count++;return count;}
        }
        public string ClaimSurvey(){
            if(surveyTier>=SurveyTargets.Length)return "全部勘探奖励已领取";
            if(SurveyCount<SurveyTargets[surveyTier])return "还需完成更多矿种的开采记录";
            foreach(var item in SurveyRewards[surveyTier])Add(item.id,item.count);
            surveyTier++;return null;
        }
    }
}
