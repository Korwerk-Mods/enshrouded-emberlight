using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kiln;
using Kiln.TestKit;
using Xunit;
using static Korwerk.EmberLight.EmberLight;

namespace Korwerk.EmberLight;

public class EmberLightTests
{
    private static readonly PlayerStorageStatus Ready = new(PlayerStorageState.Ready, true, PlayerStorageSource.Server, 1, 0, 0, 1);
    private static readonly InventorySlot Lamp = new(default, new ItemId(0x61397fef), 1, default,
        0, null, default, 0, false, false, false, 0);

    [Fact]
    public void OnlyOneVerifiedLanternLightsUp()
    {
        Assert.True(Equipped(Ready, Lamp));
        Assert.True(Equipped(Ready with { Source = PlayerStorageSource.New, Paired = false }, Lamp));
        Assert.False(Equipped(Ready, null));
        Assert.False(Equipped(Ready, Lamp with { Item = new ItemId(0xd2d07f0b) }));
        Assert.False(Equipped(Ready, Lamp with { Count = 2 }));
        Assert.False(Equipped(Ready with { State = PlayerStorageState.Waiting }, Lamp));
        Assert.False(Equipped(Ready with { Paired = false }, Lamp));
        Assert.False(Equipped(Ready with { Stacks = 0 }, Lamp));
        Assert.False(Equipped(Ready with { Quarantined = 1 }, Lamp));
        Assert.False(Equipped(Ready with { Parked = 1 }, Lamp));
    }

    [Fact]
    public void SwitchesOnlyWhenNeeded()
    {
        var active = (1u, TimeSpan.FromSeconds(12));
        Assert.Equal(Change.Start, Decide(1, true, false, null));
        Assert.Equal(Change.None, Decide(1, true, false, active));
        Assert.Equal(Change.Renew, Decide(1, true, false, (1, TimeSpan.FromSeconds(5))));
        Assert.Equal(Change.Stop, Decide(0, true, false, active));
        Assert.Equal(Change.Stop, Decide(1, true, true, active));
        Assert.Equal(Change.Stop, Decide(1, false, false, active));
        Assert.Equal(Change.None, Decide(0, true, false, null));
        Assert.Equal(Change.None, Decide(1, true, true, null));
        Assert.Equal(Change.None, Decide(1, false, false, null));
    }

    [Fact]
    public void ReplacingALanternStopsTheOldLightEvenWhenDueForRenewal()
    {
        Assert.Equal(Change.Stop, Decide(2, true, false, (1, TimeSpan.FromSeconds(1))));
        Assert.Equal(Change.Stop, Decide(1, true, false, (2, TimeSpan.FromSeconds(12))));
        Assert.Equal(Change.Start, Decide(2, true, false, null));
    }

    public sealed class SlotTest : Mod
    {
        public override void OnLoad() { }
    }

