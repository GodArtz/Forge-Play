#!/bin/sh
# Traz o Forge Play do projeto do Unity para este repositório, sem os arquivos particulares. Uso: sh tools/trazer.sh "<projeto>/Assets/GodArtz/Forge"
set -e
to="$(cd "$(dirname "$0")/.." && pwd)/Packages/com.godartz.forge-play"
[ -f "$1/Play/Editor/ForgePlayLauncher.cs" ] || { echo "Forge Play não encontrado em $1"; exit 1; }
rm -rf "$to/Core" "$to/Play"
cp -r "$1/Core" "$1/Core.meta" "$1/Play" "$1/Play.meta" "$to/"
find "$to" \( -name '*.Local.cs' -o -name '*.Local.cs.meta' -o -name 'TempVerify*' \) -exec rm {} +
