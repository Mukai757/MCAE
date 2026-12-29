# Simulation API, namespace FullPower
Successful actions return **null**. Failures return a Chinese explanation. IDs are lowercase strings. Production and tech belong to one Factory instance per world. For a new world set `modern = true` and call `Initialize(creative, classic)`. Call `AfterLoad()` after deserialization and advance `Tick()` ten times per game second. A legacy save missing the modern flag retains its original electric rules until new hardware is installed or a power priority is applied.

## Static definitions
- Catalog.Items, Catalog.Recipes, Catalog.Quests, Catalog.Techs are static List<ItemDef>, List<Recipe>, List<Quest>, List<Tech> respectively.
- Catalog.Name(string id) string for items/tech/quests. Catalog.Item(id), Catalog.Recipe(id), Catalog.Tech(id), Catalog.Quest(id) return relevant object or null. Catalog.IsOre(id), Catalog.IsMachine(id) bool.
- ItemDef: string id, name, desc, category, tech (required research id, "" = none); bool machine. category one of "设备","矿物","材料","零件","地形".
- Stack: string id; int count. All cost lists use List<Stack>.
- A recipe stores the item ID, description, machine ID, research requirement, hand-crafting flag, batch yield, input stacks and serial duration in seconds. Standard processing uses the furnace or assembler. Industrial recipes name their required controller. The controller's structure, temperature and main storage connections also constrain pattern compatibility.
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
- The automation technology unlocks the terminal, assembler and patterns. The parallel and channels technologies unlock the CPU and controller. Six-face adjacency connects wires and devices. Workbenches, kilns and fluid pipes are insulated. One powered terminal provides one basic order slot and 4 automatic machine channels per network. CPUs expand slots and controllers expand channel limits.

## Retrofitting and station operation

- `QuoteUpgrade(m, size, grade)` reports net `delta` stacks, `removedBatches`, returned continuous inputs and the first validation error. Positive stacks must be paid and negative stacks return to public inventory. `Upgrade(m, size, grade)` validates again before moving any parts. A rack retains the exact control board cost paid, including across research and reload.
- The supported sizes are 1, 3, 5, 7 and 9. Each station uses a real machine, all kits up to its grade and one of each performance module installed on its host. The dispatch interface is shared. A patterned machine uses a single channel at every size. `InstallPart(m, id)` and `RemovePart(m, index)` install and refund actual quantities.
- `Machine.Stations` includes the original station at index 0. Use `BayProduct(i)`, `BayJob(i)`, `BayProgress(i)`, `BayWarmth(i)`, `BayStatus(i)` and `BayRecipe(i)` to inspect any station. `SetBayRecipe(m, index, id)` accepts an empty string to inherit the host, a minus sign for orders only, an asterisk for rotation, or a named recipe.
- Continuous processing research adds one heat step per completed identical batch, up to five. Each step shortens the next batch by 5 percent and adds 4 percent of the module-adjusted power demand. Missing power and inputs preserve heat. Recipe changes reset it. The thermal recovery module cancels this power increment.

## Dispatch and replenishment

- Each connected terminal network supplies one slot, 256 storage units and two launches per tick. Each connected CPU supplies the same. An online `job_memory` adds 1,024 storage units and a `coprocessor` adds four launches per tick. Both use one channel. A patterned host fitted with `augment_parallel` adds two launches.
- `Plan.memory` charges eight units per unique recipe plus one unit per scheduled batch. `Order.memory` records the original estimate. Read `storageUsed`, `storageLimit`, `dispatchUsed` and `dispatchLimit` on the factory. Displacing active orders returns their inputs to private escrow and keeps progress for each suspended batch.
- `SetPatternPriority(m, -2..2)` sets host preference. `PreferPattern(m, id)` favors one pattern among runnable branches of the same order. Independent orders take turns. A blocked order can lend its slot to a later order after 30 simulation ticks.
- `SetRestock(id, low, high, minBattery)` watches an unlocked crafted product. Inventory below low starts replenishment toward high in whole batches. `PendingOutput(id)` counts uncollected orders and active continuous work. Rules check every ten ticks, permit one concurrent automatic order per product, and retry after 300 ticks on cancellation. They do not register patterns or request replication. `ToggleRestock(id)` and `RemoveRestock(id)` leave current jobs unchanged.

