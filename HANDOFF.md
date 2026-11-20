# Backlot Loader: handoff

Where the project stands and what comes next.
For how to play see [README.md](README.md); the coding rules for agents are in [AGENTS.md](AGENTS.md).

## What it is

A low-poly 3D earthmoving and snow-plowing game in one web app, also packaged as an iOS app.

- **One codebase.** All game code is in `index.html` (about 8,000 lines: HTML, CSS and one big
  `<script>`). three.js r160 and the fonts are vendored in `vendor/`. The vehicle models are
  in `assets/models/`. There is no build step for the web.
- **iOS** (`ios/`) is a thin WKWebView shell that bundles those same files. Game code never goes into Swift.
- **Repo:** `git@github.com:zooper/tractor-game.git`, branch `main`. Commits use the author
  Tomas Jonsson <jonsson@spotify.com>, which is configured in the repo on the dev server.

## The five maps

| Map | Kind | Highlights |
|---|---|---|
| **Gravel pit** (Björkåsens grustag) | Business | Customers in tippers or a car and trailer order tonnes of a product or items. The loader and excavator do the work. Two plants: the **crusher** (bärlager, makadam 8–16) and the **screen** (sand, stenmjöl, makadam 16–32), both fed naturgrus dug from the pit face. Each morning you choose an open day or a production day; the evening is free, then End day. A stock card, a post-it of waiting customers, weather, and boulders from the face. |
| **Paulus Hook** (Jersey City) | Snow | Real OpenStreetMap streets, buildings, shops and shoreline. Light rail, traffic with signals, Liberty Towers and the Colgate Clock modelled by hand. |
| **Granbacka** | Road jobs | Gravel roads through field and forest, laid out in `RROADS` in `boot()`. The municipality posts pothole and rut jobs each morning (`rurNewDay`); set out cones at both ends (B), fill and back-drag level with gravel from the heap at the machine hall, take the cones in to get paid. Park in the machine hall to end the day. Seasons of five days; the day's weather is drawn for the season and decides what breaks (issue #1). |
| **Kvarnby** | Snow | A made-up Swedish village laid out in `villageData()`, in the same shape as the OSM data. Houses with driveways (a plogvall across one triggers a complaint), a church with a clock, a mill pond, an ice rink, a level crossing with barriers, snow poles. |

The snow maps share: plow, standard bucket, 2.8 m³ light-material bucket and snow blower on the loader (cycle with `B`), a salt truck with a 4.7 m quick-attach front plow, a sidewalk blower,
a dump truck to the snow tip, and **shifts** (22:00–06:00, either dry throughout or with showers ending well before dawn, a summary
and pay at 06:00), or **free plow** as a setting. In Kvarnby, Kommunförrådet houses the three
playable snow machines in a four-bay garage. The overhead doors open on approach from either side;
the snow-hauling truck loads outside, off the garage frontage. The garage roof is hidden in chase view near the building or when it blocks the view of the active vehicle; it remains visible in cab view. The salt truck's blade starts uncoupled beside its hitch. Stop and press `U` to couple or drop it, `B` to raise/lower, and `R` to toggle the rear spreader independently. A dropped blade stays where it was left, including through saves. The salt truck also has an independent fold-out right-side wing (`Y`, `RB + Y`, or the `VINGE` touch button). It casts snow outside the widened pass and its deployed state persists.

## Systems

- **Kvarnby plow helper:** `H` (controller `X`, touch `PLOGLAG`) starts or pauses an independent truck in the fourth depot bay. It follows a fixed loop on Stationsvägen, Storgatan and Ängsvägen, cuts public-road cells with the shared truck blade, and yields to obstructions and the railway crossing. Its current route position and enabled state are saved with the village.

- **Snow flow:** angled front blades and the salt truck's wing collect cut snow and discharge it past the trailing tip. Speed and wetness affect throw distance and spread. The windrow is deposited independently of visual spray, then settles along straight and diagonal grid edges at a fixed simulation cadence. The snow bucket collects from the lip inward, moves overflow after the cut, and keeps its load when there are no particle slots available for tipping.

