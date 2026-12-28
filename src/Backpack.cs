using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kiln;

namespace Korwerk.EmberLight;

public sealed partial class EmberLight
{
    internal enum Request : uint { Equip = 1, Return = 2 }
    internal readonly record struct Choice(SlotId Slot, ItemId Item);
    private const string Key = "korwerk-emberlight:lantern";
    private ulong armedFrame;
    private Selection? selection;

    private void RegisterBackpack()
    {
        var channel = Network.Channel(Key, version: "2", maxMessageBytes: 12)
            .Register<Request>(1, (a, w) => w.UInt32((uint)a), Decode,
                (action, ctx) => _ = Handle(action, ctx), NetDirection.ToServer)
            .Register<ItemsStatus>(2, (s, w) => w.UInt32((uint)s), (ref NetReader r) => (ItemsStatus)r.UInt32(),
                (status, _) => Notify(status), NetDirection.ToClient)
            .Register<Choice>(3, (c, w) => w.UInt64(c.Slot.Value).UInt32(c.Item.Value), DecodeChoice,
                (choice, ctx) => _ = Handle(Request.Equip, ctx, choice), NetDirection.ToServer);
        if (!Capabilities.Is(Ui.Inventory.PanelCapability)) return;
        if (Capabilities.Is(Ui.Inventory.ClickCapability))
        {
            Ui.Inventory.OnClick(new() { Button = SlotButton.Left, Take = false }, Select);
            Ui.Inventory.OnClick(new() { Button = SlotButton.Right, Take = false }, Select);
            Ui.Inventory.ScreenChanged += (_, _) => Interlocked.Exchange(ref selection, null);
            RegisterMenu(channel);
        }
        Ui.Inventory.AddPanel(PanelTitle, (ui, _) => Draw(ui, channel), Panel with { When = Show });
    }

    private void Select(SlotClick click)
    {
        var current = Volatile.Read(ref selection);
        Interlocked.CompareExchange(ref selection, Selection.From(click, Map.State, current), current);
    }

    private bool Show(InventoryScreen screen)
    {
        var current = Volatile.Read(ref selection);
        if (Visible(screen, Map.State) && (!Ui.Screens.Current.PopupOpen || current is { Menu: true })) return true;
        if (current != null) Interlocked.CompareExchange(ref selection, null, current);
        return false;
    }

    internal static readonly UiText PanelTitle = UiText.Of(("de", "Laterne"), ("en", "Lantern"));

    internal static readonly InventoryPanelOptions Panel = new()
    {
        Screens = InventoryScreens.Backpack, Side = InventoryPanelSide.Left, Width = 132
    };

    internal static bool Visible(InventoryScreen screen, MapState menu) =>
        screen.Kind == InventoryScreenKind.Backpack && !menu.Closing && screen.Hud switch
        {
            HudScreen.Backpack => menu.Tab is MapMenuTab.None or MapMenuTab.Inventory,
            HudScreen.InGameMenu => menu.Tab == MapMenuTab.Inventory,
            _ => false
        };

