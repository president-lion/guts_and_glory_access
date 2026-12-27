#!/bin/sh
# Usage: try_ml.sh <tag> [seconds]
# Swaps in that MelonLoader x86 build, boots the game windowed for a while, prints the
# MelonLoader log, then closes the game. Dev boot tests only: refuses if the game is running.
G="/d/steamlib/steamapps/common/guts and glory"
D=/e/modgames/gutsandglory/mod/tools/dl
EXE="Guts and Glory.exe"
tag=$1
secs=${2:-45}
if tasklist | grep -qi "Guts and Glory.exe"; then echo "game running - not touching it"; exit 1; fi
[ -f "$D/ML-$tag.x86.zip" ] || { echo "no $D/ML-$tag.x86.zip"; exit 1; }
# Only MelonLoader's own proxies are removed; the game ships neither.
rm -rf "$G/MelonLoader" "$G/version.dll" "$G/winhttp.dll"
unzip -q -o "$D/ML-$tag.x86.zip" -d "$G"
cd "$G" || exit 1
./"$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 >/dev/null 2>&1 &
sleep "$secs"
echo "running: $(tasklist | grep -ci "Guts and Glory.exe")"
log="$G/MelonLoader/Latest.log"
[ -f "$log" ] || log=$(ls -t "$G"/MelonLoader/Logs/*.log 2>/dev/null | head -1)
if [ -n "$log" ] && [ -f "$log" ]; then
  sed 's/\x1b\[[0-9;]*m//g' "$log" | cut -c1-220 | grep -v "^\s*at " | head -80
else
  echo "no MelonLoader log"
fi
taskkill //IM "$EXE" //F >/dev/null 2>&1
sleep 3