- **Start screen** (`showMenu`, outside `boot`): map cards, Continue / New game, Garage,
  Settings, Controls (with a live controller check). It works with touch, mouse and controller
  (spatial d-pad navigation). `?` opens Controls in the menu and pauses an active game to show the bindings.
- **Saves** (`SaveStore`, IndexedDB, one per map, only on the device): `makeSave()` /
  `stateCore()` decide what is saved and `start()` restores it. Autosave runs every 45 s, on
  hide, and on Menu. A save keeps its own grid size `N`. Pit saves carry `pitLayout: 2`; older
  pit saves start fresh.
- **Settings** (`loadSettings`, localStorage): graphics, performance mode, sound, day and
  shift length (pace), shifts or free plow, free-plow start time, tips.
- **Profile** (`loadProfile`, localStorage, shared by all maps): the account in kr, garage
  upgrades (`UPGRADES`, read through `UP(id)` at boot), and which tips have been seen. Money
  comes from shift pay, 30% of each pit day's takings and Granbacka's road jobs.
- **Tips** (`TIPS` in `boot`): one line at a time, worded for keys, touch or controller, each
  shown once.
- **Mobile mode** (`MOBILE`): a coarser grid (400 / 360 instead of 560 / 520), cheaper
  graphics, fewer trees and lights, no mirrors. Auto on touch devices; `?mobile=1` / `?mobile=0`
  force it.
- **Touch:** two virtual joysticks (`stick`) with a response curve, a DIG mode for the
  excavator, pinch zoom, and app mode (`html.app`) for the iOS app or a home-screen launch.
- **Controllers:** the Gamepad API in a Farming Simulator–style layout (`padInput`). Raw,
  non-standard Xbox layouts are translated (`standardize`). The browser only exposes
  controllers on https or localhost.
- **Haptics:** `haptic()` posts to the iOS app's `haptic` message handler, or uses
  `navigator.vibrate` elsewhere.

## Running and testing

- **Serve the folder:** `python3 -m http.server`, or `tools/serve-https.py` for https with a
  self-signed certificate. Add `?fps` for a frame-rate readout.
- **On the dev server** (galaxy), two plain http servers run on port 8000, bound to
  192.168.0.21 and 192.168.5.21. Chrome there did not show the Xbox pad even over https;
  Safari does.
- **Testing so far** has been in headless Chromium through Playwright, with a venv in
  `/tmp/pwenv`, so it would need recreating:
  - The Chromium software renderer runs at 1–5 fps. Drive the simulation by calling `tick()`
    in a loop from a debug hook, not in real time.
  - The debug hooks (`window.__dbg`, `__camHold`) were added to a throwaway copy in `/tmp`,
    never to the repo.
  - Controllers were tested by overriding `navigator.getGamepads` with a fake pad.
  - Shots of the game canvas use `preserveDrawingBuffer` and `toDataURL`.
- **Nothing has been tested on a real device or GPU,** except Tomas trying the web version on
  his iPhone and in Safari on desktop.

## iOS app status

Builds and runs on Tomas's iPhone (TapZilla). The app uses the scene lifecycle (`SceneDelegate` in
`AppDelegate.swift`): newer iOS versions end apps at launch that don't. Signing is in `ios/project.yml`: team
`K6VJLG2HHY` (Tomas Jonsson, Individual), bundle ID `io.jonsson.backlotloader`, automatic signing.
To build and install from the command line on the Mac:

```sh
cd ios && xcodegen generate
xcodebuild -project BacklotLoader.xcodeproj -scheme BacklotLoader -configuration Debug \
  -destination 'id=<device UDID>' -derivedDataPath build -allowProvisioningUpdates build
xcrun devicectl device install app --device <device UDID> build/Build/Products/Debug-iphoneos/BacklotLoader.app
xcrun devicectl device process launch --device <device UDID> io.jonsson.backlotloader
```

`xcrun devicectl list devices` shows the UDID. Not done yet: a TestFlight upload, which needs an
App Store Connect app record for the bundle ID.

