namespace FullPower
{
    public sealed partial class Factory
    {
        partial void ResetStarter(bool classic);
        partial void StarterAfterLoad();
        partial void StarterHand(string id, int batches, ref string error);
        partial void StarterMax(string id, ref int max);

        partial void MiningBeforeTick();
        partial void MiningAfterLoad();
        partial void MiningPlaced(Machine m);
        partial void MiningRemove(Machine m);
        partial void MiningValidate(int x, int y, int z, ref string ore, ref string error);
        partial void MiningYield(Machine m, ref int units);
        partial void MiningCheck(Machine m, ref string reason);
        partial void MiningPower(Machine m, ref int demandKW);

        partial void IndustryAfterLoad();
        partial void IndustryBeforeTick();
        partial void IndustryTick();
        partial void IndustryRemove(Machine m, ref string error);
        partial void IndustryPlaced(Machine m);
        partial void IndustryPower(Machine m, ref int demandKW, ref int generationKW, ref int startupKW);
        partial void IndustryAccepts(Machine m, Recipe recipe, ref bool allowed);

        private bool CanProcess(Machine m, Recipe recipe)
        {
            if (recipe == null || recipe.machine != m.id) return false;
            bool allowed = true;
            IndustryAccepts(m, recipe, ref allowed);
            return allowed;
        }
    }
}