    [Fact]
    public void ClientWithoutServerStorageCanLoadTheMod()
    {
        _ = Content.Available;
        using var kiln = new KilnHarness(new KilnHarnessOptions { Side = HarnessSide.JoinedClient });
        kiln.Capabilities.Override("items.storage", false);
        var mod = kiln.Load<EmberLight>();
        Assert.Null(Record.Exception(() => kiln.Step()));
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());
        Assert.True(kiln.HasLog("Kein lokales Laternenfach", mod.Id));
        kiln.UiInventory.OpenBackpack(new FakeInventorySlot(0x9ad7389e, InventoryPage: 100));
        var right = kiln.UiInventory.Click(0, SlotButton.Right);
        Assert.False(right.Taken);
        Assert.Equal(1, right.Delivered);
        Assert.Equal(new FakeSlotClickResult(1, false), kiln.UiInventory.Click(0, SlotButton.Left));
        Assert.Equal(new FakeSlotClickResult(0, false), kiln.UiInventory.Click(0, SlotButton.Left, SlotModifiers.Ctrl));
        Assert.Equal("Laterne", PanelTitle.For("de-de"));
        Assert.Contains("Lantern", kiln.UiInventory.PanelsShown);
        kiln.UiInventory.OpenChest(new EntityId(40));
        Assert.Empty(kiln.UiInventory.PanelsShown);
        kiln.UiInventory.CloseScreen();
        Assert.Empty(kiln.UiInventory.PanelsShown);
    }

    [Fact]
    public void FitsLeftOfTheBackpackAt1024By768()
    {
        // Im 1024 × 768-Fenster beginnt das Raster bei x = 88. Kiln lässt 8 Einheiten Rand und 16 Abstand.
        const float scale = 1024f / 1920f;
        Assert.Equal(InventoryPanelSide.Left, Panel.Side);
        Assert.True((8 + Panel.Width + 16) * scale <= 88);
    }

    [Fact]
    public void BackpackMustBeTheActiveTab()
    {
        Assert.Equal(InventoryScreens.Backpack, Panel.Screens);
        var direct = new InventoryScreen(InventoryScreenKind.Backpack, HudScreen.Backpack, EntityId.None);
        var tabbed = direct with { Hud = HudScreen.InGameMenu };
        var menu = new MapState(false, MapScreenKind.None, MapMenuTab.Inventory, MapScreen.None);
        Assert.True(Visible(direct, menu with { Tab = MapMenuTab.None }));
        Assert.True(Visible(direct, menu));
        Assert.True(Visible(tabbed, menu));
        Assert.False(Visible(tabbed, menu with { Closing = true }));
        Assert.False(Visible(tabbed with { Kind = InventoryScreenKind.Chest }, menu));
        Assert.False(Visible(direct with { Hud = HudScreen.StorageChest }, menu));
        foreach (var tab in Enum.GetValues<MapMenuTab>())
        {
            if (tab != MapMenuTab.Inventory) Assert.False(Visible(tabbed, menu with { Tab = tab }));
            if (tab is not (MapMenuTab.Inventory or MapMenuTab.None))
                Assert.False(Visible(direct, menu with { Tab = tab }));
        }
    }

    [Fact]
    public void ControllerNeedsAReleaseInTheSameVisit()
    {
        var mod = new EmberLight();
        Assert.False(mod.Pressed(0, PadButtons.RightStick));
        Assert.False(mod.Pressed(1, PadButtons.RightStick));
        Assert.False(mod.Pressed(2, PadButtons.None));
        Assert.True(mod.Pressed(3, PadButtons.RightStick));
        Assert.False(mod.Pressed(4, PadButtons.RightStick));
        Assert.False(mod.Pressed(5, PadButtons.None));
        Assert.False(mod.Pressed(9, PadButtons.RightStick));
        Assert.False(mod.Pressed(10, PadButtons.None));
        Assert.False(mod.Pressed(11, PadButtons.RightStick | PadButtons.A));
    }

    [Fact]
    public void DefaultActionsHaveNoTargetOrItemData()
    {
        var equip = new NetReader([1, 0, 0, 0]);
        var back = new NetReader([2, 0, 0, 0]);
        var truncated = new NetReader([1]);
        var extra = new NetReader([1, 0, 0, 0, 2, 0, 0, 0]);
        Assert.Equal(Request.Equip, Decode(ref equip));
        Assert.Equal(Request.Return, Decode(ref back));
        Assert.Equal(default, Decode(ref truncated));
        Assert.Equal(default, Decode(ref extra));
    }

    [Fact]
    public void ChoiceNeedsExactSlotAndItemBytes()
    {
        var reader = new NetReader([0xb1, 0x42, 0, 0, 1, 0, 0, 0, 0x9e, 0x38, 0xd7, 0x9a]);
        Assert.Equal(new Choice(SlotId.Of(new EntityId(17073), 1), new ItemId(0x9ad7389e)), DecodeChoice(ref reader));
        var shortMessage = new NetReader(new byte[11]);
        var longMessage = new NetReader(new byte[13]);
        Assert.Equal(default, DecodeChoice(ref shortMessage));
        Assert.Equal(default, DecodeChoice(ref longMessage));
    }

    private static readonly GameScreen Backpack = new(GameUiState.Play, HudScreen.Backpack, ScreenKind.Inventory, 0, null, 0, 81);
    private static readonly MapState Inventory = new(false, MapScreenKind.None, MapMenuTab.Inventory, MapScreen.None);
    private static readonly VisibleSlot Workshop = new(0, new EntityId(17073), 1, new ItemId(0x9ad7389e), 1,
        default, default, 0, null, null, [], 0, null, null) { Holder = new EntityId(1), HolderFlags = 15 };
    private static readonly SlotClick Left = new(SlotButton.Left, SlotModifiers.None, Workshop, Backpack, false);

    [Fact]
    public void OnlyAnUnmodifiedPressOnMyCraftedLanternStartsASelection()
    {
        Assert.NotNull(Selection.From(Left, Inventory));
        Assert.Null(Selection.From(Left with { Taken = true }, Inventory));
        Assert.Null(Selection.From(Left with { Modifiers = SlotModifiers.Ctrl }, Inventory));
        Assert.Null(Selection.From(Left with { Button = SlotButton.Pad }, Inventory));
        Assert.Null(Selection.From(Left with { Screen = Backpack with { PopupOpen = true } }, Inventory));
        Assert.Null(Selection.From(Left with { Screen = Backpack with { Hud = HudScreen.StorageChest } }, Inventory));
        Assert.Null(Selection.From(Left, Inventory with { Closing = true }));
        foreach (var slot in new[] { Workshop with { Item = Lantern }, Workshop with { Item = new ItemId(123) },
            Workshop with { HolderFlags = 13 }, Workshop with { InventoryPage = default }, Workshop with { SlotIndex = 8 },
            Workshop with { Count = 2 }, Workshop with { Count = 0 } })
            Assert.Null(Selection.From(Left with { Slot = slot }, Inventory));
    }

    [Fact]
    public void OriginalMenuRequiresTheTestedClient()
    {
        const string client = "189a2b130a91ebcd87a5735c48e54ec6f6e29f8c91db6d49c3fece672add8478";
        Assert.True(SupportsMenu(client));
        Assert.False(SupportsMenu(""));
        Assert.False(SupportsMenu(client[..12]));
        Assert.False(SupportsMenu(client[..^1] + "0"));
    }

    [Fact]
    public void OriginalMenuBelongsToTheRightClickedSlotOnlyWhileOpen()
    {
        var right = Selection.From(Left with { Button = SlotButton.Right }, Inventory)!;
        const ulong slot = 0x01_000042b1;
        Assert.False(right.MatchesMenu(slot));
        right.Update(Backpack with { PopupOpen = true }, 1, false, false);
        Assert.True(right.MatchesMenu(slot));
        Assert.True(right.MatchesMenu(0xaa000001_000042b1));
        Assert.False(right.MatchesMenu(slot + 1));
        Assert.False(right.MatchesMenu(0x02_000042b1));
        Assert.False(Selection.From(Left, Inventory)!.MatchesMenu(slot));
    }

    [Fact]
    public void ClickingAMenuRowCannotStartADragOnTheSlotBehindIt()
    {
        var right = Selection.From(Left with { Button = SlotButton.Right }, Inventory)!;
        var popup = Backpack with { PopupOpen = true };
        right.Update(popup, 1, false, false);
        var behind = Left with { Slot = Workshop with { SlotIndex = 5, Item = new ItemId(0x41ffdeb0) } };
        Assert.Same(right, Selection.From(behind with { Screen = popup }, Inventory, right));
        Assert.Same(right, Selection.From(behind, Inventory, right));
        Assert.NotSame(right, Selection.From(behind with { Button = SlotButton.Right }, Inventory, right));
    }

    [Fact]
    public void OnlyTheConfirmedMenuCanFinishOnce()
    {
        var right = Selection.From(Left with { Button = SlotButton.Right }, Inventory)!;
        var menu = new MenuCall(100, right);
        Assert.Null(menu.Finish(100, 0));
        menu = new(100, right, true);
        Assert.Null(menu.Finish(101, 0));
        Assert.Null(menu.Finish(100, 0));
        menu = new(100, right, true);
        Assert.Null(menu.Finish(100, 1));
        menu = new(100, right, true);
        Assert.Same(right, menu.Finish(100, 0));
        Assert.Null(menu.Finish(100, 0));
    }

    [Fact]
    public void MenuChoiceEndsWithThePopup()
    {
        var right = Left with { Button = SlotButton.Right };
        var selected = Selection.From(right, Inventory)!;
        var popup = Backpack with { PopupOpen = true, Frame = 83 };
        Assert.Equal(new Choice(SlotId.Of(new EntityId(17073), 1), Workshop.Item), selected.Target);
        Assert.Equal(Gesture.Wait, selected.Update(Backpack, 1, false, false));
        Assert.Equal(Gesture.Menu, selected.Update(popup, 2, false, false));
        Assert.Equal(Gesture.Cancel, selected.Update(Backpack with { Frame = 84 }, 3, false, false));
        Assert.Equal(Gesture.Cancel, Selection.From(right, Inventory)!.Update(popup with { Frame = 100 }, 5, false, false));
    }

    [Fact]
    public void WholePanelAcceptsADropButNotTheAdjacentBackpack()
    {
        var panel = (X: 1303f, Y: 153f, Width: 175f, Height: 305f);
        Assert.True(Selection.Over(panel, new(1390, 276)));
        Assert.True(Selection.Over(panel, new(1304, 154)));
        Assert.True(Selection.Over(panel, new(1432, 396)));
        Assert.False(Selection.Over(panel, new(1478, 276)));
        Assert.False(Selection.Over(panel, new(1302, 276)));
        Assert.False(Selection.Over(panel, new(1390, 152)));
        Assert.False(Selection.Over(panel, new(1390, 458)));
        Assert.False(Selection.Over(panel, null));
    }

    [Fact]
    public void OnlyReleaseOverThePanelAfterHoldingCanDrop()
    {
        Selection Drag() => Selection.From(Left, Inventory)!;
        Assert.Equal(Gesture.Cancel, Drag().Update(Backpack, 1, false, true));
        var valid = Drag();
        Assert.Equal(Gesture.Wait, valid.Update(Backpack, 1, true, false));
        Assert.Equal(Gesture.Wait, valid.Update(Backpack, 2, true, true));
        Assert.Equal(Gesture.Drop, valid.Update(Backpack, 3, false, true));
        var outside = Drag();
        outside.Update(Backpack, 1, true, false);
        Assert.Equal(Gesture.Cancel, outside.Update(Backpack, 2, false, false));
        var reopened = Drag();
        reopened.Update(Backpack, 1, true, false);
        Assert.Equal(Gesture.Cancel, reopened.Update(Backpack, 4, false, true));
        Assert.Equal(Gesture.Cancel, Drag().Update(Backpack with { PopupOpen = true }, 1, true, true));
    }

    [Fact]
    public void DragProtectionLeavesTrashAndVanillaAlone()
    {
        foreach (uint item in new uint[] { 0x9ad7389e, 0x41ffdeb0, 0x00aa0b27 })
        {
            Assert.True(Protect(DiscardKind.Destroy, new ItemId(item)));
            Assert.False(Protect(DiscardKind.Trash, new ItemId(item)));
        }
        Assert.False(Protect(DiscardKind.Destroy, Lantern));
        Assert.False(Protect(DiscardKind.Destroy, new ItemId(123)));
    }

    [Fact]
    public void LivePlayerCanMoveABackpackLantern()
    {
        Assert.True(CanMove(new EntityId(1), false));
        Assert.True(BackpackLantern(Lamp with { Category = InventoryCategory.Generic }));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void NoMoveForMissingOrDeadPlayers(uint entity, bool dead) =>
        Assert.False(CanMove(new EntityId(entity), dead));

    [Theory]
    [InlineData(InventoryCategory.Equipment, false, 1)]
    [InlineData(InventoryCategory.Generic, true, 1)]
    [InlineData(InventoryCategory.Generic, false, 0)]
    public void OnlyAvailableStacksInTheBackpackQualify(InventoryCategory category, bool equipped, int count) =>
        Assert.False(BackpackLantern(Lamp with { Category = category, IsEquipped = equipped, Count = count }));

    private static ItemId AddLantern(KilnHarness kiln, string? key) => key == null
        ? kiln.Items.AddItem("Prop_Decoration_Comfort_T4_IlluminationFloor", 50,
            id: Guid.Parse("8fe5cbaa-9308-475c-b985-edd75a6e37c0"))
        : kiln.Items.AddItem("korwerk-emberlight." + key, 1, id: BlockIds.Derive("korwerk-emberlight", "item", key));

    [Fact]
    public void ExactChoiceNeverFallsBackToTheStrongestOrAnotherPlayersSlot()
    {
        _ = Content.Available;
        using var kiln = new KilnHarness();
        var workshop = AddLantern(kiln, "workshop-lantern");
        var crystal = AddLantern(kiln, "crystal-lantern");
        // Abweichende Stapelgrenze, damit das TestKit einen ungültigen Bestand darstellen kann.
        var mine = kiln.Items.AddItem("korwerk-emberlight.mine-lantern", 2,
            id: BlockIds.Derive("korwerk-emberlight", "item", "mine-lantern"));
        var prop = AddLantern(kiln, null);
        var mod = kiln.Load<SlotTest>(new("korwerk-emberlight"));
        kiln.Step();
        var storage = kiln.As(mod, RegisterSlot)!;
        var owner = kiln.Players.Join("Ada");
        var guest = kiln.Players.Join("Ben");
        kiln.Step();
        kiln.PlayerStorage.JoinAndRestore(owner);
        kiln.PlayerStorage.JoinAndRestore(guest);
        owner.Inventory.Put(workshop);
        owner.Inventory.Put(crystal);
        owner.Inventory.Put(mine, 2);
        owner.Inventory.Put(prop);
        guest.Inventory.Put(workshop);
        kiln.Step();
        kiln.As(mod, () =>
        {
            var player = Players.Find(owner.Entity)! with { IsInGameplayKnown = true, IsInGameplay = true };
            var bag = Items.Read(owner.Entity)!.Slots;
            var weak = bag.Single(s => s.Item == workshop);
            var chosen = new Choice(weak.Slot, workshop);
            Assert.Equal(weak, Plan(storage, player, Request.Equip, chosen)?.Item);
            Assert.Equal(crystal, Plan(storage, player, Request.Equip)?.Item.Item);
            Assert.Null(Plan(storage, player, Request.Equip, chosen with { Item = crystal }));
            var stack = bag.Single(s => s.Item == mine);
            Assert.Equal(2, stack.Count);
            Assert.Null(Plan(storage, player, Request.Equip, new Choice(stack.Slot, mine)));
            Assert.Null(Plan(storage, player, Request.Equip, new Choice(default, workshop)));
            Assert.Null(Plan(storage, player, Request.Equip, new Choice(bag.Single(s => s.Item == prop).Slot, prop)));
            var foreign = Items.Read(guest.Entity)!.Slots.Single(s => s.Item == workshop);
            Assert.Null(Plan(storage, player, Request.Equip, new Choice(foreign.Slot, workshop)));
            Assert.Null(Plan(storage, player, Request.Equip, new Choice()));
        });
    }

    [Fact]
    public void OnlyOneLanternCanMoveFromTheSendersBackpack()
    {
        _ = Content.Available;
        using var kiln = new KilnHarness();
        var lamp = AddLantern(kiln, null);
        var stone = kiln.Items.AddItem("Stone", 50);
        var mod = kiln.Load<SlotTest>(new("korwerk-emberlight"));
        kiln.Step();
        var slot = kiln.As(mod, RegisterSlot)!;
        var owner = kiln.Players.Join("Ada");
        var guest = kiln.Players.Join("Ben");
        kiln.Step();
        kiln.PlayerStorage.JoinAndRestore(owner);
        kiln.PlayerStorage.JoinAndRestore(guest);
        owner.Inventory.Put(stone);
        owner.Inventory.Put(lamp, 2);
        guest.Inventory.Put(stone);
        kiln.Step();
        kiln.As(mod, () =>
        {
            var player = Players.Find(owner.Entity)! with { IsInGameplayKnown = true, IsInGameplay = true };
            var other = Players.Find(guest.Entity)! with { IsInGameplayKnown = true, IsInGameplay = true };
            Assert.Null(Plan(slot, null, Request.Equip));
            Assert.Null(Plan(slot, other, Request.Equip));
            Assert.Null(Plan(slot, player with { State = PlayerState.Leaving }, Request.Equip));
            Assert.Null(Plan(slot, player with { IsInGameplayKnown = false }, Request.Equip));
            Assert.Null(Plan(slot, player with { IsInGameplay = false }, Request.Equip));
            Assert.Null(Plan(slot, player, Request.Return));
            Assert.Null(Plan(slot, player, (Request)3));
            var equip = Plan(slot, player, Request.Equip);
            Assert.NotNull(equip);
            Assert.Equal(owner.Entity, equip.Value.From);
            Assert.Equal(lamp, equip.Value.Item.Item);
            Assert.Equal(2, equip.Value.Item.Count);
            Assert.Equal(1, equip.Value.Count);
            Assert.Equal(slot.EntityOf(owner.Entity), equip.Value.To);
            Assert.Equal(slot.Slot(owner.Entity, 0), equip.Value.Destination?.Slot);
            Assert.True(equip.Value.Destination?.IsEmpty);
        });
    }

    [Theory]
    [InlineData("workshop-lantern", null, true)]
    [InlineData("workshop-lantern", "mine-lantern", false)]
    [InlineData("crystal-lantern", "mine-lantern", true)]
    [InlineData(null, "crystal-lantern", false)]
    public void TheStrongestCarriedLanternWins(string? first, string? second, bool bestFirst)
    {
        _ = Content.Available;
        using var kiln = new KilnHarness();
        var left = AddLantern(kiln, first);
        var right = AddLantern(kiln, second);
        var mod = kiln.Load<SlotTest>(new("korwerk-emberlight"));
        kiln.Step();
        var slot = kiln.As(mod, RegisterSlot)!;
        var owner = kiln.Players.Join("Ada");
        kiln.Step();
        kiln.PlayerStorage.JoinAndRestore(owner);
        owner.Inventory.Put(left);
        owner.Inventory.Put(right);
        kiln.Step();
        kiln.As(mod, () =>
        {
            var player = Players.Find(owner.Entity)! with { IsInGameplayKnown = true, IsInGameplay = true };
            var plan = Plan(slot, player, Request.Equip);
            Assert.NotNull(plan);
            Assert.Equal(bestFirst ? left : right, plan.Value.Item.Item);
            Assert.Equal(1, plan.Value.Count);
            Assert.True(Equipped(Ready, plan.Value.Item));
            Assert.False(Equipped(Ready, plan.Value.Item with { Count = 2 }));
        });
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(null, false)]
    [InlineData("workshop-lantern", true)]
    [InlineData("mine-lantern", true)]
    [InlineData("crystal-lantern", true)]
    [InlineData("crystal-lantern", false)]
    public void OnlyAPairedRestoreLightsTheOwnerInKiln(string? key, bool paired)
    {
        _ = Content.Available;
        using var kiln = new KilnHarness();
        var lamp = AddLantern(kiln, key);
        var mod = kiln.Load<SlotTest>(new("korwerk-emberlight"));
        kiln.Step();
        var slot = kiln.As(mod, RegisterSlot);
        Assert.NotNull(slot);
        Assert.IsType<PlayerStorage>((object)slot);
        Assert.Equal("korwerk-emberlight:lantern", slot.FullKey);
        Assert.Equal(1, slot.Slots);
        var owner = kiln.Players.Join("Ada");
        var guest = kiln.Players.Join("Ben");
        kiln.Step();
        kiln.PlayerStorage.Join(owner);
        kiln.PlayerStorage.Restore(owner, PlayerStorageSource.Server, paired, 1,
            new HarnessStorageCopy("korwerk-emberlight:lantern", 1,
            [new HarnessStorageRecord(0, lamp, 1)]));
        kiln.PlayerStorage.Apply(owner);
        kiln.PlayerStorage.JoinAndRestore(guest);
        owner.Inventory.Put(lamp);
        kiln.Step();
        kiln.As(mod, () =>
        {
            var equipped = Cell(slot, owner.Entity);
            Assert.Equal(lamp, equipped?.Item);
            Assert.Equal(paired, Equipped(slot.Status(owner.Entity), equipped));
            Assert.True(Cell(slot, guest.Entity)?.IsEmpty);
            var player = Players.Find(owner.Entity)! with { IsInGameplayKnown = true, IsInGameplay = true };
            var back = Plan(slot, player, Request.Return);
            Assert.Equal(paired, back.HasValue);
            if (back.HasValue)
            {
                Assert.Equal(1, back.Value.Count);
                Assert.Equal(slot.EntityOf(owner.Entity), back.Value.From);
                Assert.Equal(owner.Entity, back.Value.To);
                Assert.Equal(equipped, back.Value.Item);
                Assert.Null(back.Value.Destination);
            }
            Assert.Null(Plan(slot, player, Request.Equip));
            var source = Items.Read(owner.Entity)!.Slots.Single(s => s.Item == lamp);
            Assert.Null(Plan(slot, player, Request.Equip, new Choice(source.Slot, lamp)));
        });
        kiln.PlayerStorage.Die(owner, EntityId.None, HarnessTombstoneMode.Everything);
        Assert.Equal(lamp, kiln.As(mod, () => Cell(slot, owner.Entity)?.Item));
    }

    [Theory]
    [InlineData("workshop-lantern", CraftingGroups.Workbench.Essentials, "Werkstattlaterne", "Schmied", "Blacksmith", 4,
        "Material_T1_Metal_Scraps", 2, "Material_T1_Resin", 2, null)]
    [InlineData("mine-lantern", CraftingGroups.Blacksmith.Survival, "Grubenlaterne", "Alchemist", "Alchemist", 7,
        "Material_T3_Bronze_Bar", 2, "Material_T4_Glass", 1, "workshop-lantern")]
    [InlineData("crystal-lantern", CraftingGroups.Alchemist.Supplies, "Kristalllaterne", "Höchste Stufe", "Final tier", 10,
        "Material_T2_Amber", 1, "Material_T2_Glow_Dust", 2, "mine-lantern")]
    public void OneLanternPerRecipeWithTheNextCrafterInBothLanguages(string key, string tab, string name,
        string german, string english, int radius, string a, int countA, string b, int countB, string? previous)
    {
        using var data = ReadBlocks();
        Assert.True(data.RootElement.TryGetProperty("items", out var items));
        Assert.Equal(3, items.EnumerateObject().Count());
        var item = items.GetProperty(key);
        Assert.Equal(1, item.GetProperty("stack").GetInt32());
        var de = item.GetProperty("texts").GetProperty("de");
        Assert.Equal(name, de.GetProperty("name").GetString());
        Assert.Contains(german, de.GetProperty("description").GetString());
        Assert.Contains(english, item.GetProperty("description").GetString());
        Assert.Contains($"{radius} m", de.GetProperty("description").GetString());
        Assert.Contains($"{radius} m", item.GetProperty("description").GetString());
        var recipe = item.GetProperty("recipe");
        Assert.Equal(tab.Split('/')[0], recipe.GetProperty("station").GetString());
        Assert.Equal(tab, recipe.GetProperty("menuGroup").GetString());
        Assert.Equal(1, recipe.GetProperty("makes").GetInt32());
        var needs = recipe.GetProperty("needs");
        Assert.Equal(previous == null ? 2 : 3, needs.EnumerateObject().Count());
        Assert.True(needs.TryGetProperty(a, out var first), a);
        Assert.Equal(countA, first.GetInt32());
        Assert.Equal(countB, needs.GetProperty(b).GetInt32());
        if (previous != null) Assert.Equal(1, needs.GetProperty(previous).GetInt32());
    }

    [Theory]
    [InlineData("workshop-lantern", 5, "common", "Werkbank", "Workbench")]
    [InlineData("mine-lantern", 15, "rare", "Schmied", "Blacksmith")]
    [InlineData("crystal-lantern", 25, "epic", "Alchemist", "Alchemist")]
    public void LanternsShowTheirToolTierAndOrigin(string key, int level, string rarity, string stationDe, string stationEn)
    {
        using var data = ReadBlocks();
        var item = data.RootElement.GetProperty("items").GetProperty(key);
        Assert.True(item.TryGetProperty("level", out var value));
        Assert.Equal(level, value.GetInt32());
        Assert.Equal(rarity, item.GetProperty("rarity").GetString());
        Assert.Equal("Tools", item.GetProperty("tweak").GetProperty("category").GetString());
        var de = item.GetProperty("texts").GetProperty("de");
        var en = item.GetProperty("texts").GetProperty("en");
        Assert.Equal("Werkzeug", de.GetProperty("caption").GetString());
        Assert.Equal("Tool", en.GetProperty("caption").GetString());
        Assert.Equal(stationDe, de.GetProperty("acquisitionHint").GetString());
        Assert.Equal(stationEn, en.GetProperty("acquisitionHint").GetString());
        Assert.Contains("Mod EmberLight", de.GetProperty("description").GetString());
        Assert.Contains("EmberLight mod", item.GetProperty("description").GetString());
    }

    [Theory]
    [InlineData("workshop-lantern")]
    [InlineData("mine-lantern")]
    [InlineData("crystal-lantern")]
    public void EachLanternUsesItsOwnIcon(string key)
    {
        using var data = ReadBlocks();
        var visual = data.RootElement.GetProperty("items").GetProperty(key).GetProperty("visual");
        Assert.True(visual.TryGetProperty("icon", out var icon));
        Assert.Equal($"icons/{key}.png", icon.GetString());
    }

    [Fact]
    public void BackpackMarksCanClearOnTheFirstStartForEachPlayer()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "EmberLight.mod", "quests", "lanterns.json");
        Assert.True(File.Exists(path), "quests/lanterns.json fehlt im Modpaket");
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        var knowledge = file.RootElement.GetProperty("knowledge");
        using var data = ReadBlocks();
        var items = data.RootElement.GetProperty("items");
        Assert.Equal(items.EnumerateObject().Count(), knowledge.EnumerateObject().Count());
        foreach (var item in items.EnumerateObject())
        {
            var entry = knowledge.GetProperty(item.Name);
            var id = BlockIds.Fnv(BlockIds.Derive("korwerk-emberlight", "item", item.Name));
            Assert.Equal($"0x{id:x8}", entry.GetProperty("id").GetString());
            Assert.Equal("pickup", entry.GetProperty("track").GetString());
            Assert.Equal("player", entry.GetProperty("scope").GetString());
        }
    }

    private static JsonDocument ReadBlocks() => JsonDocument.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "EmberLight.mod", "blocks", "lantern.json")));

    // Erste GUID aus dem Spielkatalog, die anderen aus den von Kiln 33.37 übersetzten Gegenständen.
    [Theory]
    [InlineData("8fe5cbaa-9308-475c-b985-edd75a6e37c0", 4)]
    [InlineData("6a2abde5-935c-597d-a501-803455cc84eb", 4)]
    [InlineData("0e63adf4-587a-5ba7-ae74-3208a2015d2d", 7)]
    [InlineData("adc5d6c1-da48-567d-a049-8a0870305011", 10)]
    public void BuiltStatusFollowsTheCharacterWithOneContinuousLight(string guid, int radius)
    {
        using var data = ReadBlocks();
        var item = ItemId.FromGuidBytes(Guid.Parse(guid).ToByteArray());
        var lamp = LightOf(item);
        Assert.Equal(radius, lamp.Radius);
        var status = data.RootElement.GetProperty("statuses").GetProperty(lamp.Status);
        var effect = status.GetProperty("vfx");
        Assert.Equal("chest", effect.GetProperty("slot").GetString());
        var light = data.RootElement.GetProperty("vfx").GetProperty(effect.GetProperty("name").GetString()!)
            .GetProperty("light");
        Assert.Equal(0, light.GetProperty("lifetime").GetDouble());
        Assert.Equal(radius, light.GetProperty("radius").GetDouble());
        Assert.True(light.GetProperty("brightness").GetDouble() > 0);
    }
}
