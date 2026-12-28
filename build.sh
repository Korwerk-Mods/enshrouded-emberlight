#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
version=0.2.0-dev.33.37
tools=.local/tools/kiln-$version
(cd "$tools" && sha256sum -c "$OLDPWD/kiln.sha256")
sha256sum -c icons.sha256

export NUGET_PACKAGES="${NUGET_PACKAGES:-$PWD/.local/packages}"
tests=tests/EmberLight.Tests.csproj
dotnet restore "$tests" --locked-mode -p:NuGetAuditMode=all -warnaserror
dotnet test "$tests" -c Release --no-restore -warnaserror
dotnet build src/EmberLight.csproj -c Release --no-restore -warnaserror \
  -t:KilnPack -p:KilnPackageOutputPath="$PWD/.local/dist"
"$tools/kiln-$version-linux-x86_64" lint src/bin/Release/net10.0

name=korwerk-emberlight-0.2.0-alpha.10
file=.local/dist/$name
test "$(unzip -Z1 "$file.zip")" = "$name.kiln"
unzip -p "$file.zip" "$name.kiln" | cmp - "$file.kiln"
icons=(icons/{crystal,mine,workshop}-lantern.png)
test "$(unzip -Z1 "$file.kiln" | LC_ALL=C sort)" = "$(printf '%s\n' EmberLight.dll blocks/lantern.json "${icons[@]}" kiln.mod.json quests/lanterns.json)"
unzip -p "$file.kiln" EmberLight.dll | cmp - tests/bin/Release/net10.0/EmberLight.dll
unzip -p "$file.kiln" blocks/lantern.json | cmp - src/blocks/lantern.json
unzip -p "$file.kiln" quests/lanterns.json | cmp - src/quests/lanterns.json
for icon in "${icons[@]}"; do
  unzip -p "$file.kiln" "$icon" | cmp - ".local/${icon##*/}"
done
unzip -p "$file.kiln" kiln.mod.json | cmp - src/bin/Release/net10.0/kiln.mod.json
sha256sum "$file.kiln" "$file.zip"
