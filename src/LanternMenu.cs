using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Kiln;

namespace Korwerk.EmberLight;

public sealed partial class EmberLight
{
    // Nur für den Windows-Client 27410447. Alle vier Stellen gehören zum selben Menüaufbau.
    private const int BackpackMenu = 0xb59535, FinishRows = 0xb85332, MenuButton = 0xb84cc0, MenuResult = 0xb59596;
    private const int MenuFrameSize = 1728;
    private HookHandle? menuStart, menuEnd, menuResult;
    [ThreadStatic] private static MenuCall menu;

    internal record struct MenuCall(nuint Frame, Selection? Target, bool Chosen = false)
    {
        internal Selection? Finish(nuint frame, byte result)
        {
            var selected = Chosen && Frame == frame && result == 0 ? Target : null;
            this = default;
            return selected;
        }
    }

    internal static bool SupportsMenu(string hash) =>
        hash.Equals("189A2B130A91EBCD87A5735C48E54EC6F6E29F8C91DB6D49C3FECE672ADD8478", StringComparison.OrdinalIgnoreCase);

    private void RegisterMenu(NetChannel channel)
    {
        if (Mods.Side != ModSide.Client || !OperatingSystem.IsWindows() || Environment.ProcessPath is not { } path ||
            !Capabilities.Is("kiln.hooks") || !Capabilities.Is("ui.popups")) return;
        try
        {
            using var file = File.OpenRead(path);
            if (!SupportsMenu(Convert.ToHexString(SHA256.HashData(file))))
            {
                Log.Info("Unbekannter Spielbuild. Zum Ausrüsten bleibt das Laternenfach verfügbar.");
                return;
            }
            var image = Symbols.ImageBase;
            // Kiln behält seine Hooks beim Hotload. Die direkt aufgerufene Zeichenfunktion muss unverändert sein.
            if (image == 0 || !OriginalCode.Available ||
                !OriginalCode.Read(image + MenuButton, 16).AsSpan().SequenceEqual(Memory.ReadBytes(image + MenuButton, 16)))
            {
                Log.Warn("Spielmenü nicht verifiziert. Zum Ausrüsten bleibt das Laternenfach verfügbar.");
                return;
            }
            menuResult = Hooks.Mid(image + MenuResult, (ref Registers r) =>
            {
                if (menu.Finish(r.Rsp, (byte)r.Rax) is not { } selected || !Equip(selected, channel)) return;
                // Das Spiel schließt das Menü beim Rückgabewert „Aktion gewählt“ selbst.
                r.Rax = 1;
                Log.Info("Ausrüsten im Spielmenü gewählt.");
            });
            menuEnd = Hooks.Mid(image + FinishRows,
                (ref Registers r) => DrawMenuEntry(ref r, image + MenuButton));
            menuStart = Hooks.Mid(image + BackpackMenu, ObserveMenu);
            Log.Info("Ausrüsten im Rucksackmenü aktiv.");
        }
        catch (Exception error)
        {
            RemoveMenu();
            Log.Warn($"Rucksackmenü unverändert. Das Fach bleibt bedienbar. {error.GetType().Name}");
        }
    }

    private void ObserveMenu(ref Registers r)
    {
        menu = default;
        if (Volatile.Read(ref selection) is { Menu: true } selected && r.Rdi >= 65536 &&
            Memory.TryRead<ulong>(r.Rdi + 3220, out var slot) && selected.MatchesMenu(slot))
            menu = new(r.Rsp, selected);
    }

    [StructLayout(LayoutKind.Explicit, Size = 80)]
    private struct MenuLine
    {
        [FieldOffset(1)] public byte Active;
        [FieldOffset(26)] public byte Style;
        [FieldOffset(32)] public nuint Caption;
        [FieldOffset(40)] public nuint Length;
        [FieldOffset(48)] public ulong Key;
        [FieldOffset(56)] public byte Literal;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct Layout
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(48)] public long Group;
        [FieldOffset(56)] public long Position;
    }

    private unsafe void DrawMenuEntry(ref Registers r, nuint button)
    {
        var (frame, selected, _) = menu;
        if (selected == null || frame != r.Rsp + MenuFrameSize) return;
        menu = default;
        if (Volatile.Read(ref selection) != selected ||
            !Memory.TryRead<byte>(frame, out var closing) || closing != 0 ||
            !Memory.TryRead<uint>(r.Rsp + 356, out var layout)) return;

        ReadOnlySpan<byte> label = GameLanguage.Current == "de-de" ? "Ausrüsten"u8 : "Equip"u8;
        ulong hash = 14695981039346656037;
        foreach (byte value in label) hash = unchecked((hash ^ value) * 1099511628211);
        fixed (byte* text = label)
        {
            var line = new MenuLine { Active = 1, Style = 2, Literal = 1, Caption = (nuint)text,
                Length = (nuint)label.Length, Key = hash };
            var options = new Layout { Type = layout, Position = -1, Group = -1 };
            var draw = (delegate* unmanaged<MenuLine*, Layout*, byte>)button;
            if (draw(&line, &options) != 0) menu = new(frame, selected, true);
        }
    }

    public override void OnUnload()
    {
        Interlocked.Exchange(ref selection, null);
        RemoveMenu();
    }

    private void RemoveMenu()
    {
        menuStart?.Dispose();
        menuEnd?.Dispose();
        menuResult?.Dispose();
    }
}
