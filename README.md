# EmberLight

![EmberLight](https://github.com/Korwerk-Mods/enshrouded-emberlight/releases/download/v0.2.0-alpha.10/emberlight-header.png)

[Download 0.2.0-alpha.10](https://github.com/Korwerk-Mods/enshrouded-emberlight/releases/tag/v0.2.0-alpha.10) · [Nexus Mods](https://www.nexusmods.com/enshrouded/mods/589) · [Deutsch](#deutsch) · [Report a bug](https://github.com/Korwerk-Mods/enshrouded-emberlight/issues)

Keep your pickaxe out while you mine. EmberLight adds a lantern slot to the backpack in Enshrouded. The light moves with you. **The server and every player need the same package.**

This is an unofficial community mod by Korwerk. Use a test world and a separate character. Back up the character, world and Kiln data together before installing. Restoring that backup loses later progress.

Alpha 10 adds a GitHub update source for the Kiln Library, including prereleases. Install this version manually if you have Alpha 9. A notification opens the release page. Gameplay is unchanged.

## Install and play

1. Install [Kiln](https://github.com/Kiln-Team/kiln/releases) with mod API 0.2.80 or later on both sides. Extract the mod ZIP once for the server.
2. Place the unopened `.kiln` file in the server's `kiln/mods/` directory. On each client, import the ZIP into the active profile using **Play → Add mods**. Check for EmberLight 0.2.0-alpha.10 on both sides before joining.
3. Craft a Workshop Lantern. Press **I** and right-click the lantern to equip it, or drag it to the empty lantern slot. Clicking the empty slot or pressing the right stick picks the lantern with the longest reach. Click again to put it back in your backpack. Unequip it before upgrading.

| Lantern | Radius | Where | Ingredients |
| --- | --- | --- | --- |
| Workshop | 4 m | Workbench | 2 metal scraps, 2 resin |
| Mining | 7 m | Blacksmith | Workshop Lantern, 2 bronze bars, 1 glass |
| Crystal | 10 m | Alchemist | Mining Lantern, 1 amber, 2 glow dust |

The light has no visible housing on your character. If your backpack is full, free a slot before unequipping. Use the context menu to delete a lantern. The mod intercepts the Delete key for these items because the game can send the same action when dragging. Kiln delays inventory moves and menu actions by one simulation step for all players.

## Compatibility, updates and removal

In Alpha 9, one player equipped and unequipped all three lanterns via the menu on Windows client build 27410447, dedicated server build 27410843 and Kiln 33.37 (API 0.2.80). Alpha 10 has been checked offline only. Multiplayer remains untested. Try this mod on its own first. The native menu entry checks the Windows game executable and only runs on that client build. Use the slot if the entry is missing.

Before updating, unequip the lantern, save and back up again. Replace the old package on both sides, try Kiln hot reload first and check the active versions. Avoid duplicate copies. New discovery markers may need the affected game process to start again because Kiln builds the item table at startup.

To roll back, keep a separate copy of the current saves. Disable EmberLight on all clients, remove the server package and restore the matching pre-install backup together. For a previous version, restore its package on both sides with its matching saves. When reporting bugs, include both build numbers, Kiln and mod versions, the lantern and steps to reproduce. Remove player names and addresses from logs.

## Deutsch

Ab Alpha 10 zeigt Kiln für EmberLight in der Bibliothek an, wenn es auf [GitHub](https://github.com/Korwerk-Mods/enshrouded-emberlight/releases) eine neue Version gibt. Die Suche schließt Vorabversionen ein. Den Wechsel von Alpha 9 musst du selbst anstoßen, weil dort die Updatequelle fehlt. Installiere auf dem Server und auf allen Clients dieselbe Version.

Mit der Laterne im Rucksackfach hast du beim Erzabbau Licht und behältst die Spitzhacke in der Hand. EmberLight ist eine inoffizielle Mod von Korwerk. **Server und alle Spieler brauchen dasselbe Paket.**

Nutze eine Testwelt und eine eigene Testfigur. Sichere Figur, Welt und Kiln-Daten gemeinsam. EmberLight braucht auf beiden Seiten Kiln mit Mod-API 0.2.80 oder neuer. Entpacke das ZIP für den Server einmal und lege die geschlossene `.kiln` in `kiln/mods/` ab. Importiere auf jedem Client das ZIP im Launcher über **Spielen → Mods hinzufügen**. Prüfe vor dem Beitritt auf beiden Seiten die Version 0.2.0-alpha.10.

An der Werkbank baust du aus zwei Metallresten und zwei Harz die Werkstattlaterne (4 m). Mit zwei Bronzebarren und einem Glas macht der Schmied daraus die Grubenlaterne (7 m). Beim Alchemisten brauchst du dazu einen Bernstein und zwei Leuchtstaub für die Kristalllaterne (10 m).

Öffne den Rucksack mit **I**. Klicke mit rechts auf die gewünschte Laterne und wähle **Ausrüsten** oder ziehe sie ins leere Fach. Ein Klick ins leere Fach oder ein Druck auf den rechten Stick wählt die stärkste Laterne. Lege sie vor dem Aufwerten wieder ab. Ist der Rucksack voll, schaffe erst Platz. Zum Löschen nutze das Rechtsklickmenü. Die Entf-Taste ist für Modlaternen gesperrt, weil das Spiel beim Ziehen dieselbe Aktion melden kann.

Im Test mit Alpha 9 und Kiln 33.37 konnte ein Spieler alle drei Laternen über das Menü anlegen und ablegen. Der Menüeintrag setzt den Windows-Build 27410447 voraus. Fehlt er, nutze das Fach. Auf dem Testserver lief Build 27410843. Das Licht hat noch kein sichtbares Gehäuse an der Figur. Für Alpha 10 stehen die Spielprobe und der Mehrspielertest noch aus.

Lege die Laterne vor einem Update ab, speichere und sichere den Stand erneut. Ersetze das Paket auf beiden Seiten. Probiere zuerst den Hotload und prüfe die aktive Version. Für fehlende Fundmarkierungen muss die betroffene Seite ihre Gegenstandstabelle beim nächsten Start neu aufbauen.

Sichere vor dem Entfernen den aktuellen Stand separat. Deaktiviere die Mod auf allen Clients, entferne das Serverpaket und stelle die gemeinsame Sicherung von vor der Installation wieder her. Spätere Fortschritte gehen dabei verloren. Für die Rückkehr zu einer älteren Version brauchst du das damalige Paket auf beiden Seiten und die passende Sicherung. Gib bei [Fehlern](https://github.com/Korwerk-Mods/enshrouded-emberlight/issues) die Versionen, die Laterne und deine Schritte an. Entferne Namen und Adressen aus Protokollen.

## Build from source

Use Linux x64, .NET SDK 10.0.405, Bash, GNU core utilities, unzip and access to NuGet. Put the four [Kiln release files](https://github.com/frostdev-ops/kiln/releases/tag/v0.2.0-dev.33.37) listed in [kiln.sha256](kiln.sha256) in `.local/tools/kiln-0.2.0-dev.33.37/` and make the Linux executable runnable. Download the EmberLight release ZIP to the repository root.

```bash
unzip korwerk-emberlight-0.2.0-alpha.10.zip -d .local
unzip -j .local/korwerk-emberlight-0.2.0-alpha.10.kiln 'icons/*.png' -d .local
bash build.sh
```

The build checks [icon hashes](icons.sha256), runs the tests and verifies the contents of both packages in `.local/dist/`. Build timestamps and revision metadata can vary.

Korwerk used OpenAI Codex for code and text and OpenAI image generation for the three icons, cover and banner. No game files or loader are included. Please ask Korwerk before redistributing or adapting this work.