Unverified on a device: IndexedDB saves on the `app://` scheme, controllers in WKWebView,
haptics, audio, and performance compared with Safari.

## Skogsskiftet (forestry)

`FOREST`; a forest block after Granbacka's in `boot()`. The ground is generated like Granbacka's (`forestSurface`,
`genForest`, the same terrain colours via `RURAL || FOREST`), and its save regenerates the ground the same way.

- **Machines** (`buildForestMachine`, measurements in `FMDEF`): centre-articulated like the wheel loader
  (`driveForest`: `yaw` is the front frame, `phi` the bend at the joint, `fmWorld` gives points on either frame;
  it bends standing still). Collision points (`fmPts`), wheel contact and ruts follow both frames.
- **Crane** (`makeCrane`, `poseCrane`, `stepCrane`): two-link IK on slew / reach / height with a telescope
  (`tele`) that pulls in for short reaches so the boom stays low. The head or grapple hangs plumb from the tip
  (`hangTip`), turned to `gYaw` (null: along the boom; `logYawNear` lines it up with a log either way round) and
  tipped by `tilt` (the harvester head lies down as the tree falls). `HANG` is how far below the tip it reaches;
  aims allow for it. The forwarder's cycle: above the logs, down, grip, up, over the gate, lay on the load, rest on
  top of the load (`fwdRest`). The lift ram runs from the column (it slews with it) to the boom.
- **Harvester processing** (`startProcess`, `stemLogs`, `placeInPile`): after the fall the head lies down with
  the stem (`drawStem`) along the machine and swings to the side the tree stood on; each log is cut over the pile
  for its kind (sawlogs beside the cab, pulpwood further back) and stacked five across, layer on layer (`L.y`,
  saved as the 9th field of a log). Crane by hand: I / K height, J / L (Q / E) slew, R / F reach; pad LB + right
  stick lifts and slews, RB + right stick reaches; touch: right stick lifts and slews, the KRAN button
  (`stickMode`, shared with the excavator's Gräv) turns the left stick into slew and reach.
- **Forwarder bunk:** `bunkPack` lays logs side by side across the stakes, row on row, by their real diameter;
  full is when the stakes are (about 60 logs, 11 m³). B at the landing unloads only if a pile is nearer than any
  log on the ground, so you can load right beside the landing.
  The looks come from `assets/models/harvester.glb` and `forwarder.glb`, built by `tools/blender/forestry.py`
  and attached through `rigs()`; the code-built boxes are only the fallback. No model cockpit yet.
- **Trees** (`ft`, `layoutForest`): laid out from a seeded generator, so a save only stores which are felled
  (`felled` as a 0/1 string) and which are marked. Drawn as instanced meshes per species in 100 m tiles that
  are frustum-culled (`userData.cull`), which keeps the cab view's mirrors and the shadows cheap with 7000 trees.
  A felled tree's instances shrink to nothing in place (a zero matrix would stretch the tile's culling sphere).
- **Logs** (`FLOGS`, one instanced mesh): state 0 on the ground, 1 in a grapple, 2 on the forwarder's bunk, 3 stacked
  at the landing (`FPILES`). `buckStem` cuts a stem into timmer and massaved by a taper.
- **Machines** (`harv`, `fwd`, keys `'harv'` / `'fwd'`, `FM()` is the one you drive): built by `buildForestMachine`,
  driven by `driveForest` (which also presses ruts into soft ground), cranes by `makeCrane` / `poseCrane` (two-link
  IK). B runs an assisted task (`harvAction` / `fwdAction`, stepped in `updateHarvTask` / `updateFwdTask`).
- **Cutting areas** (`fst.trakts`): `postTrakt` marks trees in a rotated rectangle near the road; `updateTrakts`
  finishes one when its trees are felled and its wood is at the landing, pays a bonus and marks a new one.
- **Not done yet:** a timber truck collecting the landing piles, strip-road planning, penalties for ruts, seasons
  and frozen ground, the crane by hand only (no assist), felling direction.

## Granbacka (rural roads)

