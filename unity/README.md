# Backlot Loader for macOS (Unity)

The desktop version of the game, on the `unity` branch. It is a port of the web version (`../index.html`), which
stays the reference for how everything should behave: the Unity code follows its functions closely, often line by
line, and most C# methods keep the JavaScript names (`updateLoader`, `bucketWork`, `genPit`, ...) so the two are easy
to compare. Unity 6000.6.9f1, URP, C#, macOS (Mono backend).

## Building and running

Everything is done from the command line; the editor is only needed for playing in it or inspecting things.

```
U=/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity
$U -batchmode -nographics -projectPath unity -executeMethod Setup.Configure -quit -logFile /tmp/cfg.log   # once, or after changing project settings
$U -batchmode -nographics -projectPath unity -executeMethod Setup.BuildMac  -quit -logFile /tmp/build.log # builds unity/Build/BacklotLoader.app
open unity/Build/BacklotLoader.app
```

`Setup.BuildMac` copies the shared vehicle models from `../assets/models` and the native environment models from
`EnvironmentModels` into the ignored `Assets/StreamingAssets/models` folder. The editor reads both source folders directly.

The winter towns are Blender-generated GLBs, not Unity primitives. They use the exported web footprints and heights;
static geometry is batched into 64 m tiles with vertex colours, while the Kvarnby depot roof, segmented doors and
mill wheel are separate nodes for Unity to animate or hide. From the repository root, regenerate them with:

```sh
blender --background --factory-startup --python tools/blender/winter_towns.py
```

Append `-- kvarnby` or `-- paulus_hook` to regenerate just one town.

The native vehicle editions are regenerated with `blender -b --factory-startup -P tools/blender/native_fleet.py`.
That script reuses the shared Blender rigs, adds native trim and paint, and builds the Granbacka lorry, two customer
truck variants and utility trailer. The outputs override matching shared GLBs only in Unity. Pass a model name after
`--` to regenerate it alone. Regenerate both snow blowers and the two passenger-train body types with
`blender -b --factory-startup -P tools/blender/snow_machines.py`.

Command-line options for the app (`"BacklotLoader.app/Contents/MacOS/Backlot Loader" ...`):

| Option | What it does |
|---|---|
| `-map dirt` / `-map forest` | start that map directly, skipping the start screen |
| `-fps` | a frame-rate readout in the corner |
| `-autotest dig\|pit\|forest\|rural\|snow\|snow-support\|fast-snow\|loader-snow\|snow-machines\|winter-art\|fleet\|audio\|loader-gauges\|save -shots DIR` | run a scripted test (`Assets/Scripts/AutoTest.cs`), save screenshots to DIR and quit |
| `-save-dir DIR` | use separate map save files; use this for tests so they do not overwrite your normal saves |
| `-logFile FILE` | where Unity writes the log (the tests write `TEST ...` lines there) |
| `-screen-width 1280 -screen-height 720 -screen-fullscreen 0` | Unity's own window options |

## How it is put together

- **One scene, everything in code.** `Assets/Scenes/Main.unity` holds a single `Boot` object. Like the web version,
  the game builds all of its world in code when a map starts: terrain, buildings, signs, machines.
- **`Game` is the web version's `boot()` closure** as a partial class spread over `Assets/Scripts/Game/*.cs`, one file
  per system (`Game.Grid.cs` the heightfield, `Game.Loader.cs` the wheel loader, `Game.Pit.cs` the gravel pit's
  business, `Game.Forest*.cs` Skogsskiftet, ...). Shared state lives on `Game` as it did in the closure.
- **Coordinates are three.js's.** All game code uses the web version's coordinates and angles unchanged: y up, a
  heading of 0 faces +z, a machine's local +x is its left. Unity's rotation matrices are numerically the same as
  three.js's (`Quaternion.Euler` is three.js's 'YXZ' order; `U.XYZ` gives the default 'XYZ'), so numbers port as they
  are. Only the picture would come out mirrored (three.js is right-handed, Unity left-handed), so the main camera's
  projection is flipped left to right (`Game.Cam.cs`), and the game's shaders cull the other face to match
  (`_Cull` defaults to Front). Procedural meshes keep three.js's counter-clockwise winding (`Core/Geo.cs`).
