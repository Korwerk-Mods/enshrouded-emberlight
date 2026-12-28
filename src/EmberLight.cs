using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kiln;

namespace Korwerk.EmberLight;

public sealed partial class EmberLight : Mod
{
    // Prop_Decoration_Comfort_T4_IlluminationFloor im Spielkatalog von Build 27410447.
    internal static readonly ItemId Lantern = new(0x61397fef);
    private static readonly Dictionary<ItemId, (string Status, int Radius)> Lamps = new()
    {
        [Lantern] = ("lantern-light", 4),
        [Crafted("workshop-lantern")] = ("lantern-light", 4),
        [Crafted("mine-lantern")] = ("mine-lantern-light", 7),
        [Crafted("crystal-lantern")] = ("crystal-lantern-light", 10)
    };

    private static ItemId Crafted(string name) =>
        new(BlockIds.Fnv(BlockIds.Derive("korwerk-emberlight", "item", name)));

    internal static (string Status, int Radius) LightOf(ItemId item) => Lamps.GetValueOrDefault(item);

    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(15);
    private readonly Dictionary<EntityId, Task> pending = [];
    private readonly bool dry = Environment.GetEnvironmentVariable("EMBERLIGHT_DRY_RUN") == "1";
    private PlayerStorage slot = null!;
    private readonly Dictionary<ItemId, uint> lights = [];
    private uint lastCheck;

    internal static PlayerStorage? RegisterSlot() => PlayerStorage.Available
        ? Items.RegisterPlayerStorage("lantern", 1, StorageFilter.Items(Lamps.Keys.ToArray()), StorageDeath.Keep)
        : null;

    public override void OnLoad()
    {
        RegisterBackpack();
        if (RegisterSlot() is not { } registered)
        {
            Log.Info($"Kein lokales Laternenfach: {Capabilities.Why(PlayerStorage.Capability)}");
            return;
        }
        foreach (var (item, lamp) in Lamps)
            lights[item] = Blocks.Find(lamp.Status)?.Id ?? throw new InvalidOperationException($"Lichtdefinition {lamp.Status} fehlt.");
        slot = registered;
        Events.On<ItemTossEvent>(e =>
        {
            if (Protect(e.How, new ItemId(e.ItemId))) e.Cancel();
        });
        Context.Tick.Post += Check;
        Events.On<PlayerLeftEvent>(e => pending.Remove(e.Player.Entity));
        Events.On<ServerStoppingEvent>(_ => pending.Clear());
        Log.Info(dry ? "Licht im Trockenlauf" : "Laternenfach bereit");
    }

    private static bool Restored(PlayerStorageStatus status) =>
        status.Restored && (status.Source == PlayerStorageSource.New || status.Paired) &&
        status.Parked == 0 && status.Quarantined == 0;

    internal static InventorySlot? Cell(PlayerStorage storage, EntityId player) =>
        storage.Read(player) is { Initialized: true } bag ? bag.Slots.FirstOrDefault() : null;

    internal static bool Equipped(PlayerStorageStatus status, InventorySlot? item) =>
        Restored(status) && status.Stacks == 1 && item is { Count: 1 } && Lamps.ContainsKey(item.Item);

    internal enum Change { None, Start, Renew, Stop }

    internal static Change Decide(uint desired, bool ready, bool dead, (uint Id, TimeSpan Remaining)? active)
    {
        if (desired == 0 || !ready || dead)
            return active is null ? Change.None : Change.Stop;
        if (active is not { } current) return Change.Start;
        // Beim Stufenwechsel zuerst das alte Licht entfernen. Der nächste Durchlauf prüft das Fach erneut.
        if (current.Id != desired) return Change.Stop;
        return current.Remaining <= TimeSpan.FromSeconds(5) ? Change.Renew : Change.None;
    }

    private void Check(in TickInfo tick)
    {
        if (tick.Clock - lastCheck < (dry ? 300 : 15) || !PlayerStorage.Available || !Players.Available ||
            !Capabilities.Is("kiln.characters") || !Capabilities.Is("abilities.buffs") ||
            !Capabilities.Is("abilities.buff_list")) return;
        lastCheck = tick.Clock;
        foreach (var player in Players.All)
        {
            var id = player.Entity;
            if (!player.InGame || id.IsNone) continue;
            if (pending.TryGetValue(id, out var previous) && !previous.IsCompleted) continue;

            var cell = Cell(slot, id);
            uint desired = Equipped(slot.Status(id), cell) ? lights[cell!.Item] : 0;
            var grant = Abilities.GrantsOf(id).FirstOrDefault(g =>
                g.Active && g.Owner?.Id == Context.Info.Id && lights.ContainsValue(g.BuffId));
            var change = Decide(desired, player.IsInGameplayKnown && player.IsInGameplay, player.IsDead,
                grant == null ? null : (grant.BuffId, grant.Remaining));
            if (change == Change.None) continue;
            if (dry)
            {
                Log.Info($"Trockenlauf {id}: {change}");
                continue;
            }

            pending[id] = Apply(id, change, desired, grant);
        }
    }

    private async Task Apply(EntityId id, Change change, uint desired, BuffGrant? grant)
    {
        try
        {
            if (change == Change.Start)
                await Abilities.GrantBuffWith(id, desired, Duration, new GrantOptions { EndAtRejoin = true });
            else if (change == Change.Renew)
                await grant!.Renew(Duration);
            else if (await grant!.Remove() is { Ok: false } result)
                Log.Warn($"Licht für {id} nicht entfernt: {result.Reason}");
        }
        catch (Exception error)
        {
            Log.Warn($"Licht für {id} fehlgeschlagen: {error.Message}");
        }
    }
}
