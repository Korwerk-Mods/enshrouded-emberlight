using System.Numerics;
using Kiln;

namespace Korwerk.EmberLight;

public sealed partial class EmberLight
{
    internal enum Gesture { Wait, Menu, Drop, Cancel }

    internal sealed class Selection(Choice target, bool menu, ulong started)
    {
        internal Choice Target { get; } = target;
        internal bool Menu { get; } = menu;
        private ulong nextFrame;
        private volatile bool opened;

        // Die Platznummer belegt fünf Bytes. Der nächste Wert gehört zum Spielmenü.
        internal bool MatchesMenu(ulong slot) => opened && (slot & 0xffffffffffUL) == Target.Slot.Value;

        internal static bool Over((float X, float Y, float Width, float Height) panel, Vector2? pointer) =>
            pointer is { } p && p.X >= panel.X && p.X < panel.X + panel.Width &&
            p.Y >= panel.Y && p.Y < panel.Y + panel.Height;

        internal static Selection? From(SlotClick click, MapState map, Selection? current = null)
        {
            // Kiln meldet beim Klick auf einen Menüeintrag auch den Rucksackplatz dahinter.
            if (click.Button == SlotButton.Left && current is { opened: true }) return current;
            var slot = click.Slot;
            if (click.Taken || click.Modifiers != SlotModifiers.None || click.Screen.PopupOpen ||
                click.Button is not (SlotButton.Left or SlotButton.Right) ||
                InventoryScreen.Of(click.Screen) is not { } screen || !Visible(screen, map) ||
                (slot.HolderFlags & 2) == 0 || slot.InventoryPage.IsNone || slot.SlotIndex > 7 ||
                slot.Count != 1 || !CraftedLantern(slot.Item)) return null;
            return new(new(SlotId.Of(slot.InventoryPage, slot.SlotIndex), slot.Item),
                click.Button == SlotButton.Right, click.Screen.Frame);
        }

        internal Gesture Update(GameScreen screen, ulong frame, bool held, bool over)
        {
            bool first = nextFrame == 0;
            if (first ? screen.Frame - started > 8 : frame != nextFrame) return Gesture.Cancel;
            nextFrame = frame + 1;
            if (Menu)
            {
                // Das Spiel kann das Menü erst einige Bilder nach dem Klick öffnen.
                if (!screen.PopupOpen) return opened || screen.Frame - started > 8 ? Gesture.Cancel : Gesture.Wait;
                opened = true;
                return Gesture.Menu;
            }
            if (screen.PopupOpen) return Gesture.Cancel;
            if (held) return Gesture.Wait;
            return !first && over ? Gesture.Drop : Gesture.Cancel;
        }
    }
}
