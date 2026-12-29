using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FullPower;

// Run from workspace root: dotnet run --project Tools/SimTests -c Release
// No external packages. The serializer here deliberately persists public fields only,
// excluding [NonSerialized] caches, like Unity. Also run the editor save round-trip.
internal static partial class Program
{
    static int checks;
    static void Check(bool condition, string why)
    {
        checks++;
        if (!condition) throw new Exception(why);
    }
    static void Ok(string message) => Check(message == null, message ?? "");
    static void Bad(string message) => Check(!string.IsNullOrWhiteSpace(message), "Operation should have failed");
    static void Run(Factory f, int ticks)
    {
        for (int i = 0; i < ticks; i++) f.Tick();
    }
    static void Finish(Factory f, int timeout = 5000)
    {
        while (f.orders.Count > 0 && timeout-- > 0) f.Tick();
        Check(f.orders.Count == 0, "stalled order: " + string.Join(", ", f.orders.Select(o => o.id + " " + o.status)));
    }
    static int Amount(List<Stack> list, string id) => list.Where(s => s.id == id).Sum(s => s.count);
    static Factory New(bool creative = false)
    {
        var f = new Factory(); f.Initialize(creative); return f;
    }
    static Factory Rig(bool register = true)
    {
        var f = New();
        f.learned.Add("automation");
        f.Add("miner", -2); f.Add("assembler", 1); f.Add("terminal", 1);
        Ok(f.Place("generator", 0, 64, 0, 0, ""));
        Ok(f.Place("terminal", 1, 64, 0, 0, ""));
        Ok(f.Place("furnace", 1, 65, 0, 0, ""));
        Ok(f.Place("cable", 1, 66, 0, 0, ""));
        Ok(f.Place("assembler", 1, 67, 0, 0, ""));
        Ok(f.SetRecipe(f.At(1, 65, 0), ""));
        if (register)
        {
            f.Add("pattern", 6); Ok(f.Register(f.Preview("miner", 1)));
            Check(f.Count("pattern") == 0 && f.channels == 2, "registration cost / channels");
        }
        return f;
    }
    static void Stock(Factory f, int n = 1)
    {
        f.Add("iron_ore", 5 * n); f.Add("copper_ore", n);
    }
    static readonly JsonSerializerOptions Options = OptionsForFields();
    static JsonSerializerOptions OptionsForFields()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(t =>
        {
            for (int i = t.Properties.Count - 1; i >= 0; i--)
            {
                var info = t.Properties[i];
                if (!(info.AttributeProvider is FieldInfo field) || field.IsDefined(typeof(NonSerializedAttribute)))
                    t.Properties.RemoveAt(i);
            }
        });
        return new JsonSerializerOptions { IncludeFields = true, TypeInfoResolver = resolver };
    }
    static string Save(Factory f) => JsonSerializer.Serialize(f, Options);
    static Factory Load(string data)
    {
        Factory f = JsonSerializer.Deserialize<Factory>(data, Options);
        f.AfterLoad();
        return f;
    }
    static void Catalogue()
    {
        var all = new HashSet<string>();
        foreach (var item in Catalog.Items)
        {
            Check(all.Add(item.id), "duplicate id " + item.id);
            Check(item.tech == "" || Catalog.Tech(item.tech) != null, "unknown unlock " + item.tech);
        }
        foreach (var r in Catalog.Recipes)
        {
            Check(Catalog.IsMachine(r.machine), "unknown processing machine");
            Check(r.count > 0 && r.seconds > 0 && r.cost.Count > 0 && r.cost.All(c => all.Contains(c.id) && c.count > 0), "bad recipe " + r.id);
        }
        var stack = new HashSet<string>(); var finished = new HashSet<string>();
        void Visit(string id)
        {
            if (finished.Contains(id)) return;
            Check(Catalog.Tech(id) != null && stack.Add(id), "missing technology / cycle " + id);
            foreach (string before in Catalog.Tech(id).requires) Visit(before);
            stack.Remove(id); finished.Add(id);
        }
        foreach (var t in Catalog.Techs)
        {
            Check(all.Add(t.id) && Catalog.Item(t.icon) != null, "duplicate technology or missing icon " + t.id);
            Visit(t.id);
            Check(t.cost.All(c => all.Contains(c.id) && c.count > 0), "bad research cost");
        }
        foreach (var q in Catalog.Quests)
            Check(all.Add(q.id) && all.Contains(q.icon) && q.rewards.All(c => all.Contains(c.id) && c.count > 0), "bad quest " + q.id);
        Console.WriteLine($"{Catalog.Items.Count} items, {Catalog.Recipes.Count} recipes, {Catalog.Techs.Count} techs, {Catalog.Quests.Count} tasks");
    }
    static void WorldAndPower()
    {
        var f = New(); var other = New();
        Bad(f.Place("miner", 0, 1, 0, 0, "stone"));
        Bad(f.Place("generator", 0, -1, 0, 0, ""));
        Bad(f.Place("generator", 0, 256, 0, 0, ""));
        Ok(f.Place("generator", 0, 255, 0, 2, ""));
        Bad(f.Place("cable", 0, 255, 0, 0, ""));
        Ok(f.Place("miner", 0, 253, 0, 3, "iron_ore"));
        Run(f, 50); Check(f.Count("iron_ore") == 0, "isolated miner");
        Ok(f.Place("cable", 0, 254, 0, 0, ""));
        var m = f.At(0, 253, 0);
        Check(m.online && m.supply == 80 && m.demand == 12 && m.rot == 3, "vertical grid");
        Ok(f.Rotate(m)); Check(m.rot == 0, "rotation wrap");
        Run(f, 75); Check(f.Count("iron_ore") == 3 && f.Made("iron_ore") == 3, "mining throughput");
        Ok(f.Toggle(f.At(0, 254, 0))); Run(f, 50);
        Check(!m.online && f.Count("iron_ore") == 3, "disabled cable");
        Ok(f.Toggle(f.At(0, 254, 0))); Run(f, 25);
        Check(f.Count("iron_ore") == 4 && other.Count("iron_ore") == 0 && other.machines.Count == 0, "world isolation");
        Ok(f.Remove(0, 253, 0)); Bad(f.Remove(0, 253, 0)); Bad(f.Toggle(m));
        Check(f.Count("miner") == 2, "removal exact refund");
        Run(f, 600); Check(f.Recent("iron_ore") == 0 && f.Made("iron_ore") == 4, "minute buckets roll");
        f.Add("miner", 9);
        for (int i = 1; i <= 10; ++i) Ok(f.Place("miner", i, 255, 0, 0, "copper_ore"));
        Check(f.At(10, 255, 0).rate < 1 && f.At(10, 255, 0).rate > 0, "underpowered grid");
        Run(f, 25); Check(f.Count("copper_ore") == 0, "underload slows production");
        Run(f, 15); Check(f.Count("copper_ore") == 10, "underload still works");
    }
    static void Workshop()
    {
        var f = New();
        f.Add("iron_ore", 3); f.Add("copper_ore", 1);
        Bad(f.Hand("wire")); Bad(f.Hand("iron_ingot", -1)); Bad(f.Hand("iron_ingot", 4));
        Ok(f.Hand("iron_ingot", 3)); Ok(f.Hand("copper_ingot")); Ok(f.Hand("plate", 2)); Ok(f.Hand("wire"));
        Check(f.HandMax("motor") == 1, "manual capacity");
        Ok(f.Hand("motor"));
        Check(f.Count("motor") == 1 && f.Count("plate") == 1 && f.Used("wire") == 2, "manual costs and output");
        Bad(f.StartResearch("parallel")); Bad(f.Hand("terminal"));
        Ok(f.StartResearch("automation")); Bad(f.StartResearch("automation")); Run(f, 21);
        Check(f.Count("motor") == 0 && f.researchProgress > 0, "research escrow");
        Ok(f.CancelResearch()); Bad(f.CancelResearch());
        Check(f.Count("motor") == 1, "research refund");
        Ok(f.StartResearch("automation")); Run(f, 80);
        Check(f.HasTech("automation") && f.Unlocked("terminal") && f.research == "", "research completed");
        Ok(f.Claim("study")); Bad(f.Claim("study"));
        Check(f.Count("pattern") == 4, "reward once");
        Check(!Load(Save(f)).Claimed("power") && Load(Save(f)).Claimed("study"), "reward state survives");
    }
    static void Orders()
    {
        var f = Rig(false);
        var plan = f.Preview("miner", 1);
        Check(!plan.ready && plan.unregistered.Count == 6 && plan.problem != null, "missing pattern preview");
        Check(Amount(plan.missing, "iron_ore") == 5 && Amount(plan.missing, "copper_ore") == 1 &&
            Amount(plan.steps, "plate") == 5 && Amount(plan.steps, "wire") == 2, "shared branch sum");
        f.Add("pattern", 5); Bad(f.Register(plan)); Check(f.Count("pattern") == 5, "registration atomic");
        f.Add("pattern", 1); Ok(f.Register(plan));
        f.Add("iron_ore", 4); f.Add("copper_ore", 1);
        plan = f.Preview("miner", 1);
        Check(Amount(plan.missing, "iron_ore") == 1 && f.Count("iron_ore") == 4, "shortage preview is read-only");
        Bad(f.Submit("miner", 1)); Bad(f.Submit("miner", 0)); Bad(f.Submit("miner", 1000));
        f.Add("iron_ore", 1);
        Ok(f.Submit("miner", 1)); Bad(f.Submit("miner", 1));
        Check(f.Count("iron_ore") == 0 && f.Reserved("iron_ore") == 5, "prevent double reservation");
        Ok(f.Cancel(1)); Bad(f.Cancel(1)); Check(f.Count("iron_ore") == 5 && f.Reserved("iron_ore") == 0, "early cancel release");
        Ok(f.Submit("miner", 1)); Finish(f);
        Check(f.Count("miner") == 1 && f.Count("iron_ore") == 0 && f.Count("copper_ore") == 0, "end-to-end miner");
        Check(f.Made("plate") == 5 && f.Used("wire") == 2 && f.completed == 1 && f.history.Count == 2, "order statistics");
        Check(f.Progress(Catalog.Quest("expand")) == 1 && f.Progress(Catalog.Quest("teach")) == 4, "automation progression");
        f.Add("plate", 2); f.Add("wire", 1); f.Add("iron_ore", 3); f.Add("copper_ore", 1);
        var partial = f.Preview("miner", 1);
        Check(partial.ready && Amount(partial.reserve, "iron_ore") == 3 && Amount(partial.reserve, "copper_ore") == 1, "partial items");
        Ok(f.Submit("miner", 1)); Finish(f);
        Check(f.Count("wire") == 1 && f.Count("plate") == 0 && f.Count("miner") == 2, "surplus retained, target not consumed");
        var recipe = Catalog.Recipe("plate"); var cost = recipe.cost;
        recipe.cost = new List<Stack> {new Stack("motor", 1)};
        var cycle = f.Preview("plate", 1);
        Check(!cycle.ready && cycle.error.Contains("循环"), "cycle diagnosed");
        recipe.cost = cost;
    }
    static void Disconnects()
    {
        var f = Rig(); Stock(f);
        Ok(f.Submit("miner", 1)); Run(f, 20);
        Ok(f.Toggle(f.At(0, 64, 0)));
        var furnace = f.At(1, 65, 0); float progress = furnace.progress;
        Run(f, 25);
        Check(!f.HasTerminal && !furnace.online && furnace.progress == progress && !furnace.active, "blackout preserves progress");
        f = Load(Save(f)); Ok(f.Toggle(f.At(0, 64, 0))); Run(f, 5);
        Ok(f.Remove(1, 66, 0)); Run(f, 120);
        Check(f.orders.Count == 1 && f.orders[0].problem == f.At(1, 67, 0), "disconnect diagnostics");
        Ok(f.Place("cable", 1, 66, 0, 0, ""));
        Ok(f.TogglePattern(f.At(1, 67, 0), "plate")); Run(f, 120);
        Check(f.orders.Count == 1 && f.orders[0].status.Contains("样板"), "missing pattern diagnosis");
        Ok(f.TogglePattern(f.At(1, 67, 0), "plate")); Run(f, 3);
        Ok(f.Remove(1, 67, 0));
        Check(f.Count("pattern") == 4 && f.Count("assembler") == 1, "return installed cards and machine");
        Ok(f.Place("assembler", 1, 67, 0, 0, ""));
        foreach (string id in new[]{"plate","wire","motor","miner"}) Ok(f.TogglePattern(f.At(1, 67, 0), id));
        Finish(f);
        Check(f.Count("miner") == 1 && f.Count("iron_ingot") == 0 && f.Count("plate") == 0, "recovery once");
        Stock(f);
        Ok(f.Submit("miner", 1)); Run(f, 20); Ok(f.Cancel(2));
        Check(f.Count("iron_ore") == 4 && f.Count("iron_ingot") == 1 && f.Count("copper_ore") == 1,
            "cancel keeps completed batches, refunds only in-flight work");
    }
    static void SaveResume()
    {
        var f = Rig(); Stock(f, 3); f.Add("quartz", 2); f.Add("circuit", 2);
        Ok(f.StartResearch("parallel")); Ok(f.Submit("miner", 2)); Ok(f.Submit("motor", 1)); Run(f, 42);
        var recovered = Load(Save(f));
        Run(f, 450); Run(recovered, 450);
        Check(Save(f) == Save(recovered), "identical result after save and resume");
        Check(f.completed == 2 && f.Count("miner") == 2 && f.Count("motor") == 1 && f.HasTech("parallel"), "forward progress");
    }
    static void Parallel()
    {
        var f = Rig();
        f.learned.Add("parallel"); f.learned.Add("channels");
        f.Add("cpu", 4); f.Add("controller", 1);
        Ok(f.Place("cpu", -1, 64, 0, 0, "")); Ok(f.Place("cpu", -2, 64, 0, 0, ""));
        Ok(f.Place("cpu", -3, 64, 0, 0, ""));
        Check(f.cpus == 3 && f.channels == 4 && !f.At(-3, 64, 0).connected, "channel exhaustion");
        Ok(f.Place("controller", -4, 64, 0, 0, ""));
        Check(f.cpus == 4 && f.channels == 5 && f.channelLimit == 12, "channel expansion");
        f.Add("copper_ingot", 1); f.Add("iron_ore", 5);
        Ok(f.Submit("iron_ingot", 5)); Ok(f.Submit("wire", 2));
        Run(f, 3);
        Check(f.At(1, 65, 0).job == 1 && f.At(1, 67, 0).job == 2, "CPU dispatches concurrently");
        Finish(f);
        Check(f.Count("iron_ingot") == 5 && f.Count("wire") == 2, "parallel output");
    }
    static void Creative()
    {
        var f = New(true);
        Ok(f.Place("generator", 0, 2, 0, 0, "")); Ok(f.Place("assembler", 1, 2, 0, 0, ""));
        Ok(f.Place("terminal", 2, 2, 0, 0, "")); Ok(f.Hand("processor"));
        int old = f.Count("core");
        Ok(f.Register(f.Preview("core", 1))); Ok(f.Submit("core", 1)); Finish(f);
        Check(f.Count("core") == old + 1 && f.Count("pattern") == 999 && f.Count("generator") == 999, "creative sandbox");
    }
    static void StockLimits()
    {
        var f = Rig();
        var assembler = f.At(1, 67, 0);
        var furnace = f.At(1, 65, 0);
        Ok(f.SetTarget(assembler, 3)); Bad(f.SetTarget(assembler, -1));
        Bad(f.SetTarget(f.At(1, 64, 0), 10)); Bad(f.SetTarget(assembler, 1000000));
        Ok(f.SetRecipe(assembler, "wire"));
        f.Add("copper_ingot", 10);
        Run(f, 80);
        Check(f.Count("wire") == 4 && f.Count("copper_ingot") == 8, "top up whole batches");
        f.Add("wire", -3); Run(f, 20);
        Check(f.Count("wire") == 3 && f.Count("copper_ingot") == 7, "restart below threshold");
        Ok(f.Submit("wire", 4)); Finish(f);
        Check(f.Count("wire") == 7, "order bypasses top-up limit");
        Ok(f.SetTarget(furnace, 1)); Ok(f.SetRecipe(furnace, "*"));
        f.Add("iron_ore", 4); f.Add("gold_ore", 4);
        Run(f, 100);
        Check(f.Count("iron_ingot") == 1 && f.Count("gold_ingot") == 1, "multi-output thresholds");
        f.Add("miner", 1);
        Ok(f.Place("miner", 0, 65, 0, 0, "quartz_ore")); var miner = f.At(0, 65, 0);
        Ok(f.SetTarget(miner, 3)); Ok(f.SetRecipe(furnace, ""));
        Run(f, 120); Check(f.Count("quartz_ore") == 3 && !miner.active, "mine pauses");
        f.Add("quartz_ore", -1); Run(f, 30); Check(f.Count("quartz_ore") == 3, "mine reactivates");
        f.Add("plate", int.MaxValue);
        Ok(f.Submit("plate", 1)); Run(f, 30);
        Check(f.orders.Count == 1 && f.Count("plate") == int.MaxValue, "full warehouse blocks delivery");
        f.Add("plate", -1); Finish(f);
        Check(f.Count("plate") == int.MaxValue && f.completed == 2, "blocked delivery resumes once");
    }
    static void LostCpu()
    {
        var f = Rig();
        f.learned.Add("parallel"); f.Add("cpu", 1);
        Ok(f.Place("cpu", -1, 64, 0, 0, ""));
        f.Add("iron_ore", 1); f.Add("copper_ingot", 1);
        Ok(f.Submit("plate", 1)); Ok(f.Submit("wire", 2)); Run(f, 4);
        Check(f.At(1, 67, 0).job == 2, "second slot uses free assembler");
        Ok(f.Remove(-1, 64, 0)); f = Load(Save(f));
        Check(f.orders[1].suspended.Count == 1 && f.orders[1].suspended[0].progress > 0, "preserve suspended work");
        Finish(f, 36);
        Check(f.Count("plate") == 1 && f.Count("wire") == 2, "no priority inversion after CPU removal");
    }
    // Entire standard campaign, using only public game actions from an untouched starting
    // inventory. The test substitutes mined tile IDs for scene picking, not item grants.
    static void Campaign() => Campaign(false);
    static void ModernCampaign() => Campaign(true);
    static void Campaign(bool modern)
    {
        var f = New();
        f.modern = modern;
        void Place(string id, int x, int z, string ore = "") => Ok(f.Place(id, x, 65, z, 0, ore));
        void WaitFor(string id, int count)
        {
            int timeout = 8000;
            while (f.Count(id) < count && timeout-- > 0) f.Tick();
            Check(f.Count(id) >= count, "missing " + id + " now " + f.Count(id));
        }
        void Study(string id)
        {
            var t = Catalog.Tech(id);
            foreach (var cost in t.cost) WaitFor(cost.id, cost.count);
            Ok(f.StartResearch(id)); Run(f, t.seconds * 10);
            Check(f.HasTech(id), "incomplete research " + id);
        }
        void OrderItems(string id, int n)
        {
            var p = f.Preview(id, n);
            if (p.unregistered.Count > 0) Ok(f.Register(p));
            Ok(f.Submit(id, n)); Finish(f, 8000);
        }
        Place("generator", 0, 0); Ok(f.Claim("power"));
        for (int i = 1; i <= 3; i++) { Place("cable", i, 0); Place("cable", -i, 0); }
        Place("miner", -4, 0, "iron_ore"); Place("miner", 4, 0, "copper_ore"); Place("furnace", 0, 1);
        WaitFor("iron_ingot", 3); Ok(f.Claim("dig")); Ok(f.Claim("smelt"));
        Ok(f.Hand("plate")); Ok(f.Hand("wire")); Ok(f.Hand("motor")); Ok(f.Claim("drive"));
        Study("automation"); Ok(f.Claim("study"));
        WaitFor("iron_ingot", 6); WaitFor("copper_ingot", 3);
        Ok(f.Hand("terminal")); Ok(f.Hand("assembler"));
        Place("terminal", 0, -1); Place("assembler", 1, -1); Ok(f.Claim("network"));
        WaitFor("iron_ingot", 5); WaitFor("copper_ingot", 1);
        OrderItems("miner", 1); Ok(f.Claim("teach")); Ok(f.Claim("expand"));
        Check(f.ticks < 1200, "prolonged manual phase");
        int first = f.ticks;
        f = Load(Save(f));
        Place("generator", -1, -1);
        // Expand from two starter drills to ten. Power, material and machine recipes
        // are all satisfied by the previous construction stage.
        WaitFor("iron_ingot", 53); WaitFor("copper_ingot", 15);
        OrderItems("miner", 7);
        Ok(f.Hand("plate", 13)); Ok(f.Hand("wire", 5)); Ok(f.Hand("generator", 3)); Ok(f.Hand("furnace", 2));
        Place("generator", -2, -1); Place("generator", -3, -1); Place("generator", -4, -1);
        Place("furnace", 2, -1); Place("furnace", 3, -1);
        Place("miner", -4, 1, "gold_ore"); Place("miner", -3, 1, "quartz_ore");
        Place("miner", -2, 1, "redstone_ore"); Place("miner", -1, 1, "tin_ore");
        Place("miner", 1, 1, "nickel_ore"); Place("miner", 2, 1, "coal_ore");
        Place("miner", 3, 1, "silver_ore"); Place("miner", 4, 1, "platinum_ore");
        WaitFor("quartz", 18); WaitFor("redstone", 50); WaitFor("gold_ingot", 10);
        Ok(f.Hand("wire", 13)); Ok(f.Hand("circuit", 11)); Ok(f.Claim("silicon"));
        Study("parallel");
        OrderItems("processor", 8); Ok(f.Hand("plate", 2)); Ok(f.Hand("cpu")); Place("cpu", 0, -2); Ok(f.Claim("multitask"));
        Study("channels"); Ok(f.Hand("controller")); Place("controller", 1, -2); Ok(f.Claim("bandwidth"));
        Study("metallurgy"); OrderItems("alloy", 40); Ok(f.Claim("steel"));
        Study("storage"); OrderItems("battery", 2); Ok(f.Claim("cells")); Ok(f.Claim("expedition"));
        Study("fusion");
        Ok(f.Hand("plate", 4)); Ok(f.Hand("wire", 4)); Ok(f.Hand("pattern", 3));
        // A full recursive order with remaining circuits, batteries and motors to produce.
        OrderItems("core", 1); Ok(f.Claim("finish"));
        Check(f.Count("core") == 1 && f.orderedCores == 1 && f.NextQuest() == null, "campaign finished");
        Check(f.claimed.Count == Catalog.Quests.Count, "all campaign rewards earned");
        OrderItems("motor", 3); Study("extraction"); OrderItems("processor", 2); Study("turbo");
        string[] standard = { "automation", "parallel", "channels", "metallurgy", "extraction", "storage", "turbo", "fusion" };
        Check(f.learned.Count == standard.Length && standard.All(f.HasTech), "all standard campaign research complete");
        Console.WriteLine($"{(modern ? "Dynamic" : "Original")} campaign, idle simulation time only: first auto miner {first / 10f:F1}s, all goals {f.ticks / 10f:F1}s.");
        if (!modern) return;
        // Enable all retrofit tiers without injecting anything into the inventory.
        // The player's existing mine and batch chain pay for this expansion.
        void Ensure(string id, int n)
        {
            if (f.Count(id) >= n) return;
            var recipe = Catalog.Recipe(id);
            if (recipe.machine == "furnace") { WaitFor(id, n); return; }
            int count = n - f.Count(id), batches = (count + recipe.count - 1) / recipe.count;
            foreach (var cost in recipe.cost) Ensure(cost.id, cost.count * batches);
            if (id == "pattern") { Ok(f.Hand(id, batches)); return; }
            var p = f.Preview(id, count);
            if (p.unregistered.Count > f.Count("pattern")) Ensure("pattern", p.unregistered.Count);
            OrderItems(id, count);
        }
        void Science(string tech)
        {
            foreach (var c in Catalog.Tech(tech).cost) Ensure(c.id, c.count);
            Study(tech);
        }
        foreach (string tech in new[] { "powergrid", "wireless", "packs", "frame2", "frame3", "frame4",
            "dispatch", "preheat", "industrial3", "industrial5", "volume3", "industrial7", "volume5", "industrial9", "volume7", "volume9" })
            Science(tech);
        foreach (string id in new[] { "coal_generator", "solar_panel", "energy_cell", "flux_sender", "flux_receiver", "coprocessor", "job_memory" })
            Ensure(id, 1);
        Ensure("assembler", 8); Ensure("rack_chip", 36); Ensure("frame_hardened", 9); Ensure("augment_speed", 9);
        var host = f.At(1, 65, -1);
        Ok(f.Upgrade(host, 9, 1)); Ok(f.InstallPart(host, "augment_speed"));
        Place("coal_generator", 1, -3); Place("solar_panel", 0, -3); Place("energy_cell", 2, -3);
        Place("job_memory", 3, -3); Place("coprocessor", 4, -3); Place("flux_sender", 5, -3);
        Place("flux_receiver", 15, -3);
        int original = f.Made("motor");
        OrderItems("motor", 21);
        Check(f.Made("motor") == original + 21 && host.Stations == 9 && f.At(15, 65, -3).online, "full campaign commissioning");
        Console.WriteLine($"Volume production, all upgrade technology, 9-bay workshop and remote supply at {f.ticks / 10f:F1}s.");
    }
    static void Dispatch()
    {
        var f = Rig();
        Bad(f.AcceptCommission(0)); Bad(f.ClaimCommission()); Bad(f.DropCommission()); Bad(f.AdvanceCommissionRound());
        f.orderedCores = 1; f.learned.Add("channels"); f.learned.Add("parallel");
        Check(f.CommissionsOpen, "dispatch unlocked");
        var seen = new HashSet<string>();
        for (int i = 0; i < 4; ++i)
            for (int j = 1; j <= 4; ++j)
            {
                var c = DispatchBoard.Create(j, i);
                Check(seen.Add(c.id), "distinct commission " + c.id);
                Check(c.goals.Length <= 3 && c.returns.Length == 2 && Catalog.Item(c.icon) != null, "commission presentation");
                foreach (var g in c.goals) Check(g.count > 0 && Catalog.Item(c.MetricIcon(g.id)) != null, "valid commission goal");
            }
        // Shipment: partially load from storage, persist, abandon, reclaim, settle just once.
        Ok(f.AcceptCommission(0)); Bad(f.AcceptCommission(1));
        f.Add("miner", 3); int cables = f.Count("cable");
        Ok(f.ShipCommission()); Bad(f.ShipCommission());
        Check(f.CommissionProgress("miner") == 3 && f.Count("miner") == 0 && f.Count("cable") == 0, "shipment escrow");
        f = Load(Save(f)); Ok(f.DropCommission()); Bad(f.DropCommission());
        Check(f.Count("miner") == 3 && f.Count("cable") == cables, "shipment full refund");
        foreach (var g in f.Offer(0).goals) f.Add(g.id, g.count - f.Count(g.id));
        Ok(f.AcceptCommission(0)); Ok(f.ShipCommission()); Check(f.commissions.ready, "shipment filled");
        Ok(f.ClaimCommission()); Bad(f.ClaimCommission()); Bad(f.AcceptCommission(0));
        Check(f.Count("miner") == 0 && f.Count("alloy") == 6 && f.commissions.points == 60, "shipment spent and paid");
        // Timed production: hand crafting, existing inventory and paused real time cannot complete it.
        Ok(f.AcceptCommission(1)); f.Add("iron_ingot", 100); f.Add("copper_ingot", 100);
        Ok(f.Hand("plate", 40)); Ok(f.Hand("wire", 40));
        Check(f.CommissionProgress("wire") == 0 && f.CommissionProgress("plate") == 0, "manual production excluded");
        Run(f, 899); f = Load(Save(f)); Check(f.commissions.elapsed == 899 && !f.commissions.failed, "timed persistence");
        f.Tick(); Check(f.commissions.failed, "deadline");
        Bad(f.ClaimCommission()); Ok(f.DropCommission()); Ok(f.AcceptCommission(1));
        Ok(f.Submit("plate", 40)); Ok(f.Submit("wire", 80)); Finish(f);
        Check(f.commissions.ready && !f.commissions.failed, "deadline met");
        Run(f, 1000); Check(f.commissions.ready && !f.commissions.failed, "reward survives timeout");
        Ok(f.ClaimCommission());
        // Only final outputs of newly accepted orders count. The same item can be an intermediate.
        f.Add("pattern", 3); f.Add("circuit", 30); f.Add("gold_ingot", 15); f.Add("redstone", 30);
        f.Add("quartz", 10); f.Add("silver_ingot", 6); f.Add("tin_ingot", 6);
        Ok(f.Register(f.Preview("cpu", 3))); Ok(f.Register(f.Preview("controller", 2)));
        Ok(f.Submit("processor", 1)); Ok(f.AcceptCommission(2)); Finish(f);
        Check(f.CommissionProgress("processor") == 0, "preexisting job excluded");
        Ok(f.Submit("cpu", 3)); Finish(f);
        Check(f.CommissionProgress("cpu") == 3 && f.CommissionProgress("processor") == 0, "intermediate excluded");
        Ok(f.Submit("controller", 2)); Ok(f.Submit("processor", 6)); Finish(f);
        Check(f.commissions.ready, "fabrication delivered");
        Ok(f.ClaimCommission());
        // Single-network challenge: supply and load must hold continuously across reloads.
        Ok(f.AcceptCommission(3)); Bad(f.AdvanceCommissionRound());
        f.Add("generator", 1); f.Add("cpu", 1);
        using (f.Batch())
        {
            using (f.Batch())
            {
                Ok(f.Place("controller", -1, 64, 0, 0, ""));
                Ok(f.Place("generator", -2, 64, 0, 0, ""));
            }
            for (int i = 0; i < 4; ++i) Ok(f.Place("cpu", -3-i, 64, 0, 0, ""));
        }
        Check(f.channels == 6 && f.cpus == 5, "deferred topology commit");
        Run(f, 150); Check(f.commissions.hold == 150, "single grid hold");
        Ok(f.Toggle(f.At(-2, 64, 0)));
        Run(f, 90); Check(f.commissions.hold == 0 && !f.commissions.ready, "insufficient grid breaks streak");
        Ok(f.Toggle(f.At(-2, 64, 0))); Run(f, 160); f = Load(Save(f));
        Run(f, 39); Check(f.commissions.hold == 199 && !f.commissions.ready, "grid save continuity");
        f.Tick(); Check(f.commissions.ready, "full hold duration");
        Ok(f.ClaimCommission());
        Check(f.commissions.wins == 4 && f.commissions.points == 360 && f.commissions.earned == 360, "all-four bonus");
        int before = f.Count("pattern"); Ok(f.ExchangeCredits(0));
        Check(f.Count("pattern") == before + 12 && f.commissions.points == 325 && f.commissions.earned == 360, "points deducted once");
        Ok(f.ExchangeCredits(5)); Ok(f.ExchangeCredits(5)); Bad(f.ExchangeCredits(5)); Bad(f.ExchangeCredits(-1));
        Ok(f.AdvanceCommissionRound()); Check(f.commissions.round == 2 && f.commissions.points == 45 && f.commissions.done.Count == 0,
            "clear round while keeping credits");
        Ok(f.AcceptCommission(0)); Check(f.CurrentCommission.id == "c0-1", "next supply contract");
    }
    static void Scale() => Scale(false);
    static void ModernScale() => Scale(true);
    static void Scale(bool modern)
    {
        foreach (int n in new[] { 100, 1000, 5000 })
        {
            var f = New(true);
            f.modern = modern;
            using (f.Batch())
                for (int i = 0; i < n; ++i)
                    Ok(f.Place(i % 10 == 0 ? "generator" : "miner", i % 100, 65, i / 100, 0, "iron_ore"));
            Check(f.At(n % 100 == 0 ? 99 : n % 100 - 1, 65, (n - 1) / 100).online, "large topology connected");
            Run(f, 50);
            int before = f.Made("iron_ore");
            var timer = Stopwatch.StartNew();
            const int length = 300;
            Run(f, length);
            timer.Stop();
            Check(f.Made("iron_ore") - before == 12 * 2 * n * 9 / 10, "large factory material conservation");
            Console.WriteLine($"Simulation only, .NET runtime, {n} machines: {timer.Elapsed.TotalMilliseconds / length:F3} ms/tick.");
        }
    }
    static void Rotation()
    {
        // A large creative factory verifies every rotating dispatch can actually settle.
        var f = New(true);
        int x = 0;
        Machine AddDevice(string id)
        {
            Ok(f.Place(id, x, 65, 0, 0, "iron_ore"));
            return f.At(x++, 65, 0);
        }
        var assemblers = new List<Machine>(); var furnaces = new List<Machine>();
        using (f.Batch())
        {
            for (int i = 0; i < 10; i++) AddDevice("generator");
            AddDevice("terminal");
            for (int i = 0; i < 5; i++) AddDevice("controller");
            for (int i = 0; i < 7; i++) AddDevice("cpu");
            for (int i = 0; i < 16; i++) AddDevice("miner");
            for (int i = 0; i < 10; i++)
            {
                var a = AddDevice("assembler"); var s = AddDevice("furnace");
                assemblers.Add(a); furnaces.Add(s); Ok(f.SetRecipe(s, ""));
                foreach (var recipe in Catalog.Recipes.Where(r => r.machine == "assembler" || r.machine == "furnace"))
                    Ok(f.TogglePattern(recipe.machine == "assembler" ? a : s, recipe.id));
            }
        }
        Ok(f.Submit("core", 1)); Finish(f);
        Check(f.CommissionsOpen, "real order unlocks board");
        var seen = new HashSet<string>();
        for (int round = 1; round <= 4; round++)
        {
            for (int slot = 0; slot < 4; slot++)
            {
                var c = f.Offer(slot); seen.Add(c.id);
                Ok(f.AcceptCommission(slot));
                switch (c.kind)
                {
                    case CommissionKind.Shipment: Ok(f.ShipCommission()); break;
                    case CommissionKind.Throughput:
                        for (int i = 0; i < c.goals.Length; i++)
                        {
                            var recipe = Catalog.Recipe(c.goals[i].id);
                            Ok(f.SetRecipe(recipe.machine == "assembler" ? assemblers[i] : furnaces[i], recipe.id));
                        }
                        Run(f, c.seconds * 10);
                        foreach (var m in assemblers.Concat(furnaces)) Ok(f.SetRecipe(m, ""));
                        break;
                    case CommissionKind.Fabrication:
                        foreach (var g in c.goals) Ok(f.Submit(g.id, g.count));
                        Finish(f, 3000); break;
                    case CommissionKind.Grid: Run(f, c.seconds * 10); break;
                }
                Check(f.commissions.ready, "contract completion: " + c.id);
                Ok(f.ClaimCommission());
            }
            Ok(f.AdvanceCommissionRound());
        }
        Check(seen.Count == 16 && f.commissions.wins == 16 && f.commissions.round == 5, "entire dispatch rotation");
    }
    static void Conservation() => Conservation(false);
    static void ModernConservation() => Conservation(true);
    static void Conservation(bool modern)
    {
        // Materials are measured in iron ore and half-copper-ore equivalents. Count public
        // storage, private order holdings and ingredients present in unfinished machines.
        static (int iron, int copper) Weigh(Factory f)
        {
            int iron = 0, copper = 0;
            void AddPart(string id, int n)
            {
                switch (id)
                {
                    case "iron_ore": case "iron_ingot": case "plate": iron += n; break;
                    case "copper_ore": case "copper_ingot": copper += 2 * n; break;
                    case "wire": copper += n; break;
                    case "motor": iron += n; copper += 2 * n; break;
                    case "miner": iron += 5 * n; copper += 2 * n; break;
                }
            }
            foreach (var s in f.stock) AddPart(s.id, s.count);
            foreach (var o in f.orders) foreach (var s in o.held) AddPart(s.id, s.count);
            foreach (var m in f.machines)
                for (int i = 0; i < m.Stations; ++i)
                    if (m.BayProduct(i) != "") foreach (var s in Catalog.Recipe(m.BayProduct(i)).cost) AddPart(s.id, s.count);
            return (iron, copper);
        }
        var f = Rig(); Stock(f, 100); f.learned.Add("parallel"); f.Add("cpu", 1);
        if (modern)
        {
            f.modern = true;
            f.learned.AddRange(new[] { "industrial3", "industrial5", "industrial7", "industrial9", "preheat" });
            f.Add("furnace", 8); f.Add("assembler", 8); f.Add("rack_chip", 270);
            Ok(f.Upgrade(f.At(1, 65, 0), 9, 0)); Ok(f.Upgrade(f.At(1, 67, 0), 9, 0));
        }
        Ok(f.Place("cpu", -1, 64, 0, 0, ""));
        var expected = Weigh(f);
        var rng = new Random(91371);
        string[] ids = { "miner", "motor", "plate", "iron_ingot", "wire", "copper_ingot" };
        for (int i = 0; i < 160; ++i)
        {
            var a = rng.Next(modern ? 13 : 10);
            if (a <= 4 && f.orders.Count < 8) f.Submit(ids[rng.Next(ids.Length)], rng.Next(1, 4));
            else if (a <= 6 && f.orders.Count > 0) Ok(f.Cancel(f.orders[rng.Next(f.orders.Count)].number));
            else if (a == 7) Ok(f.Toggle(f.At(-1, 64, 0)));
            else if (a == 8) Ok(f.Toggle(f.At(1, 66, 0)));
            else if (a == 10 || a == 11) Ok(f.Upgrade(f.At(1, a == 10 ? 65 : 67, 0), Factory.Sizes[rng.Next(5)], 0));
            else if (a == 12) Ok(f.SetPowerPriority(f.At(1, 65, 0), rng.Next(-1, 3)));
            else f = Load(Save(f));
            Run(f, rng.Next(1, 37));
            Check(expected == Weigh(f), "material lost on randomized interruption " + i);
        }
        if (!f.At(1, 66, 0).enabled) Ok(f.Toggle(f.At(1, 66, 0)));
        Finish(f, 20000); Check(expected == Weigh(f), "end balance");
    }
    static void DeepMines()
    {
        Factory f=New();
        Bad(f.ClaimSurvey());
        int offset=0;
        foreach(var ore in Catalog.Items.Where(t=>Catalog.IsOre(t.id))){
            int x=offset++*3;
            f.Add("generator",1); f.Add("miner",1);
            Ok(f.Place("generator",x,25,0,0,""));
            Ok(f.Place("miner",x+1,25,0,0,ore.id));
            f.At(x+1,25,0).deepSeam=true;
        }
        Run(f,25);Check(f.DeepMade("iron_ore")==2,"rich production");
        f.learned.Add("extraction");
        Run(f,25);Check(f.DeepMade("iron_ore")==5,"drill upgrade applied once");
        f=Load(Save(f));Run(f,25*20);
        Check(f.DeepMade("iron_ore")==65&&f.SurveyCount==offset&&offset>=10,"survey persistence");
        Ok(f.ClaimSurvey());Ok(f.ClaimSurvey());
        f=Load(Save(f));Ok(f.ClaimSurvey());Bad(f.ClaimSurvey());
        Check(f.Count("platinum_ingot")==12&&f.surveyTier==3,"survey prizes");
        Check(New().SurveyCount==0,"survey isolated from other worlds");
    }
    public static void Main()
    {
        var watch = Stopwatch.StartNew();
        foreach (Action t in new Action[]{Catalogue, WorldAndPower, Workshop, Orders, Disconnects, SaveResume, Parallel, Creative, StockLimits, LostCpu, Campaign, Dispatch, Rotation, Conservation, DeepMines, Scale,
            Retrofit, IndependentStations, WarmLine, Scheduling, StockRules, Wireless, PowerPriorities, FuelAndBatteries, Startup,
            ModernCampaign, ModernConservation, ModernScale, EqualThroughput, RecursiveIndustry, ProviderChoice, DispatchBlackout,
            LegacySave, RefundSafety, BusyGridFallback, EnergyStress, RadioPriorities})
        {
            t(); Console.WriteLine("PASS  " + t.Method.Name);
        }
        Console.WriteLine($"PASS  {checks} checks in {watch.ElapsedMilliseconds} ms");
    }
}
