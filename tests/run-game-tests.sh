#!/bin/bash
# Installs Lithium + the in-game tests, runs the game, prints the results, cleans up.
# Usage: tests/run-game-tests.sh "/d/SteamLibrary/steamapps/common/Gorilla Tag"
set -e
game="$1"
root="$(cd "$(dirname "$0")/.." && pwd)"
[ -f "$game/Gorilla Tag.exe" ] || { echo "Gorilla Tag.exe not found in '$game'"; exit 1; }

dotnet build "$root/tests/Lithium.GameTests" -c Release -v quiet -nologo -p:GameDir="$(cygpath -w "$game")"
mkdir -p "$game/BepInEx/plugins/Lithium" "$game/BepInEx/plugins/LithiumGameTests"
trap 'taskkill //IM "Gorilla Tag.exe" >/dev/null 2>&1; sleep 3; rm -rf "$game/BepInEx/plugins/LithiumGameTests"' EXIT
cp "$root/src/Lithium/bin/Release/netstandard2.1/Lithium.dll" "$game/BepInEx/plugins/Lithium/"
cp "$root/tests/Lithium.GameTests/bin/Release/netstandard2.1/Lithium.GameTests.dll" "$game/BepInEx/plugins/LithiumGameTests/"

results="$game/BepInEx/LithiumTests/results.txt"
rm -f "$results"
cd "$game"
SteamAppId=1533390 SteamGameId=1533390 "./Gorilla Tag.exe" >/dev/null 2>&1 &
for _ in $(seq 1 100); do
  grep -q "^DONE" "$results" 2>/dev/null && break
  sleep 3
done
cat "$results"
grep -q "^ALL PASSED" "$results"