Built from issue #1. It runs on the gravel pit's dirt-and-materials terrain (`RURAL`; `PIT` is the
pit itself, so pit-only code checks `PIT` rather than `!SNOW`). How it works:

- **Map:** 550 m across, a 1100-cell grid (720 on phones, about 0.5 and 0.75 m cells). Roads are in
  `RROADS`, houses in `RHOUSES`, plus a forest lake (`LAKE`, ground kind 4), the sawmill's log piles
  (`LOGS`) and a gravel pit with a second heap (`PIT2`, `HEAP2`). `ruralSurface()` only measures to the
  road segments listed for its 20 m tile (`segsNear`). Saves carry `ruralLayout: 3`; older, smaller
  maps start fresh. A Granbacka save leaves out `orig`, `kind` and `nz` (`regen: true`):
  `regenRuralBase()` works them out again from the map, so a save is about two thirds the size.
- **Growing it further:** at this size the grid is about as big as a uniform grid should go (phones
  especially). Beyond about 600 m: fine cells only along the roads and work sites with a coarse
  heightfield elsewhere, terrain and forest in tiles that are culled out of view, and saves holding
  only the cells play has changed.
- **Traffic** (`updateRuralTraffic`): the roads' polyline points make a graph (`RNODES`, `RADJ`).
  Cars come in at the four map exits and route to another exit, sometimes by way of a dead end
  (a farm, the sawmill, the lake), where they stop and turn. They follow a carrot point in the
  right-hand lane, slow for bends and job sites, and stop for machines, other cars and cones. At
  cones they reroute round the closed edge, or wait. Traffic isn't saved.
- **Tools:** `setupPitTools()` also runs in Granbacka, with the big bucket and a copy of the loader's plow
  parked at `RRACK` in the yard; coupling the plow puts the bare coupler on the arm and shows the loader's
  own blade. B swaps tools within 9 m of the rack and is the cones everywhere else.
- **Resolution** (all maps): `pixelRatio()` caps the high setting at about 2 million pixels a frame, and
  `pixelGovernor()` steps the resolution down when frames average over 19 ms and back up (no sooner than
  30 s later) while they keep up with the display. Ambient occlusion at full retina resolution was the lag.
- **Lorry** (`buildLorry`, `updateLorry`, Granbacka only, `LORRY_ON`): a tipper with a spreader,
  machine key `lorry`. It shares the salt truck's cab, so the camera, mirrors and interior code treat
  it like the salt truck. Clumps landing in the lowered body are caught by `lorryCatch` (8 m³). Tipping
  past about 15° pours the load over the tail as particles. The spreader fills the grid straight behind the lorry up to
  `orig` + the chosen height (a strike-off edge, so dips fill first), at most 15 cm deep at speed; that
  is what makes it count toward a job.
- **Terrain:** `genRural()` builds the grid from `ruralSurface()`: rolling ground, crowned gravel
  roads with shoulders and ditches, the levelled yard, fields, and forest where `woods()` > 0.
  `orig` is the surface each road was built to, and `hMin` never lies above it.
- **Defects and repairs:** a pothole or rut is a dip in `hMin` (`sinkCell`). Only loose gravel
  (material 8, *Vägrus*) on top can be moved.
- **Jobs and pay:** a job's progress is 1 − `defect()` / its starting defect, where `defect()`
  counts gravel missing more than 3 cm below or lying more than 5 cm above `orig`. A job is done
  at 90%. Pay goes to the account when the cones are back in, less 30% if more than 30% of the
  work was done with the road open (`openWork`).
- **Saves:** `rurSave()` / `rurLoad()` keep the day, the jobs and their cones; the grid keeps the
  damage itself.
- **Decisions made on the issue's open questions:**
  - Five days a season.
  - The day ends by parking the loader in the machine hall, standing still for 1.5 s, then
    confirming in a panel. The panel only appears once the loader has left the hall since
    morning, and after "Keep working" not again until it has left and come back.
  - Season sets the job count and the mix of ruts and potholes: spring thaw is mostly ruts,
    summer is quiet, autumn rain brings potholes, and winter has few jobs and none on snow days.
  - Rain adds a job and makes the damage 30% deeper.
