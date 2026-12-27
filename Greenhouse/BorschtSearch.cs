using System.Text.Json;
using Comfort.Common;
using CommonAssets.Scripts.Cutscenes;
using EFT;
using EFT.HealthSystem;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;

namespace GreenhouseLab;

// InventoryScreen receives the opened world container before it builds the loot
// grid. Manual searches can also arrive via PlayerSearchController. Both paths
// share a single visit per world item ID, even on a miss or an empty search.
internal static class BorschtSearch {
    private const string Soup = "676900000000000000000107";
    private const string Group = "Buffs_food_norvinsk_borscht_" + Soup;
    private static readonly HashSet<string> Seen = new(StringComparer.Ordinal);
    private static (nint Address, int Id) raid;
    private static bool allowGold, warned;

    internal static void Install() {
        allowGold = ToolboxEnabled(BepInEx.Paths.GameRootPath);
        var patcher = new Harmony(Plugin.Id + ".borscht");
        Hook(typeof(InventoryScreen), nameof(InventoryScreen.Show),
             typeof(InventoryScreen.InventoryScreenController), nameof(Open));
        Hook(typeof(PlayerSearchController), nameof(PlayerSearchController.SearchContents),
             typeof(SearchableItem), nameof(Search));

        void Hook(Type type, string method, Type argument, string prefix) {
            try {
                var target = AccessTools.DeclaredMethod(type, method, [argument]);
                if (target == null) throw new MissingMethodException(type.Name, method);
                patcher.Patch(target, prefix: new HarmonyMethod(typeof(BorschtSearch), prefix));
            } catch (Exception ex) { Warn(ex); }
        }
    }

    // Keep the optional packet out of toolboxes if the local server disabled
    // that source. Missing server settings use the same defaults as GoldenLoot.
    internal static bool ToolboxEnabled(string root) {
        try {
            var folder = Path.Combine(root, "SPT_Runtime", "user", "mods", "Norvinsk-Harvest");
            if (!File.Exists(Path.Combine(folder, "Norvinsk.Harvest.dll"))) return false;
            var path = Path.Combine(folder, "G02-loot.json");
            if (!File.Exists(path)) return true;
            // GoldenRates.Read rejects the entire configuration on any bad
            // field, including unrelated sources and duplicate keys.
            using var config = JsonDocument.Parse(File.ReadAllText(path),
                new JsonDocumentOptions { AllowDuplicateProperties = false });
            bool enabled = true, toolbox = true;
            foreach (var prop in config.RootElement.EnumerateObject()) {
                if (prop.Name == "Enabled") {
                    enabled = prop.Value.GetBoolean();
                    continue;
                }
                if (prop.Name is not ("RationCratePpm" or "TechnicalCratePpm" or "ToolboxPpm" or "DuffleBagPpm") ||
                    !prop.Value.TryGetInt32(out int ppm) || ppm is < 0 or > 1_000_000) return false;
                if (prop.Name == "ToolboxPpm") toolbox = ppm > 0;
            }
            return enabled && toolbox;
        } catch { return false; }
    }

    private static void Open(InventoryScreen.InventoryScreenController __0) {
        try {
            if (__0 != null && __0.InRaid && __0.LootItem != null)
                Visit(__0.InventoryController, __0.LootItem);
        } catch (Exception ex) { Warn(ex); }
    }

    private static void Search(PlayerSearchController __instance, SearchableItem __0) {
        try {
            if (__0 != null && __instance != null) Visit(__instance._inventoryController, __0);
        } catch (Exception ex) { Warn(ex); }
    }