- **Models.** `Core/Models.cs` loads the `.glb` files with glTFast, then mirrors them back into the game's
  coordinates (positions, rotations, mesh vertices and winding) and makes the game's own materials for them
  (`GameMaterials`), so the rig code works on the same numbers as `attachModel` in the web version: named parts are
  re-parented onto the game's joints while the machine stands at the origin in its modelling pose.
- **Shaders.** `Backlot/VertexLit` (`Assets/Shaders/VertexLit.shader`) is the game's lit surface for everything: base
  colour times vertex colour times texture, roughness, metalness, emission, URP lighting, shadows, SSAO and fog; the
  `_INSTCOLOR` keyword adds a per-instance colour for instanced drawing (trees, tufts, clumps). `Backlot/Unlit` is for
  the sky and glows. Because every material is made at runtime, `Setup.Configure` tells the build to keep the
  instancing and fog variants (otherwise Unity strips them and instanced things silently disappear).
- **Interface.** UI Toolkit, built in code (`Assets/Scripts/UI`): `Hud` (machine, load bar, stats, gears, toasts,
  tags over trucks, the stock card, panels, the minimap), `Menu` (start screen and pause menu), `Settings`.
  Text on signs and the weighbridge display is drawn into textures with the game's fonts (`Core/TextTex.cs`).
- **Sound** uses offline recordings (`Game/RecordedAudio.cs`) for all seven drivable machines and the main tool effects. Engine layers crossfade with load and are filtered in the cab. Some clips represent similar equipment, not the exact machine. The synthetic engine only plays if a recording is missing; knocks, reversing beeps, and the positional train and crossing sounds are still procedural. For sources and licenses see `Assets/StreamingAssets/AUDIO-CREDITS.txt`; regenerate the edited loops with `python3 tools/prepare-machine-audio.py` from the repo root.
- **Saves** are one file per map in the app's persistent data folder (`~/Library/Application Support/Tomas
  Jonsson/Backlot Loader`): the grids compressed plus a JSON block (`Game/Save.cs`, `Game.SaveLoad.cs`). The account
  is `profile.json` next to them (`Game/Profile.cs`).

## Where the port stands

| Map | State |
|---|---|
| Grustaget (`dirt`) | Playable: loader with bucket, big bucket and forks, excavator, customers and orders, weighbridge, plants, boulders and big bags, the working day and its summary, saves. |
| Skogsskiftet (`forest`) | Playable: the seeded forest, cutting areas, harvester and forwarder with their cranes and assisted work, logs and piles, landing, saves. |
| Granbacka (`rural`) | Playable: roads and ground, seasons, the morning's jobs (potholes and ruts) with cones, the lorry with its spreader, the machine hall and end of day, farms, forest, the tjärn, saves. Not yet: traffic, the tool rack (big bucket and plow), rain. |
| Kvarnby (`village`), Paulus Hook (`snow`) | Playable core: the salt truck (B spreads, J/L width; salt melts the thin snow), the streets, sidewalks, yards, buildings and water from the map data, snow drifted against the walls and falling through the shift, the loader with its angled plow, snow bucket and wide blower attachment (B cycles, I/K lifts or lowers, J/L aims the chute), the shift until 07:00 with the share of streets plowed as the score and pay. Blender buildings and storefronts on both maps; Kvarnby also has a working four-bay depot, rink with boards and a gate, mill, rail scenery, parked cars and winter trees. The drivable snow blower (X to switch, B to toggle, J/L to aim the chute) throws snow back onto the terrain. A three-car passenger train stops at the station on both maps; Kvarnby's crossing has moving gates, alternating lights and a warning bell. Not yet: snow-hauling dump truck, road traffic, rink and driveway job scoring, hardpack and wet snow. |

Work lights and the rotating beacon are on by default: `U` toggles work lights, `Y` toggles the beacon, and `T` cycles the time of day. The snow maps also accept `F` for the beacon. Reversing lights come on automatically when moving backwards. `M` toggles music. In any drivable cab, use the three matching physical switches with the left mouse button; drag with the right button to look around. See [`plan.md`](../plan.md) for the remaining cockpit and salt truck work.

Not yet in the Unity version on any map: tyre tracks, exhaust smoke, rain and
weather, the garage and upgrades, tips, the controls panel, and mirrors. All seven drivable vehicles have live RPM, speed and gear displays; the loader, excavator and salt truck also animate their existing RPM and speed needles where fitted.