- **Not done yet:**
  - Cars only meet head-on by keeping right (the gravel roads are 4–5.6 m wide). Junctions have
    no priority rules; a car that has waited 3 s for another just goes.
  - The later ideas from the issue: driveways and stockpiles before winter, ditches and culverts,
    a wheeled excavator, storm-felled trees, the boat harbour.
- **Testing:** headless Chrome (Playwright, `channel: 'chrome'`) uses the Mac's GPU, so frame
  rates are real. A full job was checked step by step (cones, a bucket from the heap, tip,
  back-drag, cones in, pay), and so were the season changes, the end of the day and Continue. It
  has not been play-tested by hand, so the balance (job sizes, pay, tolerances) is a first guess.

## Known limitations

- **Balance is guessed:** snowfall rate, shift pay, upgrade prices, pit profit share and pile
  sizes have not been play-tested. A good pit day probably pays more than a shift.
- **Not saved:** traffic, the train, the pit's waiting customers and items, tyre tracks and salt
  on the road start fresh on Continue. The pit loader starts with the bucket on.
- **Plants** accept anything tipped in and split it in fixed shares; you can't choose the output.
- **Naturgrus customers** count the pit face as stock.
- **Kvarnby's rink** fills with snow again during shifts, but only celebrates once.
- **Phone layout** of the stock card may overlap the right joystick in portrait; it can be hidden.
- **Saving on the iPhone web version:** Safari may clear site storage after 7 days without use,
  unless the game is added to the Home Screen.
- **Size:** `index.html` is large; most of the code lives inside `boot()`.

## Next plans

1. **Check the iOS app on the phone:** saves, controllers, haptics, audio and performance.
   Play Granbacka on the phone: the bucket work and the back-drag levelling need a feel check.
2. **Play-test and tune balance:** snowfall, shift pay, garage prices, the pit day length and
   customer rate, pile sizes and plant output rates.
3. **Gravel pit depth:** let a plant's program be chosen, turn the boulder trade and big-bag
   filling into jobs, and possibly customers who give up after a long wait (wait times were
   removed from the post-it because the game clock made them look odd).
4. **Snow shifts:** events (a bus stuck, a complaint call, an emergency route), the rink
   refilling, and a priority-street overlay on the map.
5. **Feel:** joystick and camera tuning on a phone, and sound polish (scrape by snow depth).
6. **App Store:** a real icon and screenshots, a privacy statement (no data leaves the device),
   TestFlight.
7. **Granbacka next:** the issue's later ideas (driveways and gravel stockpiles before winter,
   ditches and culverts, a wheeled excavator), maybe gravel by truck, and job events.
8. **Later:** more maps, and splitting `index.html` into modules if it keeps growing (still
   with no build step, for the iOS bundle).

## Conventions

These are also in AGENTS.md.

- The game's text is Swedish throughout (menus, HUD, toasts, tips, signs, map labels); code,
  comments, console output and the docs are English.

- Keep game code in `index.html` so the web and iOS versions stay the same game. Only native
  shell behaviour goes in Swift.
- Any new file the game loads must be under `index.html`, `vendor/` or `assets/models/`, or
  be added to `ios/copy-web.sh`. Nothing may load from the network.
- State that should survive Continue goes in both `stateCore()` / `makeSave()` and `start()`.
- No instructions on the game screen: explanations go in Controls or in the tips.
- Comments explain the why in plain sentences, and commit messages are descriptive.

## The Unity version (branch `unity`)

A macOS desktop version in Unity lives in `unity/` on the `unity` branch; see `unity/README.md` for building,
testing and how it is put together. It ports the web version function by function (C# methods keep the JavaScript
names), in the web version's own coordinates. Grustaget and Skogsskiftet are playable; Granbacka, Kvarnby and Paulus
Hook are next, in that order. When porting a system, read its section of `index.html` and follow it closely; the
web version stays the reference for behaviour.