    internal bool Pressed(ulong frame, PadButtons buttons)
    {
        // Erst nach einem neutralen Bild im sichtbaren Fach auf den Stick reagieren.
        bool pressed = frame != 0 && frame == armedFrame && buttons == PadButtons.RightStick;
        armedFrame = buttons == PadButtons.None ? frame + 1 : 0;
        return pressed;
    }

#pragma warning disable KILNX033
    private void Draw(UiDraw ui, NetChannel channel)
    {
        bool de = GameLanguage.Current == "de-de";
        if (!channel.ReachesServer || !PlayerStorage.Client.Available)
        {
            Interlocked.Exchange(ref selection, null);
            ui.TextWrapped(de ? "Nicht bereit" : "Not ready");
            return;
        }
        var item = PlayerStorage.Client.Rows(Key) is [{ Index: 0, Count: 1 } row] ? row.Item : default;
        int radius = LightOf(item).Radius;
        bool equipped = radius > 0;
        var input = UiWidgets.Input;
        bool pad = input.Live && input.PadConnected && !input.TextActive && !ui.Capturing &&
            Pressed(ui.FrameNumber, input.PadHeld);
        ui.CellAlign(TextAlign.Center, 54 * ui.Scale);
        ui.ItemSlotTile("lamp", equipped ? Ui.ItemImageAsShown(item) : null, equipped ? Color.Yellow : Color.Gray);
        bool click = ui.ItemClicked(UiMouseButton.Left) || ui.ItemClicked(UiMouseButton.Right);
        string state = equipped ? (de ? "An" : "On") : (de ? "Leer" : "Empty");
        ui.CellAlign(TextAlign.Center, ui.MeasureText(state).Width);
        ui.Text(state);
        if (equipped)
        {
            string range = $"{radius} m";
            ui.CellAlign(TextAlign.Center, ui.MeasureText(range).Width);
            ui.Text(range);
        }
        var screen = Ui.Screens.Current;
        if (Volatile.Read(ref selection) is { } selected)
        {
            var action = equipped || input.TextActive || ui.MenuOpen || pad ? Gesture.Cancel :
                DrawSelection(ui, selected, screen, de);
            if (action == Gesture.Wait) return;
            if (action == Gesture.Cancel) Interlocked.CompareExchange(ref selection, null, selected);
            else Equip(selected, channel);
            return;
        }
        if (screen.PopupOpen) return;
        string label = equipped ? (de ? "Ablegen" : "Unequip") : (de ? "Anlegen" : "Equip");
        var cursor = ui.Cursor;
        float margin = 16 * ui.Scale;
        ui.SetCursor(margin, cursor.Y);
        bool button = ui.Button(label, cursor.WindowWidth - 2 * margin);
        if (input.PadConnected) ui.TextDisabled(de ? "R3" : "RS");
        if ((click || button || pad) && !channel.SendToServer(equipped ? Request.Return : Request.Equip))
            Notify(ItemsStatus.Unavailable);
    }

    private static Gesture DrawSelection(UiDraw ui, Selection selected, GameScreen screen, bool de)
    {
        var panel = ui.WindowRect;
        bool over = Selection.Over(panel, ui.Pointer);
        var action = selected.Update(screen, ui.FrameNumber, ui.ButtonHeld(), over);
        if (action is Gesture.Drop or Gesture.Cancel || (selected.Menu && action == Gesture.Wait)) return action;
        if (action == Gesture.Menu && Items.DisplayName(selected.Target.Item) is { } name)
        {
            using var font = ui.FontSize(17);
            string text = de ? name.Replace("laterne", "-\nlaterne") : name.Replace(" ", "\n");
            ui.CellAlign(TextAlign.Center, ui.MeasureText(text).Width);
            ui.Text(text);
        }
        float inset = 7 * ui.Scale;
        ui.SetCursor(inset, ui.Cursor.Y);
        using (ui.FontSize(18))
        {
            if (action == Gesture.Menu)
                return ui.Button(de ? "Ausrüsten" : "Equip", panel.Width - 2 * inset)
                    ? Gesture.Menu : Gesture.Wait;
            if (over)
                ui.DrawRect(panel.X, panel.Y, panel.X + panel.Width, panel.Y + panel.Height, Color.Yellow, filled: false);
            ui.Button(over ? (de ? "Loslassen" : "Release") : (de ? "Hierher" : "Drop here"), panel.Width - 2 * inset);
            return Gesture.Wait;
        }
    }
#pragma warning restore KILNX033

    private bool Equip(Selection selected, NetChannel channel)
    {
        if (Interlocked.CompareExchange(ref selection, null, selected) != selected) return false;
        if (channel.SendToServer(selected.Target)) return true;
        Notify(ItemsStatus.Unavailable);
        return false;
    }

