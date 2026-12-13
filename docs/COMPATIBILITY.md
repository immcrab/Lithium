# Compatibility and measurements

## Supported versions

| | Tested | Anything else |
| --- | --- | --- |
| Gorilla Tag | 1.1.153 (Steam build 27329245) | Runs, with a warning in the window and the log |
| Unity | 6000.2.9f1 | Other 6000.2 releases run. Any other version turns every optimization off |
| Platform | Windows, Steam | Every optimization stays off |
| Mod loader | BepInEx 5.4.23.4 | BepInEx 6 is not supported |

Lithium checks this each time the game starts. After a game update, look at the About page first.

## Not tested

- A real headset. The VR results come from SteamVR with a simulated headset, which cannot show comfort, reprojection or headset-specific problems.
- Multiplayer rooms.
- Hard disks, low-end or AMD and Intel graphics cards, and cards with little memory.
- The game without other mods.
- The Meta Quest version. It cannot load Lithium.

## Other mods

Tested together with Utilla, Bark, WalkSimulator, Gorilla Lighting, CanopyPresence and MonoSandbox.

If another mod keeps changing the same setting, Lithium stops after three conflicts, leaves that mod's value in place, and says so on the Optimizations page. Turn the optimization off and on to try again.

**Undo screen copies added by mods** can break effects from the mod that needs the copies, such as see-through water. Turn it off if something looks wrong.

**No spectator view in VR** replaces the third-person monitor view with the headset view. Leave it off if you record that view.

## How it was measured

- PC: GeForce RTX 4060 Ti 8 GB, 28-thread processor, NVMe drive, Windows 11.
- Each optimization was switched off and on in six paired rounds while standing still. The result is the median of the pairs. With nothing changed, the same method gave differences of up to 0.9%.
- CPU time leaves out the time the game spends waiting for the next frame. GPU time comes from Unity on desktop and from SteamVR in VR.
- Map loading was timed twice per zone with an empty file cache.

| Optimization | Desktop | Simulated headset |
| --- | --- | --- |
| Skip hidden cameras | GPU -46.7%, CPU -12.7% to -14.1% | Does not apply |
| No spectator view | Does not apply | GPU -7.1%, graphics preparation 0.80 to 0.56 ms |
| Undo screen copies | GPU -6.9% | GPU -18.7% |
| Render resolution 80% | Under 3% | GPU -11.5% |
| Render resolution 60% | Under 3% | GPU -28.5% |
| Half-size textures | Texture memory 376 to 266 MB, no frame-time change | Not measured |
| Rest in the background, 30 FPS | 93% to 105% of one core down to 26% to 30% | Does not apply |

Map loading, first visit: Beach 188 to 155 ms, Cave 780 to 684, Mountain 144 to 133, Skyjungle 233 to 202, Metropolis 216 to 197, Bayou 88 to 72. City and Hoverboard did not improve.

The whole Performance preset, with the other mods installed:

| | Desktop | Simulated headset |
| --- | --- | --- |
| GPU time | 3.12 to 1.38 ms (-44%) | 4.12 to 2.43 ms (-43%) |
| CPU time | No clear difference | 2.64 to 2.40 ms (-9%) |
| Frame rate | No change, already at the 144 FPS limit | No change, already at the headset's limit |

The screen-copy saving only exists when another mod turns the copies on. On the test PC that was WalkSimulator. Without such a mod, expect less than the preset totals above.

With the window closed, Lithium costs about 0.02 microseconds per frame, plus about 0.015 ms once a second.

## Tried and left out

These gave no measurable gain in this game, or were already off:

- Shadows, anti-aliasing, HDR and additional lights: the game already has them off.
- Level-of-detail distance, anisotropic filtering and two-bone skinning.
- Garbage collector time slice and background loading priority.
- Shorter stack traces in the log: about 3 microseconds per message either way.

These were ruled out for safety:

- Filtering or disabling the log, because the game's anti-cheat reads it.
- Changing the physics rate, because it affects movement.
