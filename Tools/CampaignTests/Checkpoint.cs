using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FullPower;

internal sealed partial class Campaign
{
    // Replay only quiescent input windows. The live run still advances exactly as
    // before. No source references, world objects or runtime dictionaries survive.
    sealed class Checkpoint
    {
        public int seed;
        public Factory factory;
        public List<BlockEdit> edits;
    }
    readonly HashSet<string> replayed = new HashSet<string>();
    static readonly JsonSerializerOptions Json = Fields();
    static JsonSerializerOptions Fields()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(type =>
        {
            for (int i = type.Properties.Count - 1; i >= 0; --i)
                if (!(type.Properties[i].AttributeProvider is FieldInfo field) || field.IsDefined(typeof(NonSerializedAttribute)))
                    type.Properties.RemoveAt(i);
        });
        return new JsonSerializerOptions { IncludeFields = true, TypeInfoResolver = resolver };
    }
    Checkpoint Shadow(string activity)
    {
        if (continuous || replayed.Contains(activity)) return null;
        switch (activity)
        {
            case "加工/core": case "加工/advanced_circuit": case "加工/rocket": case "加工/star_frame":
            case "航程/部署遥测卫星": case "航程/组装恒星环": case "研究/precision_survey":
                break;
            default: return null;
        }
        replayed.Add(activity);
        return RestoreCheckpoint(out _);
    }
    Checkpoint RestoreCheckpoint(out VoxelTerrain terrain)
    {
        var checkpoint = new Checkpoint { seed = seed, factory = f, edits = edits };
        var copy = JsonSerializer.Deserialize<Checkpoint>(JsonSerializer.SerializeToUtf8Bytes(checkpoint, Json), Json);
        copy.factory.AfterLoad();
        terrain = new VoxelTerrain(copy.seed, copy.edits, copy.factory);
        return copy;
    }
    void Compare(Checkpoint copy, string activity)
    {
        if (copy == null) return;
        var a = JsonSerializer.SerializeToUtf8Bytes(f, Json);
        var b = JsonSerializer.SerializeToUtf8Bytes(copy.factory, Json);
        if (a.SequenceEqual(b)) return;
        int at = 0;
        while (at < a.Length && at < b.Length && a[at] == b[at]) at++;
        int position = Math.Max(0, at - 120);
        string Around(byte[] data) => Encoding.UTF8.GetString(data, position, Math.Min(data.Length - position, 210));
        throw new InvalidOperationException($"世界读档后模拟不一致 {activity} 字节 {at}。原状态 {Around(a)}。读档 {Around(b)}");
    }
}