## Dynamic power

- `SetPowerPriority(m, level)` accepts −1, 0, 1 and 2. Higher classes get first access. Within a class, local demand is settled before remote demand. A shortfall reduces the rate proportionally within an island. Radio receiver islands rotate turns. Startup requests are all-or-nothing and a failed peak consumes no energy.
- One unit in `stored` or `fuel` is one kilowatt for one simulation tick, equal to 0.1 kJ. A coal unit stores 76,800 such units. Each generator can use 320 per tick. A cell stores 360,000 and moves up to 720 per tick. `FuelCharging(m, enabled)` opts a cell into burning additional coal for charging.
- `ConfigureFlux(m, name, enabled)` configures a sender, receiver or energy hatch. An empty name selects the main channel. Radio energy comes only from local producers and cells. Receiver islands cannot re-export imported power. Neither channels nor item-network connections travel over radio.
- `supply` is potential capacity, `demand` includes requested startup peaks and `consumedKW` is accepted load. `wirelessKW` counts transfers once. `chargingKW`, `dischargedKW`, `batteryCapacity`, `batteryStored` and `BatteryPercent` summarize connected storage. For one island inspect `Machine.supply`, `demand`, `gridIn` and `gridOut`.
- The Unity entry point is `OpenUpgrade(machine, tab)`. Tabs 0 through 3 are retrofitting, station dispatch, electricity and replenishment. Passing a null machine enables selection from the panel.

## Industrial commissions
- `CommissionsOpen` becomes true when the factory first completes a core order. Each world has a separate `commissions` value. The HUD can observe `active`, `ready`, `failed`, `wins`, `points`, `round` and the current dispatch via `CurrentCommission`.
- `Offer(0..3)` returns the current shipment, timed production, pattern job and grid inspection respectively. `AcceptCommission(slot)` selects one. `CommissionProgress(id)` returns an item or metric count. The event clock is measured in simulation ticks, and does not advance while paused.
- `ShipCommission()` deposits only unreserved stock. `DropCommission()` cancels a job or returns deposited supplies. `ClaimCommission()` confirms delivery, grants recovered components and adds points. `AdvanceCommissionRound()` requires three settled contracts and no active job. A fourth settlement before advancing adds 60 points.
- Timed output counts completed machine batches, including intermediate parts. Fabrication contracts count only the final delivery of orders submitted after acceptance. A grid inspection measures a single terminal network, holds its terminal UID across save/load and resets the streak if conditions are interrupted.
- `ExchangeCredits(index)` purchases a bundle from `DispatchBoard.Offers` using points earned in this world. Currency, progress, thresholds, current order queue and any staged shipment survive save/load.

## Repeatable tests

Run `dotnet run --project Tools/SimTests -c Release` from the workspace root. The .NET 8 test harness compiles the production simulation sources directly. It has no external test dependencies and never reads or writes player saves.

- Two campaign tests use the unmodified industrial starter inventory and public factory commands. They pass ore IDs in place of terrain picking, walk all 15 tasks, research the original eight technologies and place a core order. The dynamic variant continues through 16 more technologies and builds a nine-station workshop, storage and a wireless link without grants.
- The integration tests compare the same 15 stations in 15, five and three machines. Each layout produces 150 plates in nine simulated seconds at 270 kW of active workshop load. Further tests cover actual industrial orders, startup peaks, single-channel sharing, interrupted multi-station refunds, automatic stock targets, a mixed power grid and inventory capacity limits.
- The persistence comparison uses public-field JSON with nonserialized runtime caches excluded. Unity player verification separately exercises the actual JsonUtility/scene storage path.
- The scale test builds single connected networks with 100, 1,000 and 5,000 devices. Timings exclude terrain, rendering, UI, serialization, initial construction and Unity's runtime overhead. They are regression indicators for the simulation only.
