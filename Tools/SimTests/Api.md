# Simulation API, namespace FullPower
Successful actions return **null**, errors return a Chinese explanation. IDs are lowercase strings. Production and tech are scoped to the Factory instance (one per world). Initialize a new instance with `Initialize(creative)`, call `AfterLoad()` on deserialization and advance `Tick()` ten times per game second.

## Static definitions
- Catalog.Items, Catalog.Recipes, Catalog.Quests, Catalog.Techs are static List<ItemDef>, List<Recipe>, List<Quest>, List<Tech> respectively.
- Catalog.Name(string id) string for items/tech/quests. Catalog.Item(id), Catalog.Recipe(id), Catalog.Tech(id), Catalog.Quest(id) return relevant object or null. Catalog.IsOre(id), Catalog.IsMachine(id) bool.
- ItemDef: string id, name, desc, category, tech (required research id, "" = none); bool machine. category one of "设备","矿物","材料","零件","地形".
- Stack: string id; int count. All cost lists use List<Stack>.
- Recipe: string id (= output item id), name, desc, machine ("furnace"/"assembler"), tech (required research); bool hand; int count (output per batch); List<Stack> cost (per batch); float seconds (time per batch). furnace handles smelting, assembler handles all other recipes.
- Tech: string id,name,desc,icon (item id); int seconds; List<string> requires (tech ids), List<Stack> cost. Effects described by desc.
- Quest: string id,name,desc,icon (item id),chapter; int goal; List<Stack> rewards. Quests auto track cumulatively, no prerequisite to claim, chapter grouping. 
- Material and component IDs include iron_ingot copper_ingot tin_ingot nickel_ingot silver_ingot platinum_ingot gold_ingot coal quartz redstone plate wire motor circuit pattern processor alloy core battery.

## Factory
- machines List<Machine>, At(x,y,z) O(1), int supply,demand (kW all grids), int channels,channelLimit,cpus (connected channels used, total cap, active CPU slots), int ticks, completed (finished order count), bool creative. bool Unlocked(string itemId), HasTech(string id), HasTerminal (property, any online terminal). int Built(string id) current count.
- Count(string id) int available excluding reserves. Reserved(string id) int held for order. int HandMax(string id) in BATCHES. string Hand(string id,int batches=1) immediate. Manual furnace by setting Machine.selected. Furnace defaults to "*" i.e. round-robin all smeltable. Assembler defaults empty (orders only). string SetRecipe(Machine m,string id) "" for orders only, "*" for all, or recipe id. Orders always take priority after finishing current batch.
- Toggle(Machine m) toggles power. Rotate(Machine m) changes facing. TogglePattern(Machine m,string id) registers a recipe using one blank pattern or refunds it on removal. CanPattern(Machine m) checks tech and type. Remove(int x,int y,int z) and Place(string id,int x,int y,int z,int rot,string ore) check simulation constraints. The caller checks terrain, bedrock and support.
- Miners placed above a natural ore seam with Y from 1 to 32 receive the deepSeam flag from WorldView.Rich. DeepMade(oreId) counts output from these sites in addition to standard throughput. SurveyCount counts types with at least 64 units and ClaimSurvey grants the next milestone.
- string SetTarget(Machine m,int target) writes int Machine.target for miners, furnaces and assemblers; 0 = unlimited, otherwise products at or above target skip starting new continuous batches. No effect on orders. string Register(Plan p) revalidates and installs all missing patterns atomically.
- using (f.Batch()) { ... } to coalesce expensive connectivity rebuilds while pasting blueprint coordinates. Never Tick/Preview/Submit until scope ends.
- string research (current id or ""), float researchProgress (0..1); string StartResearch(string id), string CancelResearch() refunds all. string CanResearch(string id) null if OK. int Progress(Quest q) clamped to goal; bool Claimed(string id); string Claim(string id); Quest NextQuest() first unclaimed, null if all claimed.
- Plan Preview(string id,int count) always returns preview. Requests NEW units, excess included. string Submit(string id,int count) always rechecks then reserves. string Cancel(int number) by Order.number. int amounts 1..999. List<Order> orders open only. List<Order> history most recent 20 finished/canceled, newest first.
- Stats: int Made(string id), Used(string id) totals. int Recent(string id,bool consumption=false) last 60s; int Bucket(string id,int age,bool consumption=false) age=0..11: 0 current 5s bucket, 1 previous etc. 
 
## Plan
- bool ready; string error (first blocking reason, "" on success); int count (requested), output (actual); float seconds (serial total); List<Stack> reserve (available stock required), missing (deficits), steps (ordered outputs/count), unregistered (missing patterns); Machine problem (optional device to locate).

## Order
- int number, count (requested), produced (finished final items); string id (item id), status; float progress (0..1); List<Stack> held (order-specific virtual stock), steps (remaining planned output minus in-flight); Machine problem (optional). 

## Machine
- Coordinates x, y, z and rot are integers. id, ore, status are strings. online and active report current power and operation. Additional fields include int uid, grid, supply, demand, channels, channelLimit (its connected grid totals), power (this device kW demand), made (total output), job (0 if not executing an order). float progress, rate (power fraction 0..1), utilization (0..1). string selected (recipe for continuous operation, "" off, "*" all), product (actual current recipe), bool enabled, List<string> patterns.
- "automation" research unlocks terminal, assembler & patterns; "parallel" unlocks CPU; "channels" unlocks controller. Place adjacent to connect (six faces including vertical). Power and signal run through every enabled machine and cable. One online terminal provides one basic order slot and 4 automatic machine channels. CPUs expand slots, controller expands channels. One registered pattern per recipe per machine, zero additional throughput until connected. 

## Industrial commissions
- `CommissionsOpen` becomes true when the factory first completes a core order. Each world has a separate `commissions` value. The HUD can observe `active`, `ready`, `failed`, `wins`, `points`, `round` and the current dispatch via `CurrentCommission`.
- `Offer(0..3)` returns the current shipment, timed production, pattern job and grid inspection respectively. `AcceptCommission(slot)` selects one. `CommissionProgress(id)` returns an item or metric count. The event clock is measured in simulation ticks, and does not advance while paused.
- `ShipCommission()` deposits only unreserved stock. `DropCommission()` cancels a job or returns deposited supplies. `ClaimCommission()` confirms delivery, grants recovered components and adds points. `AdvanceCommissionRound()` requires three settled contracts and no active job. A fourth settlement before advancing adds 60 points.
- Timed output counts completed machine batches, including intermediate parts. Fabrication contracts count only the final delivery of orders submitted after acceptance. A grid inspection measures a single terminal network, holds its terminal UID across save/load and resets the streak if conditions are interrupted.
- `ExchangeCredits(index)` purchases a bundle from `DispatchBoard.Offers` using points earned in this world. Currency, progress, thresholds, current order queue and any staged shipment survive save/load.

## Repeatable tests

Run `dotnet run --project Tools/SimTests -c Release` from the workspace root. The .NET 8 test harness compiles the production simulation sources directly. It has no external test dependencies and never reads or writes player saves.

- The campaign test uses an unmodified standard starter inventory and the public factory commands. It passes ore IDs in place of terrain picking, walks all 15 tasks, researches all 8 technologies and places a final core order.
- The persistence comparison uses public-field JSON with nonserialized runtime caches excluded. Unity player verification separately exercises the actual JsonUtility/scene storage path.
- The scale test builds single connected networks with 100, 1,000 and 5,000 devices. Timings exclude terrain, rendering, UI, serialization, initial construction and Unity's runtime overhead. They are regression indicators for the simulation only.
