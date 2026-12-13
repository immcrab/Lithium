<h1>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/lithium-dark.svg">
    <img src="docs/lithium-light.svg" width="400" alt="Lithium">
  </picture>
</h1>

Lightweight Gorilla Tag performance mod for PC (Steam, BepInEx 5). Same idea as Sodium for Minecraft: cut rendering work the game doesn't need.

The big one: without a headset, Gorilla Tag renders the whole world twice and only shows one of them. Skipping the hidden one nearly halves GPU time.

![Performance page](docs/performance.jpg)

## Install

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) x64 if you don't have it already. BepInEx 6 won't work.
2. Download the zip from the [latest release](https://github.com/immcrab/Lithium/releases/latest) and unzip it into your Gorilla Tag folder (the one with `Gorilla Tag.exe`).
3. Start the game and press F8.

In VR the menu shows up on your monitor, not in the headset.

To remove it, delete `BepInEx/plugins/Lithium`. Settings are in `BepInEx/config/dev.lithium.gorillatag.cfg` and `BepInEx/config/Lithium`.

## Presets

- **Balanced** (default): nothing looks different. If you play in VR this barely does anything, use Performance.
- **Performance**: also drops resolution to 85% and turns off the spectator camera in VR.
- **Low-End**: 70% resolution and half-size textures.
- **Custom**: whatever you pick.

## Optimizations

| | |
| --- | --- |
| Skip hidden cameras | Desktop only. 47% less GPU time, 13% less CPU |
| No spectator view in VR | 7% less GPU time. Leave it off if you record the spectator cam |
| Undo screen copies added by mods | Some mods make every camera copy the screen. 19% less GPU time in VR, 7% on desktop. Can break water effects from those mods |
| Lower render resolution | In VR, 12% less GPU time at 80% and 29% at 60%. Not much on desktop at 1080p |
| Half-size textures | Saves about 150 MB of VRAM. Won't raise your FPS unless you're running out |
| Rest in the background | Caps FPS while you're tabbed out. Never in VR or in a room |
| Read maps ahead of time | Most zones load 8-18% faster the first time, on an NVMe drive |

Measured on an RTX 4060 Ti. The VR numbers are from SteamVR with a simulated headset, not a real one. Full numbers, and everything that got tried and dropped, are in [COMPATIBILITY.md](docs/COMPATIBILITY.md).

If you're already hitting your FPS cap you won't see a higher number, just less load. The Performance page has an off/on test so you can check it on your own PC.

## Compatibility

Tested on Gorilla Tag 1.1.153. Other versions show a warning, and if the game changes Unity version Lithium turns itself off until it's updated. Not tested in multiplayer rooms yet.

It doesn't touch movement, physics, networking or game files, but it's still a mod, so check the game's rules before using it in public rooms.

## Building

Needs the .NET 9 SDK and the game installed with BepInEx.

```
dotnet build src/Lithium -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\Gorilla Tag"
```

The DLL ends up in `src/Lithium/bin/Release/netstandard2.1`.

Tests:

```
dotnet run --project tests/Lithium.Tests
tests/run-game-tests.sh "/d/SteamLibrary/steamapps/common/Gorilla Tag"
```

The second one needs Git Bash. It launches the game, flips every optimization on and off, then closes it.

## License

[MIT](LICENSE). Not affiliated with Another Axiom.