    private static void Notify(ItemsStatus status)
    {
        bool de = GameLanguage.Current == "de-de";
        Hud.Toast(status switch
        {
            ItemsStatus.NoRoom => de ? "Rucksack voll. Die Laterne bleibt angelegt." : "Backpack full. Lantern stays equipped.",
            ItemsStatus.NotEnough => de ? "Lege eine Laterne in den Rucksack." : "Put a lantern in your backpack.",
            _ => de ? "Laterne konnte nicht gewechselt werden." : "Could not move the lantern."
        });
    }

    internal static Request Decode(ref NetReader reader) =>
        reader.Remaining == 4 ? (Request)reader.UInt32() : default;

    internal static Choice DecodeChoice(ref NetReader reader) =>
        reader.Remaining == 12 ? new(new SlotId(reader.UInt64()), new ItemId(reader.UInt32())) : default;

    private static bool CraftedLantern(ItemId item) => item != Lantern && Lamps.ContainsKey(item);

    // Beim Ziehen aus dem Raster kann das Spiel „Zerstören“ melden. „Löschen“ im Menü bleibt möglich.
    internal static bool Protect(DiscardKind how, ItemId item) => how == DiscardKind.Destroy && CraftedLantern(item);

    internal readonly record struct Transfer(EntityId From, InventorySlot Item, EntityId To, int Count, InventorySlot? Destination);

    internal static bool CanMove(EntityId player, bool dead) => !player.IsNone && !dead;

    internal static bool BackpackLantern(InventorySlot item) =>
        item.Category == InventoryCategory.Generic && !item.IsEquipped && !item.IsEmpty && Lamps.ContainsKey(item.Item);

    internal static Transfer? Plan(PlayerStorage storage, Player? player, Request action, Choice? choice = null)
    {
        if (player is not { InGame: true, IsInGameplayKnown: true, IsInGameplay: true } ||
            !CanMove(player.Entity, player.IsDead)) return null;
        var id = player.Entity;
        var status = storage.Status(id);
        if (!Restored(status) || Cell(storage, id) is not { } cell) return null;
        var holder = storage.EntityOf(id);
        if (action == Request.Return && Equipped(status, cell)) return new(holder, cell, id, 1, null);
        if (action != Request.Equip || status.Stacks != 0 || !cell.IsEmpty || !Items.Available ||
            Items.Read(id) is not { Initialized: true, IsPlayer: true } bag) return null;
        var lamps = bag.Slots.Where(BackpackLantern);
        var source = choice is { } selected
            ? lamps.FirstOrDefault(s => !selected.Slot.IsNone && s.Slot == selected.Slot &&
                s.Item == selected.Item && s.Count == 1 && CraftedLantern(s.Item))
            : lamps.MaxBy(s => LightOf(s.Item).Radius);
        return source == null ? null : new(id, source, holder, 1, cell);
    }

    private async Task Handle(Request action, NetContext ctx, Choice? choice = null)
    {
        try
        {
            if (ctx.Player.IsNone || slot == null || !Players.Available || !PlayerStorage.Available ||
                !Capabilities.Is("saves.player_storage") || !Capabilities.Is("items.storage.persist") ||
                !Items.CheckedMovesAvailable)
            {
                ctx.Reply(ItemsStatus.Unavailable);
                return;
            }
            if (Plan(slot, Players.Find(ctx.Player), action, choice) is not { } move)
            {
                ctx.Reply(ItemsStatus.Refused);
                return;
            }
            // Kiln prüft beide gelesenen Plätze noch einmal in derselben Transaktion.
            var result = await Items.MoveChecked(move.From, move.Item, move.To, move.Count, move.Destination);
            if (!result.Succeeded) ctx.Reply(result.Status);
        }
        catch (Exception error)
        {
            Log.Warn($"Laternenwechsel fehlgeschlagen: {error.Message}");
        }
    }
}
