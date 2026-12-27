using Path = System.IO.Path;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Norvinsk.Harvest;

// One independent roll per spawned static container, in parts per million.
// The optional file is beside the mod DLL. No writes to SPT configs or loot tables.
internal sealed record GoldenRates
{
    public bool Enabled { get; init; } = true;
    public int RationCratePpm { get; init; } = 250;
    public int TechnicalCratePpm { get; init; } = 150;
    public int ToolboxPpm { get; init; } = 100;
    public int DuffleBagPpm { get; init; } = 25;
    internal const int Scale = 1_000_000;

    internal static GoldenRates Read(string path)
    {
        if (!File.Exists(path)) return new();
        var rates = JsonSerializer.Deserialize<GoldenRates>(File.ReadAllText(path), new JsonSerializerOptions
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false
        }) ?? throw new JsonException("Missing G-02 rates");
        if (rates.RationCratePpm is < 0 or > Scale || rates.TechnicalCratePpm is < 0 or > Scale ||
            rates.ToolboxPpm is < 0 or > Scale || rates.DuffleBagPpm is < 0 or > Scale)
            throw new JsonException("G-02 rates must be integers from 0 to 1000000 ppm");
        return rates;
    }
}

[Injectable(typePriority: OnLoadOrder.Preload + 86)]
public sealed class GoldenLoot(TemplateTable templates, InventoryHelper inventory, ISptLogger<GoldenLoot> log) : IOnLoad
{
    private static readonly MongoId Gold = Produce.Gold;
    private readonly Dictionary<MongoId, int> chances = [];
    private int warned;

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var folder = Path.GetDirectoryName(typeof(GoldenLoot).Assembly.Location)!;
            var rates = GoldenRates.Read(Path.Combine(folder, "G02-loot.json"));
            if (!rates.Enabled)
            {
                log.Info("[Norvinsk Greenhouse] G-02 static loot disabled");
                return Task.CompletedTask;
            }
            if (templates.Items.GetValueOrDefault(Gold)?.Properties is not { Width: 1, Height: 1 })
                throw new InvalidDataException("Expected a registered 1x1 G-02 packet");

            chances["5d6fd13186f77424ad2a8c69"] = rates.RationCratePpm;
            chances["5d6fd45b86f774317075ed43"] = rates.TechnicalCratePpm;
            chances["5909d50c86f774659e6aaebe"] = rates.ToolboxPpm;
            chances["578f87a3245977356274f2cb"] = rates.DuffleBagPpm;
            GoldenLootPatch.Apply = Populate;
            new GoldenLootPatch().Enable();
            log.Debug($"[Norvinsk Greenhouse] G-02 static loot ppm: ration={rates.RationCratePpm}, " +
                     $"technical={rates.TechnicalCratePpm}, toolbox={rates.ToolboxPpm}, duffle={rates.DuffleBagPpm}");
        }
        catch (Exception e)
        {
            log.Warning("[Norvinsk Greenhouse] G-02 static loot disabled: " + e.Message);
        }
        return Task.CompletedTask;
    }

    // SPT has already selected the map's containers and finished filling them.
    // Only replace a winning spawn in this raid's result, never the source data.
    private void Populate(string location, List<SpawnpointTemplate> spawns)
    {
        for (int i = 0; i < spawns.Count; i++)
        {
            try
            {
                var spawn = spawns[i];
                if (spawn is not { IsContainer: true } || spawn.Items?.FirstOrDefault() is not { } root ||
                    !chances.TryGetValue(root.Template, out int ppm) || ppm == 0 ||
                    RandomNumberGenerator.GetInt32(GoldenRates.Scale) >= ppm) continue;
                if (WithPacket(spawn, root) is not { } filled) continue;
                spawns[i] = filled;
            }
            catch (Exception e)
            {
                if (Interlocked.Exchange(ref warned, 1) == 0)
                    log.Warning("[Norvinsk Greenhouse] Skipped G-02 container: " + e.Message);
            }
        }
    }

    private SpawnpointTemplate? WithPacket(SpawnpointTemplate spawn, SptLootItem root)
    {
        if (root.Id.IsEmpty || root.Id.ToString() != spawn.Root || !string.IsNullOrEmpty(root.ParentId)) return null;
        var grid = templates.Items.GetValueOrDefault(root.Template)?.Properties?.Grids?.FirstOrDefault()?.Properties;
        if (grid?.CellsH is not int width || grid.CellsV is not int height || width <= 0 || height <= 0) return null;

        var items = spawn.Items.ToArray();
        // GetContainerMap can skip malformed children. Do not place anything in an ambiguous grid.
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
            if (item.Id.IsEmpty || !ids.Add(item.Id.ToString()) || item.Template == Gold ||
                !templates.Items.ContainsKey(item.Template)) return null;
        foreach (var item in items)
        {
            if (item.Id == root.Id) continue;
            if (string.IsNullOrEmpty(item.ParentId) || !ids.Contains(item.ParentId)) return null;
            if (item.ParentId == spawn.Root && (item.SlotId != "main" ||
                item.Location?.Value is not ItemLocation { X: >= 0, Y: >= 0 } pos ||
                pos.X >= width || pos.Y >= height)) return null;
        }

        var map = inventory.GetContainerMap(width, height, items, root.Id);
        var slot = map.FindSlotForItem(1, 1);
        if (slot.Success != true || slot.X is not int x || slot.Y is not int y || map[y, x] != 0) return null;
        var packet = new SptLootItem
        {
            Id = new MongoId(), Template = Gold, ParentId = spawn.Root, SlotId = "main",
            Location = new ItemLocationOrIndex(new ItemLocation { X = x, Y = y, R = ItemRotation.Horizontal }),
            Upd = new() { StackObjectsCount = 1 }
        };
        return spawn with { Items = [..items, packet] };
    }
}

// The map-only generator excludes loose loot, player inventories, bots and airdrops.
internal sealed class GoldenLootPatch : AbstractPatch
{
    internal static Action<string, List<SpawnpointTemplate>> Apply = null!;
    protected override MethodBase GetTargetMethod() =>
        typeof(LocationLootGenerator).GetMethod(nameof(LocationLootGenerator.GenerateStaticContainers))!;

    [PatchPostfix]
    internal static void After(string __0, List<SpawnpointTemplate> __result, bool __runOriginal)
    {
        if (__runOriginal && __result is { Count: > 0 }) Apply(__0, __result);
    }
}