    private static void Visit(InventoryController inventory, CompoundItem target) {
        if (inventory == null || target == null || !Singleton<GameWorld>.Instantiated) return;
        var box = target.TryCast<LootContainer>();
        if (box == null || string.IsNullOrEmpty(box.Id)) return;
        var pool = LuckyPools.For(box.StringTemplateId);
        if (pool.Length == 0) return;
        var world = Singleton<GameWorld>.Instance;
        if (world == null || world.TryCast<global::ClientLocalGameWorld>() == null ||
            world.TryCast<global::HideoutGameWorld>() != null ||
            world.TryCast<global::NarrateGameWorld>() != null) return;
        var player = world.MainPlayer;
        if (player == null || player.IsAI || !player.IsYourPlayer || player.GameWorld != world ||
            player.TryCast<HideoutPlayer>() != null || player.InventoryController?.Pointer != inventory.Pointer) return;
        var owner = box.Owner?.TryCast<ItemController>();
        if (owner == null || owner.RootItem?.Pointer != box.Pointer || owner.Pointer == inventory.Pointer) return;
        var current = (world.Pointer, world.GetInstanceID());
        if (current != raid) {
            Seen.Clear();
            raid = current;
        }
        // Mark first, including searches before lunch. Never reroll on a
        // cancelled search, a full container, a second bowl or a UI refresh.
        if (!Seen.Add(box.Id) || !HasEffect(player) || Random.Shared.Next(5) != 0) return;
        if (!Singleton<ItemFactory>.Instantiated || box.Grids is not { Length: 1 } grids) return;
        // Some mods reuse a stock container template for a private stash.
        // A normal static owner may have no scene transform during the UI handoff.
        if (world.ItemOwners != null && world.ItemOwners.TryGetValue(box.Owner, out var data) &&
            data?.Transform != null) {
            var sceneBox = data.Transform.GetComponentInParent<LootableContainer>();
            if (sceneBox != null && (sceneBox.TryCast<PrivateLootableContainer>() != null ||
                sceneBox.ItemOwner?.Pointer != owner.Pointer)) return;
        }
        var grid = grids[0];
        if (grid == null || grid.ParentItem?.Pointer != box.Pointer ||
            grid.FindFreeSpaceInGrid(1, 1, ItemRotation.Horizontal) == null) return;
        var factory = Singleton<ItemFactory>.Instance;
        if (factory == null) return;
        var template = Choose(pool, grid, factory);
        if (template == null) return;
        var reward = factory.CreateItem(MongoID.Generate().ToString(), template, null);
        if (reward == null || reward.StringTemplateId != template || reward.QuestItem ||
            reward.CurrentAddress != null || reward.StackObjectsCount != 1 || !reward.CanBePickedUp) return;
        reward.SpawnedInSession = true;
        var address = grid.FindLocationForItem(reward);
        if (address == null || address.Grid?.Pointer != grid.Pointer || address.LocationInGrid == null ||
            !ItemManipulator.Add(reward, address, owner, true, false).Succeeded) return;
        // One native add on the box's own controller. No direct stash writes,
        // second placement on failure, or changes to the original contents.
        owner.AddAndRaiseEvents(reward, address);
        if (!grid.Contains(reward) || reward.CurrentAddress?.TryCast<GridItemAddress>()?.Grid?.Pointer != grid.Pointer)
            Warn(new InvalidOperationException("Container did not accept the item."));
    }

    private static bool HasEffect(Player player) {
        var health = player.HealthController?.TryCast<ActiveHealthController>();
        if (health == null || !health.IsAlive) return false;
        var effects = health.Effects;
        if (effects == null) return false;
        for (int i = 0; i < effects.Count; ++i) {
            var stim = effects[i]?.TryCast<ActiveHealthController.Stimulator>();
            if (stim == null || !stim.Active || stim.Residual || stim.ForceRemoved ||
                stim.State != EEffectState.Started || stim._store?.BuffsName != Group ||
                stim.ItemTemplateId != Soup) continue;
            var active = stim.ActiveBuffs;
            if (active == null) continue;
            for (int j = 0; j < active.Length; ++j)
                if (active[j]?.Active == true) return true;
        }
        return false;
    }

    // A standard toolbox reserves the last slot for a packet. Never promote
    // that slot when only one cell is free, or add a second packet to the box.
    private static string Choose(string[] pool, Grid grid, ItemFactory factory) {
        int normal = pool.Length;
        bool packet = pool[^1] == LuckyPools.Gold;
        if (packet) {
            --normal;
            if (allowGold && Random.Shared.Next(pool.Length) == normal && !ContainsPacket(grid))
                return LuckyPools.Gold;
        }
        bool pairs = grid.FindFreeSpaceInGrid(2, 1, ItemRotation.Horizontal) != null ||
                     grid.FindFreeSpaceInGrid(1, 2, ItemRotation.Horizontal) != null;
        // Each table entry is one weight. Sample only existing, usable sizes
        // before constructing the single reward, including on a nearly full grid.
        string selected = null;
        int eligible = 0;
        var items = factory.ItemTemplates;
        for (int i = 0; i < normal; ++i) {
            if (!items.TryGetValue((MongoID)pool[i], out var data) || data == null ||
                data.QuestItem || data.Unlootable || data.Width is < 1 or > 2 ||
                data.Height is < 1 or > 2 || data.Width * data.Height > (pairs ? 2 : 1)) continue;
            if (Random.Shared.Next(++eligible) == 0) selected = pool[i];
        }
        return selected;
    }

    private static bool ContainsPacket(Grid grid) {
        var items = grid.ContainedItems?.ItemsKeyList;
        if (items == null) return true;
        for (int i = 0; i < items.Count; ++i)
            if (items[i]?.StringTemplateId == LuckyPools.Gold) return true;
        return false;
    }

    private static void Warn(Exception error) {
        if (warned) return;
        warned = true;
        Plugin.Journal.LogWarning("Container interaction unavailable: " + error.GetBaseException().Message);
    }
}
